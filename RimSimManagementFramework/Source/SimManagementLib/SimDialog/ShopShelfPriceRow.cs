using System.Collections.Generic;
using System.Linq;
using SimManagementLib.Pojo;
using SimManagementLib.SimThingClass;
using SimManagementLib.SimThingComp;
using SimManagementLib.Tool;
using UnityEngine;
using Verse;

namespace SimManagementLib.SimDialog
{
    //批量操作的含义随定价方式显示在工具栏。
    internal enum ShelfPriceMode { Fixed, Multiplier, Market }

    //保存一个可定位的真实定价对象，槽位复用后旧选择不会命中新商品。
    internal sealed class ShopShelfPriceRow
    {
        internal IShopStorage Shelf;
        internal ThingDef Def;
        internal Thing Instance;
        internal int SlotIndex = -1;
        internal int ItemId = -1;
        internal bool Reserved;
        internal string Name;
        internal string Stock;
        internal float Price;
        internal bool Future => Shelf is Building_UniqueGoodsContainer && SlotIndex < 0;
        internal (IShopStorage, ThingDef, int, int) Key => (Shelf, SlotIndex < 0 ? Def : null, SlotIndex, ItemId);

        //将市场报价、新货倍率和固定标价显示为各自的含义。
        internal string PriceLabel => Future ? "× " + Price.ToString("0.##") : Price > 0f
            ? Price.ToString("0.##") : SimTranslation.T("RSMF.Shelves.Market");

        //按货柜真实数据列出定价项，停售和缺货品种也可预先定价。
        internal static IEnumerable<ShopShelfPriceRow> ForShelf(IShopStorage shelf)
        {
            if (shelf is Building_UniqueGoodsContainer unique)
            {
                yield return new ShopShelfPriceRow { Shelf = shelf, Name = SimTranslation.T("RSMF.Shelves.FutureMultiplier"),
                    Stock = "—", Price = unique.NewGoodsMultiplier };
                foreach (UniqueGoodsSlotData slot in unique.UniqueSlots)
                {
                    if (!slot.IsOccupied) continue;
                    Thing thing = unique.GetStoredThing(slot);
                    if (thing == null && slot.HasPendingSource)
                        thing = unique.GetPendingThing(slot);
                    string name = thing?.LabelCapNoCount ?? (slot.HasPendingSource ? slot.pendingSourceLabel : SimTranslation.T("RSMF.UniqueGoods.Reserved"));
                    yield return new ShopShelfPriceRow { Shelf = shelf, Def = thing?.def, Instance = thing,
                        SlotIndex = slot.index, ItemId = slot.ItemId,
                        Name = (slot.index + 1) + " · " + name, Price = slot.price, Reserved = slot.IsReservedByCustomer,
                        Stock = slot.IsReservedByCustomer ? SimTranslation.T("RSMF.UniqueGoods.Status.Reserved")
                            : slot.HasPendingSource ? SimTranslation.T(slot.automaticallyAssigned ? "RSMF.UniqueGoods.Status.PendingAuto" : "RSMF.UniqueGoods.Status.Pending")
                            : "1" };
                }
                yield break;
            }

            if (shelf is ThingComp_StorageSales sales)
            {
                foreach (ThingDef def in sales.ManagedDefs.OrderBy(d => d.label).ThenBy(d => d.defName))
                {
                    string stock = sales.CountStored(def).ToString();
                    if (!sales.SalesEnabled || !sales.OnSale(def))
                        stock += " · " + SimTranslation.T("RSMF.StorageSales.Filter.Paused");
                    yield return new ShopShelfPriceRow { Shelf = shelf, Def = def, Name = def.LabelCap,
                        Stock = stock, Price = sales.Rule(def)?.price ?? 0f };
                }
                yield break;
            }

            if (!shelf.AllowsCustomerSelfPurchase) yield break;
            var comp = shelf.Host.GetComp<ThingComp_GoodsData>();
            foreach (ThingDef def in shelf.ActiveDefs)
            {
                GoodsItemData item = comp?.FindItemData(def);
                if (item == null) continue;
                int stored = shelf.CountStored(def);
                if (!item.enabled && stored <= 0) continue;
                string stock = stored + " / " + item.count;
                if (!item.enabled) stock += " · " + SimTranslation.T("RSMF.StorageSales.Filter.Paused");
                yield return new ShopShelfPriceRow { Shelf = shelf, Def = def, Name = def.LabelCap,
                    Stock = stock, Price = item.price };
            }
        }

        //已成交预留、无法估价的实物以及不支持此方式的条目不可选取。
        internal bool Allows(ShelfPriceMode mode) => DisabledReason(mode) == null;

        //返回当前条目在指定定价方式下不可选的原因，供复选框悬停提示。
        internal string DisabledReason(ShelfPriceMode mode)
        {
            if (Reserved) return SimTranslation.T("RSMF.Shelves.Disabled.Reserved");
            if (Future) return mode == ShelfPriceMode.Multiplier ? null : SimTranslation.T("RSMF.Shelves.Disabled.FutureOnlyMultiplier");
            if (mode == ShelfPriceMode.Market) return Shelf is ThingComp_StorageSales ? null : SimTranslation.T("RSMF.Shelves.Disabled.MarketOnlyStorageSales");
            if (mode == ShelfPriceMode.Multiplier && SlotIndex >= 0 && (Instance == null || Instance.Destroyed))
                return SimTranslation.T("RSMF.Shelves.Disabled.MissingSource");
            return null;
        }

        //倍率统一按实际或基础市价换算到整银，新货行直接保存倍率。
        internal float CalculatePrice(ShelfPriceMode mode, float amount)
        {
            if (mode == ShelfPriceMode.Market) return 0f;
            if (Future) return amount;
            if (mode == ShelfPriceMode.Fixed) return Mathf.Max(1f, amount);
            if (Shelf is ThingComp_StorageSales) return ThingComp_StorageSales.PriceAtMultiplier(Def, amount);
            float marketValue = SlotIndex >= 0 ? Instance.MarketValue : Def.BaseMarketValue;
            return Mathf.Max(1f, Mathf.Round(marketValue * amount));
        }

        //按柜提交本次价格，只改选中的条目，宿主货架的规则一次提交。
        internal static void Apply(IShopStorage shelf, IEnumerable<(ShopShelfPriceRow row, float price)> changes)
        {
            if (shelf is ThingComp_StorageSales sales)
            {
                var rules = sales.ConfiguredDefs.ToDictionary(def => def, def => sales.Rule(def).Copy());
                foreach (var (row, price) in changes)
                {
                    if (!rules.TryGetValue(row.Def, out GoodsItemData rule))
                    {
                        if (price == 0f) continue;
                        rules[row.Def] = rule = new GoodsItemData { enabled = true, count = 0 };
                    }
                    rule.price = price;
                }
                sales.ApplyRules(rules);
                return;
            }

            foreach (var (row, price) in changes)
            {
                if (shelf is Building_UniqueGoodsContainer unique)
                {
                    if (row.Future) unique.SetNewGoodsMultiplier(price);
                    else unique.SetSlotPrice(row.SlotIndex, price);
                }
                else
                {
                    var comp = shelf.Host.GetComp<ThingComp_GoodsData>();
                    var rule = comp.FindItemData(row.Def);
                    rule.price = price;
                    rule.priceBuffer = null;
                    comp.priceBuffers.Remove(row.Def.defName);
                }
            }
            ShopDataUtility.NotifyShopContentsChanged(shelf.Host);
        }
    }
}
