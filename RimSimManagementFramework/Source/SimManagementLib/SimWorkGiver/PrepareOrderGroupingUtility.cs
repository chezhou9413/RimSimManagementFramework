using SimManagementLib.Api;
using System.Collections.Generic;

namespace SimManagementLib.SimWorkGiver
{
    //提供现做订单按服务建筑分组的工具，负责减少 WorkGiver 对订单列表的重复扫描。
    internal static class PrepareOrderGroupingUtility
    {

        //将等待制作的订单按服务建筑编号分组，负责让 HasJobOnThing 直接读取指定建筑的订单列表。
        public static Dictionary<int, List<PreparedShopOrder>> BuildGroups(IReadOnlyList<PreparedShopOrder> orders)
        {
            Dictionary<int, List<PreparedShopOrder>> result = new Dictionary<int, List<PreparedShopOrder>>();
            if (orders == null || orders.Count <= 0)
                return result;


            for (int i = 0; i < orders.Count; i++)
                TryAddOrderToGroup(result, orders[i]);

            return result;
        }

        //尝试把单个等待制作订单加入分组，负责供顺序路径复用。
        private static void TryAddOrderToGroup(Dictionary<int, List<PreparedShopOrder>> groups, PreparedShopOrder order)
        {
            if (!IsWaitingPreparationOrder(order) || order.providerThingId < 0)
                return;

            if (!groups.TryGetValue(order.providerThingId, out List<PreparedShopOrder> providerOrders))
            {
                providerOrders = new List<PreparedShopOrder>();
                groups[order.providerThingId] = providerOrders;
            }

            providerOrders.Add(order);
        }

        //判断订单是否正在等待员工制作。
        private static bool IsWaitingPreparationOrder(PreparedShopOrder order)
        {
            return order != null && order.state == PreparedShopOrderState.PaidWaitingPreparation;
        }
    }
}
