using RimWorld;
using SimManagementLib.SimThingClass;
using System;
using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace SimManagementLib.SimMapComp
{
    //补货货源解析器，职责是使用原版区域搜索查找普通货源并批量解析专业货源编号。
    internal sealed class RestockSourceResolver
    {
        private readonly Map map;
        private readonly Dictionary<int, Thing> exactThingsById = new Dictionary<int, Thing>();
        private readonly HashSet<int> unresolvedExactThingIds = new HashSet<int>();
        private MapComponent_InventoryReservations cachedInventoryReservations;

        //避免店员从正在营业的货柜抽货或把货架当作自己的货源。
        internal static bool IsRetailSupply(Thing thing) =>
            thing?.Spawned == true && thing.GetSlotGroup()?.parent is Building host && ShopStorage.For(host) is IShopStorage storage
            && (storage is Building_SimContainer || storage.AllowsCustomerSelfPurchase);

        //创建当前地图的货源解析器。
        public RestockSourceResolver(Map map)
        {
            this.map = map;
        }

        //缓存地图的跨岗位库存预留组件，避免物品遍历与区域搜索回调重复扫描地图组件列表。
        private MapComponent_InventoryReservations InventoryReservations
            => cachedInventoryReservations ??= map?.GetComponent<MapComponent_InventoryReservations>();

        //记录玩家刚选择或运行中已经解析出的专业货源。
        public void RememberExactThing(Thing thing)
        {
            if (thing == null || thing.thingIDNumber < 0)
                return;
            exactThingsById[thing.thingIDNumber] = thing;
            unresolvedExactThingIds.Remove(thing.thingIDNumber);
        }

        //最后一个槽位释放货源后解除索引引用，长期自动补货只保留待搬运物品。
        public void ForgetExactThing(int thingId)
        {
            exactThingsById.Remove(thingId);
            unresolvedExactThingIds.Remove(thingId);
        }

        //按编号解析专业货源，未命中时把多个编号合并到一次地图扫描中。
        public Thing ResolveExactThing(int thingId, bool allowBatchScan, out bool confirmedDestroyed)
        {
            confirmedDestroyed = false;
            if (thingId < 0)
                return null;

            if (exactThingsById.TryGetValue(thingId, out Thing cached))
            {
                confirmedDestroyed = cached == null || cached.Destroyed;
                return cached;
            }

            unresolvedExactThingIds.Add(thingId);
            if (allowBatchScan)
                ResolveExactThingsBatch();

            if (!exactThingsById.TryGetValue(thingId, out cached))
                return null;
            confirmedDestroyed = cached == null || cached.Destroyed;
            return cached;
        }

        //快速判断地图是否存在基础状态有效的普通货源，不执行预约或可达查询。
        public bool HasPotentialBulkSupply(IShopStorage storage, ThingDef thingDef, bool forced = false)
        {
            if (storage == null || thingDef == null || storage.Host.Map != map)
                return false;
            List<Thing> candidates = map.listerThings?.ThingsOfDef(thingDef);
            if (candidates == null)
                return false;
            MapComponent_InventoryReservations reservations = InventoryReservations;
            for (int i = 0; i < candidates.Count; i++)
            {
                Thing thing = candidates[i];
                if (thing == null || thing.Destroyed || !thing.Spawned || thing.Map != map || thing.stackCount <= 0)
                    continue;
                if (!storage.AllowsRestockSource(thing)
                    || (reservations != null && reservations.Available(thing, null, null, null, forced) <= 0)
                    || IsRetailSupply(thing))
                    continue;
                return true;
            }
            return false;
        }

        //轻量判断指定员工是否存在可预约且未禁用的普通货源，供值班让位校验且不触发寻路预算。
        public bool HasPotentialBulkSupplyForPawn(Pawn pawn, IShopStorage storage, ThingDef thingDef)
        {
            if (pawn?.Map != map || storage == null || thingDef == null || storage.Host.Map != map)
                return false;
            if ((pawn.carryTracker?.MaxStackSpaceEver(thingDef) ?? 0) <= 0)
                return false;
            List<Thing> candidates = map.listerThings?.ThingsOfDef(thingDef);
            if (candidates == null)
                return false;
            MapComponent_InventoryReservations reservations = InventoryReservations;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (IsBulkSupplyCandidate(pawn, storage, candidates[i], thingDef, reservations, false))
                    return true;
            }
            return false;
        }

        //查找当前 Pawn 最近的普通补货货源，深度模式只执行兜底搜索以避免重复区域查询。
        public Thing FindBulkSupply(Pawn pawn, IShopStorage storage, ThingDef thingDef, bool allowDeepSearch, bool forced = false)
        {
            if (pawn?.Map != map || storage == null || thingDef == null)
                return null;

            List<Thing> candidates = map.listerThings?.ThingsOfDef(thingDef);
            if (candidates == null || candidates.Count <= 0)
                return null;

            MapComponent_InventoryReservations reservations = InventoryReservations;
            Predicate<Thing> validator = thing => IsBulkSupplyCandidate(pawn, storage, thing, thingDef, reservations, forced);
            if (!allowDeepSearch)
            {
                return GenClosest.ClosestThing_Regionwise_ReachablePrioritized(
                    pawn.Position,
                    map,
                    ThingRequest.ForDef(thingDef),
                    PathEndMode.ClosestTouch,
                    TraverseParms.For(pawn, Danger.Deadly),
                    9999f,
                    validator,
                    null,
                    0,
                    30);
            }

            //近距区域已经查过，深搜直接检查地图上该品种的实际堆叠及可达性。
            return GenClosest.ClosestThing_Global_Reachable(
                pawn.Position,
                map,
                candidates,
                PathEndMode.ClosestTouch,
                TraverseParms.For(pawn, Danger.Deadly),
                9999f,
                validator);
        }

        //清空全部运行时货源索引。
        public void Clear()
        {
            exactThingsById.Clear();
            unresolvedExactThingIds.Clear();
        }

        //批量扫描地图和搬运者以解析所有尚未命中的专业货源编号。
        private void ResolveExactThingsBatch()
        {
            if (unresolvedExactThingIds.Count <= 0)
                return;

            List<Thing> things = map?.listerThings?.AllThings;
            if (things != null)
            {
                for (int i = 0; i < things.Count && unresolvedExactThingIds.Count > 0; i++)
                    TryResolveExactThing(things[i]);
            }

            IReadOnlyList<Pawn> pawns = map?.mapPawns?.AllPawnsSpawned;
            if (pawns == null)
                return;
            for (int i = 0; i < pawns.Count && unresolvedExactThingIds.Count > 0; i++)
                TryResolveExactThing(pawns[i]?.carryTracker?.CarriedThing);
        }

        //尝试把一个 Thing 写入待解析专业货源索引。
        private void TryResolveExactThing(Thing thing)
        {
            if (thing == null || !unresolvedExactThingIds.Contains(thing.thingIDNumber))
                return;
            exactThingsById[thing.thingIDNumber] = thing;
            unresolvedExactThingIds.Remove(thing.thingIDNumber);
        }

        //判断地图物品是否可作为指定 Pawn 的普通货柜货源，玩家强制指令允许抢占其他普通预约。
        private static bool IsBulkSupplyCandidate(Pawn pawn, IShopStorage storage, Thing thing, ThingDef thingDef, MapComponent_InventoryReservations reservations, bool forced)
        {
            if (pawn == null || storage == null || thing == null || thingDef == null)
                return false;
            if (thing.Destroyed || !thing.Spawned || thing.stackCount <= 0 || thing.def != thingDef)
                return false;
            if (thing.Map != pawn.Map || storage.Host.Map != pawn.Map || thing.IsForbidden(pawn))
                return false;
            if (!storage.AllowsRestockSource(thing)
                || (reservations != null && reservations.Available(thing, null, pawn, null, forced) <= 0)
                || IsRetailSupply(thing))
                return false;
            return pawn.CanReserve(thing, 1, -1, null, forced);
        }
    }
}
