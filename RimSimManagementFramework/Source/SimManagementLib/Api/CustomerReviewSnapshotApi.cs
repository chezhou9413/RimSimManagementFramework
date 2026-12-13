using SimManagementLib.Pojo;
using SimManagementLib.SimAI;
using SimManagementLib.SimAI.CustomerVisit;
using SimManagementLib.SimZone;
using System;
using System.Collections.Generic;
using Verse;

namespace SimManagementLib.Api
{
    /// <summary>
    /// 提供顾客评价快照的扩展上下文，负责让外部模组读取结账现场并补充评价资料。
    /// </summary>
    public class CustomerReviewSnapshotContext
    {
        public Pawn customer;
        internal LordJob_CustomerVisit internalVisit;
        public Zone_Shop shop;
        public List<FinanceLineItem> billLines;
        public int paidSilver;
        public string checkoutResult = "";
        public CustomerReviewSnapshot snapshot;

        /// <summary>
        /// 返回顾客类型编号，负责让评价扩展不直接读取访问状态。
        /// </summary>
        public string customerKindId => internalVisit?.customerKindId ?? "";

        /// <summary>
        /// 返回顾客当前访问阶段，负责让评价扩展按只读状态补充快照。
        /// </summary>
        public CustomerVisitStage stage => internalVisit?.GetOrCreateSession(customer)?.Stage ?? CustomerVisitStage.Ended;

        /// <summary>
        /// 判断评价快照是否仍连接到有效访问。
        /// </summary>
        public bool HasValidVisit => internalVisit != null;
    }

    /// <summary>
    /// 提供顾客评价快照的扩展策略，负责让外部模组追加服务体验、售后体验和评分倾向。
    /// </summary>
    public class CustomerReviewSnapshotWorker
    {
        /// <summary>
        /// 在评价快照入队前接收通知，默认不调整快照。
        /// </summary>
        public virtual void BeforeEnqueue(CustomerReviewSnapshotContext context)
        {
        }
    }

    /// <summary>
    /// 提供评价快照扩展的公开注册入口，负责安全调用外部模组的评价补充逻辑。
    /// </summary>
    public static class SimShopReviewApi
    {
        //仅在扩展已记录该业务完成时调用。
        public static void ReleaseReviewKey(string id) =>
            Current.Game?.GetComponent<GameComp.GameComponent_CustomerReviewManager>()?.ReleaseReviewKey(id);

        private static readonly List<CustomerReviewSnapshotWorker> Workers = new List<CustomerReviewSnapshotWorker>();

        //直接保存玩法已计算的评价，不经过模型请求或评价快照队列。
        public static SimApiResult RecordDirectReview(CustomerReviewRecord record)
        {
            var manager = Current.Game?.GetComponent<GameComp.GameComponent_CustomerReviewManager>();
            return manager == null ? SimApiResult.Fail("顾客评价管理器不可用") : manager.RecordDirectReview(record);
        }

        /// <summary>
        /// 注册评价快照扩展策略。
        /// </summary>
        public static bool RegisterSnapshotWorker(CustomerReviewSnapshotWorker worker)
        {
            if (worker == null || Workers.Contains(worker)) return false;
            Workers.Add(worker);
            return true;
        }

        /// <summary>
        /// 注销评价快照扩展策略。
        /// </summary>
        public static bool UnregisterSnapshotWorker(CustomerReviewSnapshotWorker worker)
        {
            return worker != null && Workers.Remove(worker);
        }

        /// <summary>
        /// 通知外部模组补充评价快照，负责隔离外部异常。
        /// </summary>
        public static void NotifyBeforeEnqueue(CustomerReviewSnapshotContext context)
        {
            if (context == null || context.snapshot == null) return;
            for (int i = 0; i < Workers.Count; i++)
            {
                try
                {
                    Workers[i].BeforeEnqueue(context);
                }
                catch (Exception ex)
                {
                    Log.Error($"[SimShop.Review] 外部评价快照 Worker 执行失败: {ex}");
                }
            }
        }
    }
}
