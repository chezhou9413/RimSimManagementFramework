using System.Linq;
using RimSimHotelExtension.GameComp;
using RimSimHotelExtension.Tool;
using SimManagementLib.Api;
using SimManagementLib.Pojo;
using SimManagementLib.SimAI;
using SimManagementLib.SimZone;
using Verse;
using Verse.AI;

namespace RimSimHotelExtension.Spa
{
    //通过通用顾客动作接口提供温泉，散客和住客使用相同的候选与订单流程。
    public sealed class SpaActionWorker : CustomerActionWorker
    {
        //只查询资金、开放设施和冷却，不提前预约池位或创建业务记录。
        public override bool CanRun(CustomerActionContext context, out string reason)
        {
            return TrySelectSpa(context, out _, out reason);
        }

        //同时返回通过条件检查的设施，建单无需重复寻路。
        private bool TrySelectSpa(CustomerActionContext context, out Building_HotelSpa spa, out string reason)
        {
            spa = null;
            if (!base.CanRun(context, out reason)) return false;
            string issue = SpaMapComponent.AdmissionIssue(context.customer, context.shop);
            if (issue != null)
            {
                reason = HotelText.T(issue);
                return false;
            }
            var hotel = HotelMapComponent.For(context.customer.Map);
            if (hotel.DeskFor(context.shop) == null)
            {
                reason = HotelText.T("RSH.Text.SpaNeedsReceptionDesk");
                return false;
            }
            if (hotel.BestDeskFor(context.shop, context.customer, out _) == null)
            {
                reason = HotelText.T("RSH.Text.CannotReachSpaTicketDesk");
                return false;
            }
            if (!SpaMapComponent.For(context.customer.Map).CanBathe(context.customer))
            {
                reason = HotelText.T("RSH.Text.AlreadyBathedTodayOrStillOnCooldown");
                return false;
            }
            spa = FindSpa(context);
            if (spa != null) return true;
            reason = HotelText.T("RSH.Text.NoAffordableReachableSpaWithLockersIsOpen");
            return false;
        }

        //允许只有温泉动作的商店进入框架到客候选。
        public override bool IsAttractionAvailable(Zone_Shop shop)
        {
            return base.IsAttractionAvailable(shop) && SpaMapComponent.For(shop.Map).Pools
                .Any(s => s.Shop == shop && s.Operational) && HasLocker(shop)
                && HotelMapComponent.For(shop.Map).DeskFor(shop) != null;
        }

        //住客专享的温泉仍可供本店住客选用，但不引入任何独立散客。
        public override bool CanAttractCustomer(Zone_Shop shop, RuntimeCustomerKind kind)
            => base.CanAttractCustomer(shop, kind) && !HotelMapComponent.For(shop.Map).SettingsFor(shop).SpaGuestsOnly(shop);

        //对外名额取池位和衣柜的较小值，住客专享时不扩大普通客流。
        public override int GetAttractionFacilityUnits(Zone_Shop shop)
            => IsAttractionAvailable(shop) && !HotelMapComponent.For(shop.Map).SettingsFor(shop).SpaGuestsOnly(shop)
                ? SpaMapComponent.For(shop.Map).CapacityFor(shop) : 0;

        //限制以温泉为唯一目的的访客，包括已经出发但尚未排队的人。
        public override int GetAttractionCustomerLimit(Zone_Shop shop)
            => SpaMapComponent.For(shop.Map).CapacityFor(shop);

        //未满足基础营业条件时向经营界面解释原因，满员只是正常排队。
        public override string GetAttractionBlockReason(Zone_Shop shop, bool refresh = false)
        {
            if (!base.IsAttractionAvailable(shop)) return "";
            if (HotelMapComponent.For(shop.Map).DeskFor(shop) == null)
                return HotelText.T("RSH.Text.SpaNeedsReceptionDesk");
            if (!HasLocker(shop)) return HotelText.T("RSH.Text.TheSpaNeedsAnApparelLocker");
            return IsAttractionAvailable(shop) ? "" : HotelText.T("RSH.Text.SpaClosedUnpoweredOrBroken");
        }

