using System.Collections.Generic;
using System.Linq;
using RimWorld;
using SimManagementLib.Pojo;
using SimManagementLib.SimMapComp;
using UnityEngine;
using Verse;
using Verse.AI;

namespace SimManagementLib.SimThingClass
{
    //按本柜的实物筛选规则填充空槽，所有入库仍使用精确搬运任务。
    public partial class Building_UniqueGoodsContainer
    {
        internal const float MaxNewGoodsMultiplier = 1000f;

        private ThingFilter automaticFilter;
        private bool automaticStockEnabled;
        private float newGoodsMultiplier = 1f;
        private HashSet<int> automaticExcludedThingIds = new();
        private ThingDef[] automaticDefs;
        private int nextAutomaticDef;
        private int nextAutomaticSource;

        internal ThingFilter AutomaticFilter => automaticFilter;
        internal bool AutomaticStockEnabled => automaticStockEnabled;
        internal float NewGoodsMultiplier => newGoodsMultiplier;
        internal int AutomaticExcludedCount => automaticExcludedThingIds?.Count ?? 0;

        //判断市价倍率是否在允许范围内。
        internal static bool IsValidMultiplier(float value) => float.IsFinite(value) && value > 0f && value <= MaxNewGoodsMultiplier;

        //记录被玩家手动下架或取消的实物，避免自动上架立刻再次吸回。
        internal void ExcludeFromAutomaticStock(int thingId)
        {
            if (thingId < 0) return;
            automaticExcludedThingIds ??= new HashSet<int>();
            automaticExcludedThingIds.Add(thingId);
        }

        //玩家手动重新上架某件实物时解除自动排除标记。
        internal void ClearAutomaticExclusion(int thingId)
        {
            automaticExcludedThingIds?.Remove(thingId);
        }

        //保存筛选草稿并立即检查一批货源，后续检查随地图货柜巡检分摊。
        internal void SetAutomaticStock(ThingFilter filter, bool enabled)
        {
            automaticFilter = filter;
            automaticStockEnabled = enabled;
            if (!enabled) automaticExcludedThingIds?.Clear();
            automaticDefs = null;
            nextAutomaticDef = 0;
            nextAutomaticSource = 0;
            if (Spawned && Map != null)
                UpdateAutomaticStock(Map.GetComponent<MapComponent_RestockTaskQueue>());
        }

        //保存以后每件新商品使用的市价倍率。
        internal void SetNewGoodsMultiplier(float multiplier)
        {
            if (IsValidMultiplier(multiplier))
                newGoodsMultiplier = multiplier;
        }

        //按新实物的品质、材质及耐久计算基础整银售价。
        private bool TryGetNewGoodsPrice(Thing thing, out float price)
        {
            price = Mathf.Max(1f, Mathf.Round(thing.MarketValue * newGoodsMultiplier));
            return float.IsFinite(price);
        }

        //匹配实物属性，限定品质时排除只有材质而没有品质的物品。
        private bool MatchesAutomaticFilter(Thing thing)
        {
            if (!automaticFilter.Allows(thing)) return false;
            QualityRange quality = automaticFilter.AllowedQualityLevels;
            return quality == QualityRange.All || thing.TryGetQuality(out QualityCategory value) && quality.Includes(value);
        }

        //分批考察地图物品，只占用空槽并保留手选和搬运中的来源。
        internal void UpdateAutomaticStock(MapComponent_RestockTaskQueue queue)
        {
            if (automaticFilter == null || queue == null) return;
            bool released = false;
            foreach (UniqueGoodsSlotData slot in uniqueSlots)
            {
                if (!slot.automaticallyAssigned || !slot.HasPendingSource || queue.IsUniqueRestockInProgress(this, slot))
                    continue;
                Thing source = slot.pendingSource;
                if (automaticStockEnabled && source?.Spawned == true && source.Map == Map
                    && automaticExcludedThingIds?.Contains(source.thingIDNumber) != true
                    && !source.IsForbidden(Faction.OfPlayer) && MatchesAutomaticFilter(source)
                    && !RestockSourceResolver.IsRetailSupply(source) && IsEligibleUniqueThingForSlot(source, slot.index))
                    continue;
                slot.Clear();
                released = true;
            }
            if (released) NotifyUniqueSlotsChanged("释放自动筛选货源");
            if (!automaticStockEnabled || automaticFilter.AllowedDefCount == 0 || uniqueSlots.All(s => s.IsOccupied))
                return;

            automaticDefs ??= automaticFilter.AllowedThingDefs.OrderBy(def => def.shortHash).ToArray();
            var reservations = Map.GetComponent<MapComponent_InventoryReservations>();
            bool assigned = false;
            int inspectedThings = 0;
            int finishedDefs = 0;
            //空品种直接跳过，仅按实际考察的实物数量限流，从上次中断位置继续。
            while (inspectedThings < 128 && finishedDefs < automaticDefs.Length)
            {
                var sources = Map.listerThings.ThingsOfDef(automaticDefs[nextAutomaticDef]);
                if (nextAutomaticSource >= sources.Count)
                {
                    nextAutomaticSource = 0;
                    nextAutomaticDef = (nextAutomaticDef + 1) % automaticDefs.Length;
                    finishedDefs++;
                    continue;
                }
                inspectedThings++;
                Thing source = sources[nextAutomaticSource++];
                if (!source.Spawned || source.IsForbidden(Faction.OfPlayer)
                    || automaticExcludedThingIds?.Contains(source.thingIDNumber) == true
                    || !MatchesAutomaticFilter(source) || !IsEligibleUniqueThing(source)
                    || reservations.Available(source) <= 0
                    || RestockSourceResolver.IsRetailSupply(source) || queue.IsUniqueSourceAssigned(source.thingIDNumber))
                    continue;
                UniqueGoodsSlotData slot = FirstEmptySlotFor(source);
                if (slot == null || !TryGetNewGoodsPrice(source, out float price)
                    || !Map.reachability.CanReach(source.Position, this, PathEndMode.Touch, TraverseParms.For(TraverseMode.PassDoors)))
                    continue;
                AssignPendingSource(slot, source, price, true);
                assigned = true;
                if (uniqueSlots.All(s => s.IsOccupied)) break;
            }
            if (assigned) NotifyUniqueSlotsChanged("自动筛选专业货源");
        }
    }
}
