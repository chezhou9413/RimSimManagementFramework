using SimManagementLib.Pojo;
using SimManagementLib.SimDef;
using SimManagementLib.SimZone;
using System.Collections.Generic;
using Verse;

namespace SimManagementLib.Api
{
    //类职责：汇总顾客动作提供的商店接待能力，供营业校验和顾客生成快照统一调用。
    public static class CustomerActionAttractionUtility
    {
        //判断商店是否存在可用动作提供者，职责是让餐厅柜台等外部设施能满足商店经营设施校验。
        public static bool HasAvailableProvider(Zone_Shop shop)
        {
            if (shop?.Map == null) return false;
            List<CustomerActionDef> actions = DefDatabase<CustomerActionDef>.AllDefsListForReading;
            for (int i = 0; i < actions.Count; i++)
            {
                CustomerActionDef action = actions[i];
                if (action?.Worker?.IsAttractionAvailable(shop) == true)
                    return true;
            }
            return false;
        }

        //汇总商店内可用扩展动作提供的等效设施数量，供无货柜店铺计算评分、规模与动态容量。
        public static int GetTotalAttractionFacilityUnits(Zone_Shop shop)
        {
            if (shop?.Map == null) return 0;
            int total = 0;
            List<CustomerActionDef> actions = DefDatabase<CustomerActionDef>.AllDefsListForReading;
            for (int i = 0; i < actions.Count; i++)
            {
                CustomerActionDef action = actions[i];
                if (action?.Worker == null || !action.Worker.IsAttractionAvailable(shop)) continue;
                int units = action.Worker.GetAttractionFacilityUnits(shop);
                if (units > 0) total += units;
            }
            return total;
        }

        //收集已配置动作的经营阻塞原因，职责是在主动刷新时同步更新扩展快照并保留可读诊断。
        public static string GetBlockReasons(Zone_Shop shop, bool refresh = false)
        {
            var reasons = new List<string>();
            foreach (CustomerActionDef action in DefDatabase<CustomerActionDef>.AllDefsListForReading)
            {
                string reason = action?.Worker?.GetAttractionBlockReason(shop, refresh);
                if (!reason.NullOrEmpty()) reasons.Add(action.LabelCap + "：" + reason);
            }
            return string.Join("；", reasons);
        }

        //没有对外开放的动作时，不为该客群生成访问。
        public static bool MatchesCustomer(Zone_Shop shop, RuntimeCustomerKind customerKind)
            => GetCustomerLimit(shop, customerKind) > 0;

        //同一客群有多个消费去处时，只要其中一个仍可接待就允许到店。
        internal static int GetCustomerLimit(Zone_Shop shop, RuntimeCustomerKind customerKind)
        {
            if (shop?.Map == null || customerKind == null) return 0;
            int limit = 0;
            foreach (var action in DefDatabase<CustomerActionDef>.AllDefsListForReading)
            {
                var worker = action?.Worker;
                if (worker?.CanAttractCustomer(shop, customerKind) != true) continue;
                limit = System.Math.Max(limit, worker.GetAttractionCustomerLimit(shop));
                if (limit == int.MaxValue) break;
            }
            return limit;
        }
    }
}