        //休闲不足时更容易选中泡汤，仍保留其他店铺动作的选择机会。
        public override float GetSelectionWeight(CustomerActionContext context)
        {
            return (def?.selectionWeight ?? 1f) * (0.35f + 2f * (1f - (context.customer.needs?.joy?.CurLevel ?? 0.5f)));
        }

        //最终选中后才建立排队会话与通用动作订单。
        public override CustomerActionOrder CreateOrder(CustomerActionContext context)
        {
            if (!TrySelectSpa(context, out var spa, out _)) return null;
            SpaSession session = SpaMapComponent.For(context.customer.Map).Enqueue(context.customer, spa, context.shop);
            return new CustomerActionOrder
            {
                actionDefName = def.defName, customerThingId = context.customer.thingIDNumber,
                shopZoneId = context.shop.ID, targetThingId = spa.thingIDNumber, targetLabel = spa.LabelCap,
                createdTick = session.createdTick, state = CustomerActionOrderState.Active,
                externalData = session.id.ToString(), billAmount = 0f
            };
        }

        //从已保存的会话恢复，不再重新检查本次已经占用的冷却或余额。
        public override bool CanStartOrder(CustomerActionContext context, out string reason)
        {
            if (!base.CanStartOrder(context, out reason)) return false;
            SpaSession session = SessionFor(context);
            if (session != null && !session.IsTerminal && session.customer == context.customer
                && session.spa != null && session.spa.Operational && session.spa.Shop == context.shop) return true;
            reason = session?.endReason.NullOrEmpty() == false ? HotelText.Display(session.endReason)
                : HotelText.T("RSH.Text.SpaSessionIsNoLongerAvailable");
            return false;
        }

        //动作订单编号保存在 Job.count，读档和重新分配任务均能恢复同一会话。
        public override Job MakeJobForOrder(CustomerActionContext context)
        {
            SpaSession session = SessionFor(context);
            if (session == null) return null;
            session.actionOrderId = context.order.orderId;
            Job job = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("RSH_UseSpa"), session.spa);
            job.count = context.order.orderId;
            return job;
        }

        //票款已经单独入账，完成时只登记消费次数，绝不追加第二份账单。
        public override void NotifyOrderCompleted(CustomerActionContext context)
        {
            context.CompleteOrder();
            NotifyActionCompleted(context);
        }

        //任何通用框架取消入口都回到同一退款和归还衣物路径。
        public override void NotifyOrderCanceled(CustomerActionContext context, string reason)
        {
            SpaMapComponent.For(context?.customer?.Map)?.Abort(SessionFor(context), reason);
        }

        //解析跨框架订单保存的温泉会话编号。
        public static SpaSession SessionFor(CustomerActionContext context)
        {
            return int.TryParse(context?.order?.externalData, out int id)
                ? SpaMapComponent.For(context.customer.Map)?.Find(id) : null;
        }

        //候位与已预订者共用池位上限，优先选择等待人数少且更近的池。
        private static Building_HotelSpa FindSpa(CustomerActionContext context)
        {
            Pawn pawn = context.customer;
            Zone_Shop shop = context.shop;
            SpaMapComponent manager = SpaMapComponent.For(shop.Map);
            if (!manager.HasRoomFor(shop)) return null;
            bool hasReachableLocker = manager.Lockers
                .Any(l => l.Available && shop.ContainsCell(l.Position) && pawn.CanReach(l, PathEndMode.Touch, Danger.None));
            if (!hasReachableLocker) return null;

            int funds = SimShopCustomerApi.GetAvailableFunds(pawn);
            return manager.Pools
                .Where(s => s.Shop == shop && s.Operational && s.TicketPrice >= 0 && s.TicketPrice <= funds
                    && s.TicketPrice <= context.remainingBudget
                    && manager.OccupiedCount(s) + manager.WaitingCount(s) < s.Capacity
                    && pawn.CanReach(s, PathEndMode.Touch, Danger.None))
                .OrderBy(s => manager.WaitingCount(s))
                .ThenBy(s => s.Position.DistanceToSquared(pawn.Position))
                .FirstOrDefault();
        }

        //有柜位设施即可排队，不要求候选查询时实际占柜。
        private static bool HasLocker(Zone_Shop shop)
        {
            return shop?.Map != null && SpaMapComponent.For(shop.Map).Lockers
                .Any(l => l.Spawned && shop.ContainsCell(l.Position));
        }
    }
}
