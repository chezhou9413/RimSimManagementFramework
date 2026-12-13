using RimWorld;
using SimManagementLib.Api;
using SimManagementLib.GameComp;
using SimManagementLib.Pojo;
using SimManagementLib.SimDef;
using SimManagementLib.SimAI.CustomerVisit;
using SimManagementLib.SimMapComp;
using SimManagementLib.SimThingClass;
using SimManagementLib.SimZone;
using SimManagementLib.Tool;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace SimManagementLib.SimAI
{
    //执行排队和收银，路途失效时保留未付款商品供下一台收银台办理。
    public class JobDriver_PayAtRegister : JobDriver
    {
        private const int ServiceTicks = 300;
        private const int DefaultMaxQueueWaitTicks = 2500;
        private const int MaxContinuousUnmannedWaitTicks = 900;
        private const int MaxIncomingCashierGraceTicks = 1800;
        private const int StaffingCheckIntervalTicks = 15;
        private const int FacingUpdateIntervalTicks = 30;
        private const int ProgressUpdateIntervalTicks = 5;
        private const int QueueJoinRadiusSquared = 64;

        private Building_CashRegister Register => (Building_CashRegister)job.GetTarget(TargetIndex.A).Thing;
        private IntVec3 ServiceCell => job.GetTarget(TargetIndex.C).Cell;

        private bool abortedByTimeout;
        private int totalWaitTicks;
        //保存排队先后，读档后先恢复实际占用服务格的顾客。
        internal long ticketSequence;
        internal bool JoinedQueue => waitStartTick >= 0 && !abortedByTimeout && !checkoutCommitted;
        internal int ServicePriority => serviceTicksRemaining > 0 ? 3 : !ServiceCell.IsValid ? 0
            : pawn.HasReserved(ServiceCell, job) ? 2 : pawn.Position == ServiceCell ? 1 : 0;
        private int waitStartTick = -1;
        private int serviceTicksAtWaitStart;
        private int maxQueueWaitTicks = DefaultMaxQueueWaitTicks;
        private int serviceTicksRequired = ServiceTicks;
        private int serviceTicksRemaining;
        private bool cachedServiceCanProgress;
        private bool cachedRegisterManned;
        private bool cachedIncomingCashier;
        private int continuousUnmannedWaitTicks;
        private int incomingCashierGraceTicks;
        private bool checkoutCommitted;

        private CustomerCheckoutQueueRegistry QueueRegistry => pawn?.Map?.GetComponent<CustomerArrivalManager>()?.CheckoutQueue;

        //实际收银时间不计入耐心，外层看门狗也读取同一个等待时钟。
        public int PatienceTicksUsed => waitStartTick < 0 || Register == null
            ? System.Math.Max(0, Find.TickManager.TicksGame - startTick)
            : Register.GetUnservedWaitTicks(waitStartTick, serviceTicksAtWaitStart);

        //顾客不独占收银台建筑本体，走到收银台附近后再登记地图级票据，避免远处顾客阻塞空柜台。
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return Register != null && Register.Spawned;
        }
        //保存排队和实际服务进度，读档后继续同一笔结账。
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref abortedByTimeout, "abortedByTimeout");
            Scribe_Values.Look(ref totalWaitTicks, "totalWaitTicks");
            Scribe_Values.Look(ref ticketSequence, "ticketSequence");
            Scribe_Values.Look(ref waitStartTick, "waitStartTick", -1);
            Scribe_Values.Look(ref serviceTicksAtWaitStart, "serviceTicksAtWaitStart");
            Scribe_Values.Look(ref maxQueueWaitTicks, "maxQueueWaitTicks", DefaultMaxQueueWaitTicks);
            Scribe_Values.Look(ref serviceTicksRequired, "serviceTicksRequired", ServiceTicks);
            Scribe_Values.Look(ref serviceTicksRemaining, "serviceTicksRemaining");
            Scribe_Values.Look(ref continuousUnmannedWaitTicks, "continuousUnmannedWaitTicks");
            Scribe_Values.Look(ref checkoutCommitted, "checkoutCommitted");
        }
        //构建顾客从排队到付款完成的 Toil 序列。
        protected override IEnumerable<Toil> MakeNewToils()
        {
            AddFinishAction(FinishCheckoutJob);
            this.FailOnDespawnedOrNull(TargetIndex.A);

            Toil finalize = new Toil();

            //先走到收银台附近再加入排队队列，防止仍在远处的顾客提前占住队首和服务格。
            Toil approachRegister = ToilMaker.MakeToil("ApproachCashRegister");
            approachRegister.defaultCompleteMode = ToilCompleteMode.Never;
            approachRegister.initAction = () =>
            {
                IntVec3 target = ServiceCell;
                if (!CheckoutQueueCellUtility.IsServiceCellStructurallyUsable(pawn.Map, target, pawn))
                {
                    target = CheckoutQueueCellUtility.FindServiceCell(Register, pawn);
                    job.SetTarget(TargetIndex.C, target);
                }
                if (!target.IsValid)
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                if (pawn.Position.DistanceToSquared(target) <= QueueJoinRadiusSquared)
                {
                    ReadyForNextToil();
                    return;
                }
                if (!pawn.CanReach(target, PathEndMode.OnCell, Danger.Some))
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                pawn.pather.StartPath(target, PathEndMode.OnCell);
            };
            approachRegister.tickAction = () =>
            {
                IntVec3 target = ServiceCell;
                if (!target.IsValid || pawn.Position.DistanceToSquared(target) <= QueueJoinRadiusSquared)
                {
                    ReadyForNextToil();
                    return;
                }
                if (!pawn.pather.Moving)
                {
                    if (!pawn.CanReach(target, PathEndMode.OnCell, Danger.Some))
                    {
                        EndJobWith(JobCondition.Incompletable);
                        return;
                    }
                    pawn.pather.StartPath(target, PathEndMode.OnCell);
                }
            };
            yield return approachRegister;

            Toil waitInQueue = new Toil();
            waitInQueue.defaultCompleteMode = ToilCompleteMode.Never;
            waitInQueue.initAction = () =>
            {
                var ticket = QueueRegistry?.Acquire(pawn, Register);
                if (ticket == null)
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                abortedByTimeout = false;
                totalWaitTicks = 0;
                ticketSequence = ticket.Sequence;
                waitStartTick = Find.TickManager.TicksGame;
                serviceTicksAtWaitStart = Register.CustomerServiceTicks;
                continuousUnmannedWaitTicks = 0;
                incomingCashierGraceTicks = 0;
                cachedRegisterManned = Register.IsManned;
                cachedIncomingCashier = Register.HasIncomingCashier;
                LordJob_CustomerVisit lordJob = pawn.Map.lordManager.LordOf(pawn)?.LordJob as LordJob_CustomerVisit;
                maxQueueWaitTicks = lordJob?.GetQueuePatienceForPawn(pawn.thingIDNumber) ?? DefaultMaxQueueWaitTicks;
                if (maxQueueWaitTicks <= 0) maxQueueWaitTicks = DefaultMaxQueueWaitTicks;
                ShopProgressBarUtility.Report(pawn, Mathf.Clamp01(PatienceTicksUsed / (float)Mathf.Max(1, maxQueueWaitTicks)), new Color(0.95f, 0.72f, 0.36f, 0.95f));
                CustomerExpressionUtility.TryShowExpression(pawn, CustomerExpressionEvents.CheckoutQueueStart);
                if (cachedRegisterManned && CheckoutQueueCellUtility.TryReserveServiceCell(Register, ServiceCell, pawn, job))
                {
                    ReadyForNextToil();
                    return;
                }
                if (!UpdateQueueCell(lordJob)) EndJobWith(JobCondition.Incompletable);
            };
            waitInQueue.tickAction = () =>
            {
                MaintainTicket();
                totalWaitTicks++;
                if (pawn.IsHashIntervalTick(FacingUpdateIntervalTicks))
                    FaceCashierOrRegister();
                if (pawn.IsHashIntervalTick(ProgressUpdateIntervalTicks))
                    ShopProgressBarUtility.Report(pawn, Mathf.Min(1f, PatienceTicksUsed / (float)Mathf.Max(1, maxQueueWaitTicks)), new Color(0.95f, 0.72f, 0.36f, 0.95f));

                LordJob_CustomerVisit lordJob = pawn.Map.lordManager.LordOf(pawn)?.LordJob as LordJob_CustomerVisit;
                if (lordJob == null)
                {
                    abortedByTimeout = true;
                    ReadyForNextToil();
                    return;
                }

                if (PatienceTicksUsed >= maxQueueWaitTicks)
                {
                    abortedByTimeout = true;
                    ReadyForNextToil();
                    return;
                }

                if (pawn.IsHashIntervalTick(StaffingCheckIntervalTicks))
                {
                    cachedRegisterManned = Register.IsManned;
                    cachedIncomingCashier = !cachedRegisterManned && Register.HasIncomingCashier;
                }
                if (cachedRegisterManned)
                {
                    continuousUnmannedWaitTicks = 0;
                    incomingCashierGraceTicks = 0;
                }
                else if (cachedIncomingCashier && incomingCashierGraceTicks < MaxIncomingCashierGraceTicks)
                {
                    incomingCashierGraceTicks++;
                }
                else
                {
                    continuousUnmannedWaitTicks++;
                }
                if (continuousUnmannedWaitTicks >= MaxContinuousUnmannedWaitTicks)
                {
                    abortedByTimeout = true;
                    ReadyForNextToil();
                    return;
                }

                if (pawn.IsHashIntervalTick(StaffingCheckIntervalTicks))
                {
                    if (cachedRegisterManned
                        && CheckoutQueueCellUtility.TryReserveServiceCell(Register, ServiceCell, pawn, job))
                    {
                        ReadyForNextToil();
                        return;
                    }
                    if (!UpdateQueueCell(lordJob))
                    {
                        EndJobWith(JobCondition.Incompletable);
                        return;
                    }
                }
            };
            waitInQueue.AddFinishAction(() => ShopProgressBarUtility.Clear(pawn));
            yield return waitInQueue;

            yield return Toils_Jump.JumpIf(finalize, () => abortedByTimeout);
            Toil gotoService = Toils_Goto.GotoCell(TargetIndex.C, PathEndMode.OnCell);
            gotoService.AddPreTickAction(() => MaintainTicket());
            yield return gotoService;

            Toil doService = new Toil();
            doService.defaultCompleteMode = ToilCompleteMode.Never;
            doService.initAction = () =>
            {
                float cashierSpeed = GetCashierServiceSpeed();
                serviceTicksRequired = Mathf.Max(60, Mathf.RoundToInt(ServiceTicks / Mathf.Max(0.2f, cashierSpeed)));
                serviceTicksRemaining = serviceTicksRequired;
                LordJob_CustomerVisit lordJob = pawn.Map.lordManager.LordOf(pawn)?.LordJob as LordJob_CustomerVisit;
                cachedRegisterManned = Register.IsManned;
                cachedIncomingCashier = !cachedRegisterManned && Register.HasIncomingCashier;
                cachedServiceCanProgress = cachedRegisterManned && lordJob != null && IsMyTurn(lordJob);
                CustomerExpressionUtility.TryShowExpression(pawn, CustomerExpressionEvents.CheckoutServiceStart);
            };
            doService.tickAction = () =>
            {
                MaintainTicket();
                totalWaitTicks++;
                if (pawn.IsHashIntervalTick(FacingUpdateIntervalTicks))
                    FaceCashierOrRegister();

                LordJob_CustomerVisit lordJob = pawn.Map.lordManager.LordOf(pawn)?.LordJob as LordJob_CustomerVisit;
                if (lordJob == null)
                {
                    abortedByTimeout = true;
                    ReadyForNextToil();
                    return;
                }

                if (pawn.IsHashIntervalTick(StaffingCheckIntervalTicks))
                {
                    cachedRegisterManned = Register.IsManned;
                    cachedIncomingCashier = !cachedRegisterManned && Register.HasIncomingCashier;
                    cachedServiceCanProgress = cachedRegisterManned && IsMyTurn(lordJob);
                }

                bool atServiceCell = pawn.Position == ServiceCell;
                bool activelyServed = atServiceCell && cachedServiceCanProgress && Register.IsManned;

                if (pawn.IsHashIntervalTick(ProgressUpdateIntervalTicks))
                {
                    if (activelyServed)
                        ShopProgressBarUtility.Report(pawn, 1f - serviceTicksRemaining / (float)Mathf.Max(1, serviceTicksRequired));
                    else
                        ShopProgressBarUtility.Report(pawn, Mathf.Clamp01(PatienceTicksUsed / (float)Mathf.Max(1, maxQueueWaitTicks)), new Color(0.95f, 0.72f, 0.36f, 0.95f));
                }

                if (!activelyServed && PatienceTicksUsed >= maxQueueWaitTicks)
                {
                    abortedByTimeout = true;
                    ReadyForNextToil();
                    return;
                }

                if (!atServiceCell)
                {
                    if (!pawn.pather.Moving || pawn.pather.Destination.Cell != ServiceCell)
                    {
                        if (pawn.CanReach(ServiceCell, PathEndMode.OnCell, Danger.Some))
                            pawn.pather.StartPath(ServiceCell, PathEndMode.OnCell);
                        else
                        {
                            EndJobWith(JobCondition.Incompletable);
                            return;
                        }
                    }
                    return;
                }

                if (cachedRegisterManned)
                {
                    continuousUnmannedWaitTicks = 0;
                    incomingCashierGraceTicks = 0;
                }
                else if (cachedIncomingCashier && incomingCashierGraceTicks < MaxIncomingCashierGraceTicks)
                {
                    incomingCashierGraceTicks++;
                }
                else
                {
                    continuousUnmannedWaitTicks++;
                }
                if (continuousUnmannedWaitTicks >= MaxContinuousUnmannedWaitTicks)
                {
                    abortedByTimeout = true;
                    ReadyForNextToil();
                    return;
                }
                if (!activelyServed) return;

                Register.NotifyCustomerService();
                //原版每 tick 都会递减 ticksLeftThisToil；独立计时只累计实际得到的收银服务。
                serviceTicksRemaining--;
                if (serviceTicksRemaining <= 0)
                {
                    ReadyForNextToil();
                }
            };
            doService.AddFinishAction(() => ShopProgressBarUtility.Clear(pawn));
            yield return doService;

            finalize.defaultCompleteMode = ToilCompleteMode.Instant;
            finalize.initAction = () =>
            {
                LordJob_CustomerVisit lordJob = pawn.Map.lordManager.LordOf(pawn)?.LordJob as LordJob_CustomerVisit;
                if (lordJob == null) return;

                GameComponent_ShopFinanceManager finance = Current.Game?.GetComponent<GameComponent_ShopFinanceManager>();
                GameComponent_ShopAnalyticsManager analytics = Current.Game?.GetComponent<GameComponent_ShopAnalyticsManager>();

                int pawnId = pawn.thingIDNumber;
                int budget = lordJob.GetBudgetForPawn(pawnId);
                Zone_Shop shopZone = lordJob.GetCurrentShop(pawn);
                List<CustomerCartItem> purchasedItems = SnapshotCartItems(lordJob, pawnId);

                if (abortedByTimeout)
                {
                    checkoutCommitted = true;
                    ShopCheckoutContext timeoutContext = BuildCheckoutContext(lordJob, shopZone, finance, pawnId, purchasedItems, 0f, new List<FinanceLineItem>(), 0, true, false, "等太久没轮到收银，离店前没有付款，商品已放回店里");
                    SimShopCheckoutApi.NotifyCheckoutFailed(timeoutContext);
                    CustomerReviewSnapshotBuilder.TryEnqueueReview(pawn, lordJob, shopZone, timeoutContext.billLines, 0, timeoutContext.failReason);
                    HandleCheckoutTimeout(lordJob, finance, pawnId, shopZone);
                    lordJob.GetOrCreateSession(pawn)?.NotifyCheckoutFailed(lordJob, pawn, timeoutContext.failReason);
                    analytics?.RecordCheckoutResult(shopZone, totalWaitTicks, maxQueueWaitTicks, 0, budget, success: false, timeout: true);
                    lordJob.CheckAllCheckoutsDone();
                    return;
                }

                float amountOwed = lordJob.GetAmountOwedForCheckout(pawnId);
                if (amountOwed > 0f)
                {
                    int silverAmount = Mathf.CeilToInt(amountOwed);
                    List<FinanceLineItem> reviewLines = finance?.GetPendingBillLines(pawn) ?? new List<FinanceLineItem>();
                    ShopCheckoutContext checkoutContext = BuildCheckoutContext(lordJob, shopZone, finance, pawnId, purchasedItems, amountOwed, reviewLines, silverAmount, false, true, "");
                    SimShopCheckoutApi.NotifyBuildCheckoutLines(checkoutContext);
                    SimShopCheckoutApi.NotifyBeforeCheckoutCommit(checkoutContext);
                    silverAmount = SimShopCheckoutApi.ModifyPaidSilver(checkoutContext, checkoutContext.paidSilver);
                    checkoutContext.paidSilver = silverAmount;
                    SimApiResult debit = SimShopCustomerApi.DebitFunds(pawn, silverAmount, false);
                    if (!debit.success)
                    {
                        checkoutCommitted = true;
                        lordJob.FailCheckoutAndLeave(pawn, debit.failReason);
                        return;
                    }
                    Register.DepositSilver(silverAmount);
                    finance?.CommitCheckout(pawn, Register, silverAmount);
                    //离店切换会同步中断当前工作，已收款的任务不能再执行失败退货。
                    checkoutCommitted = true;
                    lordJob.ResolveServiceOrdersOnCheckoutPaid(pawn, shopZone);
                    CustomerPurchaseDeliveryUtility.DeliverPurchasedItems(pawn, purchasedItems);
                    lordJob.RecordDeliveredItems(pawnId, purchasedItems);
                    PurchaseOutcomeResolver.TryQueuePostPurchaseJobs(pawn, lordJob, pawnId, shopZone, purchasedItems);
                    if (!checkoutContext.postCheckoutJobs.NullOrEmpty())
                        lordJob.QueuePostCheckoutJobs(pawnId, checkoutContext.postCheckoutJobs);
                    SimShopCheckoutApi.NotifyCheckoutPaid(checkoutContext);
                    CustomerReviewSnapshotBuilder.TryEnqueueReview(pawn, lordJob, shopZone, checkoutContext.billLines, silverAmount, "付款完成");
                    CustomerExpressionUtility.TryShowExpression(pawn, CustomerExpressionEvents.CheckoutPaid);
                    ShopBubbleUtility.ShowSilverPayment(pawn, silverAmount);
                    lordJob.ClearCustomerCart(pawnId);
                    lordJob.GetOrCreateSession(pawn)?.NotifyCheckoutPaid(lordJob, pawn, "付款完成");
                    analytics?.RecordCheckoutResult(shopZone, totalWaitTicks, maxQueueWaitTicks, silverAmount, budget, success: true, timeout: false);
                }
                else
                {
                    List<FinanceLineItem> reviewLines = finance?.GetPendingBillLines(pawn) ?? new List<FinanceLineItem>();
                    ShopCheckoutContext checkoutContext = BuildCheckoutContext(lordJob, shopZone, finance, pawnId, purchasedItems, 0f, reviewLines, 0, false, true, "");
                    SimShopCheckoutApi.NotifyBuildCheckoutLines(checkoutContext);
                    SimShopCheckoutApi.NotifyBeforeCheckoutCommit(checkoutContext);
                    finance?.ClearPendingBill(pawn);
                    checkoutCommitted = true;
                    lordJob.ResolveServiceOrdersOnCheckoutPaid(pawn, shopZone);
                    CustomerPurchaseDeliveryUtility.DeliverPurchasedItems(pawn, purchasedItems);
                    lordJob.RecordDeliveredItems(pawnId, purchasedItems);
                    PurchaseOutcomeResolver.TryQueuePostPurchaseJobs(pawn, lordJob, pawnId, shopZone, purchasedItems);
                    if (!checkoutContext.postCheckoutJobs.NullOrEmpty())
                        lordJob.QueuePostCheckoutJobs(pawnId, checkoutContext.postCheckoutJobs);
                    SimShopCheckoutApi.NotifyCheckoutPaid(checkoutContext);
                    bool needsPostCheckout = lordJob.NeedsPostCheckoutCompletion(pawnId);
                    bool hasCompletedFreeService = lordJob.HasCompletedFreeServiceOrder(pawnId);
                    string reviewReason = needsPostCheckout ? "免费服务等待使用" : hasCompletedFreeService ? "完成免费服务" : "未消费离店";
                    if (!needsPostCheckout
                        && !lordJob.TryEnqueueFreeCompletedServiceReview(pawn, shopZone, "完成免费服务"))
                    {
                        CustomerReviewSnapshotBuilder.TryEnqueueReview(pawn, lordJob, shopZone, checkoutContext.billLines, 0, reviewReason);
                    }
                    lordJob.ClearCustomerCart(pawnId);
                    lordJob.GetOrCreateSession(pawn)?.NotifyCheckoutPaid(lordJob, pawn, reviewReason);
                    analytics?.RecordCheckoutResult(shopZone, totalWaitTicks, maxQueueWaitTicks, 0, budget, success: true, timeout: false);
                }

                lordJob.CheckAllCheckoutsDone();
            };
            yield return finalize;
        }
        //沿用票据持有的等待格，目标不变时不重启路径，空间已满时原地等待。
        private bool UpdateQueueCell(LordJob_CustomerVisit lordJob)
        {
            IntVec3 service = ServiceCell;
            if (!CheckoutQueueCellUtility.IsServiceCellStructurallyUsable(pawn.Map, service, pawn))
            {
                service = CheckoutQueueCellUtility.FindServiceCell(Register, pawn);
                job.SetTarget(TargetIndex.C, service);
            }
            if (!service.IsValid) return false;

            IntVec3 queue = CheckoutQueueCellUtility.FindQueueCell(Register, service, GetQueueIndex(lordJob), pawn);
            job.SetTarget(TargetIndex.B, queue);
            if (!queue.IsValid) pawn.pather.StopDead();
            else if (pawn.Position != queue && (!pawn.pather.Moving || pawn.pather.Destination.Cell != queue))
                pawn.pather.StartPath(queue, PathEndMode.OnCell);
            return true;
        }
        //计算当前顾客在本收银台前面的待付款顾客数量，负责得到稳定的等待格序号。
        private int GetQueueIndex(LordJob_CustomerVisit lordJob)
        {
            return QueueRegistry?.CountAhead(pawn.thingIDNumber) ?? 0;
        }
        //判断当前顾客是否已经轮到在该收银台结账。
        private bool IsMyTurn(LordJob_CustomerVisit lordJob)
        {
            return QueueRegistry?.IsHead(pawn.thingIDNumber) == true;
        }

        //持有有效票据，读档时尚未重建的任务自行补领。
        private void MaintainTicket()
        {
            var queue = QueueRegistry;
            if (queue == null || Register == null) return;
            if (queue.IsQueuedFor(pawn.thingIDNumber, Register.thingIDNumber))
                queue.Touch(pawn.thingIDNumber);
            else if (queue.Acquire(pawn, Register) is { } ticket)
                ticketSequence = ticket.Sequence;
        }

        //已付款、超时和主动打断沿用各自的结束路径。
        private void FinishCheckoutJob(JobCondition condition)
        {
            QueueRegistry?.ReleasePawn(pawn?.thingIDNumber ?? -1);
            ShopProgressBarUtility.Clear(pawn);
            if (checkoutCommitted || condition == JobCondition.Succeeded || pawn == null || pawn.Map == null)
                return;
            LordJob_CustomerVisit lordJob = pawn.Map.lordManager?.LordOf(pawn)?.LordJob as LordJob_CustomerVisit;
            if (lordJob == null) return;
            if (!abortedByTimeout && condition is (JobCondition.Incompletable or JobCondition.ErroredPather)
                && Register != null && lordJob.GetAmountOwedForCheckout(pawn.thingIDNumber) > 0f)
            {
                var session = lordJob.GetOrCreateSession(pawn);
                session.checkoutSearchZone = session.currentShopZoneId;
                (session.unreachableRegisters ??= new HashSet<int>()).Add(Register.thingIDNumber);
                return;
            }
            lordJob.FailCheckoutAndLeave(pawn, "结账工作中断，未付款商品已退回");
        }
        //处理顾客排队超时，负责退回商品、清账并标记服务订单失败或取消。
        private void HandleCheckoutTimeout(LordJob_CustomerVisit lordJob, GameComponent_ShopFinanceManager finance, int pawnId, Zone_Shop shopZone)
        {
            ShopDataUtility.ReturnCartItemsToShop(shopZone, lordJob.GetCartItems(pawnId));

            finance?.ClearPendingBill(pawn);
            lordJob.ResolveServiceOrdersOnCheckoutFailure(pawnId);
            lordJob.ClearCustomerCart(pawnId);
            lordJob.ClearCustomerServiceOrders(pawnId);
            CustomerExpressionUtility.TryShowExpression(pawn, CustomerExpressionEvents.CheckoutTimeout);
            ShopBubbleUtility.ShowTextBubble(pawn, SimTranslation.T("RSMF.Bubble.CheckoutQueueTimeout"), new Color(1f, 0.72f, 0.4f));
        }
        //构建结账公开上下文，负责把内部收银状态安全传递给外部 Hook。
        private ShopCheckoutContext BuildCheckoutContext(
            LordJob_CustomerVisit lordJob,
            Zone_Shop shopZone,
            GameComponent_ShopFinanceManager finance,
            int pawnId,
            List<CustomerCartItem> purchasedItems,
            float amountOwed,
            List<FinanceLineItem> billLines,
            int paidSilver,
            bool timedOut,
            bool success,
            string failReason)
        {
            return new ShopCheckoutContext
            {
                customer = pawn,
                shop = shopZone,
                register = Register,
                internalVisit = lordJob,
                billLines = billLines ?? new List<FinanceLineItem>(),
                amountOwed = amountOwed,
                paidSilver = paidSilver,
                timedOut = timedOut,
                success = success,
                failReason = failReason ?? ""
            };
        }
        //复制顾客当前商品购物车，供付款后购后行为规则读取。
        private static List<CustomerCartItem> SnapshotCartItems(LordJob_CustomerVisit lordJob, int pawnId)
        {
            List<CustomerCartItem> raw = lordJob?.GetCartItems(pawnId);
            if (raw.NullOrEmpty()) return new List<CustomerCartItem>();
            return raw.Where(item => item != null && item.def != null && item.count > 0).ToList();
        }
        //让顾客朝向当前收银员，缺少收银员时朝向收银台。
        private void FaceCashierOrRegister()
        {
            Pawn cashier = Register.CurrentCashier;
            if (cashier != null)
                pawn.rotationTracker.FaceTarget(cashier);
            else
                pawn.rotationTracker.FaceTarget(Register);
        }
        //根据收银员全局工作速度和社交影响力计算收银服务速度。
        private float GetCashierServiceSpeed()
        {
            Pawn cashier = Register.CurrentCashier;
            if (cashier == null || cashier.Destroyed || cashier.Dead)
                return 1f;

            float workSpeed = cashier.GetStatValue(StatDefOf.WorkSpeedGlobal);
            float socialImpact = CashierSocialUtility.GetServiceSocialImpact(cashier);
            return Mathf.Max(0.2f, workSpeed * Mathf.Max(0.5f, socialImpact));
        }
    }
}
