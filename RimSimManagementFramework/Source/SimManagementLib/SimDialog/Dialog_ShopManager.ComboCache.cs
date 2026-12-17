using SimManagementLib.Tool;
using System.Linq;
using SimManagementLib.Pojo;
using SimManagementLib.SimThingClass;
using SimManagementLib.SimThingComp;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace SimManagementLib.SimDialog
{
    public partial class Dialog_ShopManager
    {
        /// <summary>
        /// 确保套餐页缓存反映当前搜索、货柜商品和套餐内容，负责避免绘制阶段反复扫描列表。
        /// </summary>
        private void EnsureComboUiCache()
        {
            if (curCombo == null)
                return;

            int storageSignature = BuildComboStorageSignature();
            int itemsSignature = BuildComboItemsSignature(curCombo);
            string searchKey = searchQuery ?? "";
            bool comboChanged = cachedCombo != curCombo;

            if (comboChanged || comboStorageCacheSignature != storageSignature || comboItemsCacheSignature != itemsSignature)
                RebuildComboItemCache(itemsSignature);

            bool storageChanged = comboStorageCacheSignature != storageSignature;
            if (storageChanged) RebuildComboSellableCache(storageSignature);
            if (storageChanged || comboSearchCacheKey != searchKey)
            {
                string key = searchKey.Trim();
                comboSellableCache.Clear();
                foreach (ThingDef def in comboGoods)
                    if (CustomGoodsDatabase.MatchesSearch(def, key)) comboSellableCache.Add(def);
                comboSearchCacheKey = searchKey;
            }

            cachedCombo = curCombo;
        }

        /// <summary>
        /// 标记套餐页缓存失效，负责在导入、删除或批量调整后强制刷新列表。
        /// </summary>
        private void InvalidateComboUiCache()
        {
            cachedCombo = null;
            comboSearchCacheKey = "";
            comboStorageCacheSignature = int.MinValue;
            comboItemsCacheSignature = int.MinValue;
            comboSellableCache.Clear();
            comboItemByDefCache.Clear();
            comboReferencePriceCache.Clear();
        }

        /// <summary>
        /// 标记当前套餐物品缓存失效，负责在列表绘制中避免清空正在使用的可售商品缓存。
        /// </summary>
        private void InvalidateComboItemCache()
        {
            comboItemsCacheSignature = int.MinValue;
        }

        /// <summary>
        /// 重建当前套餐物品字典，负责把行查询从线性扫描降为字典查询。
        /// </summary>
        private void RebuildComboItemCache(int itemsSignature)
        {
            comboItemByDefCache.Clear();
            if (curCombo?.items != null)
            {
                for (int i = 0; i < curCombo.items.Count; i++)
                {
                    ComboItem item = curCombo.items[i];
                    if (item?.def != null)
                        comboItemByDefCache[item.def] = item;
                }
            }

            PruneComboCountBuffers();
            comboItemsCacheSignature = itemsSignature;
        }

        //只收集实际在售商品。优先使用选中货柜的价格，其余取首个已定价货柜。
        private void RebuildComboSellableCache(int storageSignature)
        {
            comboReferencePriceCache.Clear();
            Building_SimContainer selected = GetSelectedStorage();
            foreach (Building_SimContainer storage in storages)
            {
                if (storage == null || storage.Destroyed) continue;
                ThingComp_GoodsData comp = storage.GetComp<ThingComp_GoodsData>();
                if (comp == null || !comp.AllowsGoodsCategory(comp.ActiveGoodsDefName)) continue;
                RuntimeGoodsCategory category = GoodsCatalog.GetCategory(comp.ActiveGoodsDefName);
                if (category == null) continue;
                foreach (var entry in comp.itemData)
                {
                    GoodsItemData data = entry.Value;
                    if (data?.enabled != true || data.count <= 0) continue;
                    ThingDef def = category.FindDef(entry.Key);
                    if (def == null || !comp.AllowsThingDef(def)) continue;
                    if (!comboReferencePriceCache.TryGetValue(def, out float price) || price <= 0f
                        || (storage == selected && data.price > 0f))
                        comboReferencePriceCache[def] = data.price > 0f ? Mathf.Max(1f, data.price) : 0f;
                }
            }
            foreach (var sales in ShopDataUtility.GetRetailStorages(shopZone).OfType<ThingComp_StorageSales>())
            {
                foreach (ThingDef def in sales.ActiveDefs)
                {
                    if (!comboReferencePriceCache.TryGetValue(def, out float price) || price <= 0f)
                        comboReferencePriceCache[def] = sales.Rule(def)?.price ?? 0f;
                }
            }
            comboGoods.Clear();
            comboGoods.AddRange(comboReferencePriceCache.Keys);
            comboGoods.Sort((a, b) => string.Compare(a.label, b.label, System.StringComparison.CurrentCulture));
            foreach (ThingDef def in comboGoods)
                if (comboReferencePriceCache[def] <= 0f) comboReferencePriceCache[def] = CustomerPriceUtility.GetReferenceMarketValue(def);
            comboStorageCacheSignature = storageSignature;
        }

        /// <summary>
        /// 返回当前套餐中指定商品项，负责给行绘制使用缓存字典。
        /// </summary>
        private ComboItem GetCachedComboItem(ThingDef thingDef)
        {
            if (thingDef == null)
                return null;

            comboItemByDefCache.TryGetValue(thingDef, out ComboItem item);
            return item;
        }

        /// <summary>
        /// 返回套餐项数量输入缓存，负责避免每帧重新创建数字文本。
        /// </summary>
        private string GetComboCountBuffer(ThingDef thingDef, int count)
        {
            string key = thingDef?.defName ?? "";
            if (string.IsNullOrEmpty(key))
                return count.ToString();

            if (!comboItemCountBuffers.TryGetValue(key, out string buffer))
            {
                buffer = count.ToString();
                comboItemCountBuffers[key] = buffer;
            }

            return buffer;
        }

        /// <summary>
        /// 更新套餐项数量输入缓存，负责让 TextFieldNumeric 的编辑中间态跨帧保留。
        /// </summary>
        private void SetComboCountBuffer(ThingDef thingDef, string buffer)
        {
            string key = thingDef?.defName ?? "";
            if (!string.IsNullOrEmpty(key))
                comboItemCountBuffers[key] = buffer ?? "";
        }

        /// <summary>
        /// 清理不再属于当前套餐的数量输入缓存，负责避免长期积累无效字符串。
        /// </summary>
        private void PruneComboCountBuffers()
        {
            List<string> removeKeys = new List<string>();
            foreach (string key in comboItemCountBuffers.Keys)
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(key);
                if (def == null || !comboItemByDefCache.ContainsKey(def))
                    removeKeys.Add(key);
            }

            for (int i = 0; i < removeKeys.Count; i++)
                comboItemCountBuffers.Remove(removeKeys[i]);
        }

        /// <summary>
        /// 返回套餐估价参考价，负责优先使用缓存并在缓存缺失时回退到旧逻辑。
        /// </summary>
        private float GetCachedReferencePriceForCombo(ThingDef thingDef)
        {
            if (thingDef == null)
                return 1f;

            if (comboReferencePriceCache.TryGetValue(thingDef, out float price))
                return price;

            return GetReferencePriceForCombo(thingDef);
        }

        /// <summary>
        /// 计算货柜商品状态签名，负责判断可售列表和参考价是否需要重建。
        /// </summary>
        private int BuildComboStorageSignature()
        {
            unchecked
            {
                int hash = 17;
                for (int i = 0; i < storages.Count; i++)
                {
                    Building_SimContainer storage = storages[i];
                    if (storage == null || storage.Destroyed)
                        continue;

                    hash = hash * 31 + storage.thingIDNumber;
                    ThingComp_GoodsData comp = storage.GetComp<ThingComp_GoodsData>();
                    hash = hash * 31 + (comp?.ActiveGoodsDefName?.GetHashCode() ?? 0);
                    if (comp?.itemData == null)
                        continue;

                    foreach (KeyValuePair<string, GoodsItemData> pair in comp.itemData)
                    {
                        GoodsItemData data = pair.Value;
                        if (data == null || !data.enabled)
                            continue;

                        hash = hash * 31 + (pair.Key?.GetHashCode() ?? 0);
                        hash = hash * 31 + data.count;
                        hash = hash * 31 + Mathf.RoundToInt(data.price * 100f);
                    }
                }

                foreach (var sales in ShopDataUtility.GetRetailStorages(shopZone).OfType<ThingComp_StorageSales>())
                    hash = hash * 31 + System.HashCode.Combine(sales.Host.thingIDNumber, sales.StoredCountVersion);
                hash = hash * 31 + selectedStorageThingId;
                return hash;
            }
        }

        /// <summary>
        /// 计算套餐物品签名，负责判断当前套餐物品字典是否需要重建。
        /// </summary>
        private static int BuildComboItemsSignature(ComboData combo)
        {
            unchecked
            {
                int hash = 23;
                List<ComboItem> items = combo?.items;
                if (items == null)
                    return hash;

                for (int i = 0; i < items.Count; i++)
                {
                    ComboItem item = items[i];
                    hash = hash * 31 + (item?.def?.defName?.GetHashCode() ?? 0);
                    hash = hash * 31 + (item?.count ?? 0);
                }

                return hash;
            }
        }
    }
}
