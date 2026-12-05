using System.Collections.Generic;
using RimWorld;
using SimManagementLib.SimThingClass;
using SimManagementLib.SimThingComp;
using Verse;

namespace RimSimRestaurantExtension.Inventory
{
    //识别殖民地仓储，供餐厅货柜补货和配料统计使用。
    public static class RestaurantColonyStorage
    {
        //通过实物所在储存格识别储存区和未开启货柜销售的玩家仓储建筑。
        public static bool Contains(Map map, Thing thing)
        {
            if (thing?.Spawned != true || thing.Map != map) return false;
            var parent = thing.GetSlotGroup()?.parent;
            if (parent is Zone_Stockpile) return true;
            if (parent is not Building building || building.Faction != Faction.OfPlayer || building is Building_SimContainer)
                return false;
            return building.GetComp<ThingComp_StorageSales>()?.AllowsCustomerSelfPurchase != true;
        }

        //枚举实际仓储中的物品，供一键配料统计殖民地库存。
        public static IEnumerable<Thing> Items(Map map)
        {
            foreach (var group in map.haulDestinationManager.AllGroupsListForReading)
                foreach (Thing thing in group.HeldThings)
                    if (Contains(map, thing)) yield return thing;
        }
    }
}
