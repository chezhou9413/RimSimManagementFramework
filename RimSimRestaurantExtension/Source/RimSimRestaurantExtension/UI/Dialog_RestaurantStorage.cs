using SimManagementLib.Tool;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using RimSimRestaurantExtension.Buildings;
using RimSimRestaurantExtension.Inventory;
using RimSimRestaurantExtension.Tool;
using SimManagementLib.Api;
using SimManagementLib.SimThingComp;
using UnityEngine;
using Verse;
namespace RimSimRestaurantExtension.UI
{
    //编辑餐厅货柜库存草稿，职责是统一筛选、补货目标、上架与交付方式并在保存后生效。
    public sealed class Dialog_RestaurantStorage : Window
    {
        private readonly Building_RestaurantStorage cabinet;
        private readonly Dictionary<string, GoodsItemData> draft;
        private readonly Dictionary<ThingDef, RestaurantStockRule> rules;
        private readonly List<ThingDef> items;
        private readonly List<ThingDef> registeredProducts;
        private Vector2 scroll;
        private string search = "";
        public override Vector2 InitialSize => new Vector2(Mathf.Min(1040f, Verse.UI.screenWidth - 48f), Mathf.Min(740f, Verse.UI.screenHeight - 48f));

        //复制库存与上架规则，职责是让关闭窗口丢弃全部未提交内容。
        public Dialog_RestaurantStorage(Building_RestaurantStorage cabinet)
        {
            this.cabinet = cabinet;
            draft = cabinet.Goods.CloneItemData();
            items = cabinet.ActiveDefs.OrderBy(t => t.label).ToList();
            registeredProducts = cabinet.registeredProducts.ToList();
            rules = cabinet.saleRules.ToDictionary(r => r.item, r => r.Clone());
            foreach (var item in items)
            {
                var product = cabinet.Product(item);
                if (!draft.ContainsKey(item.defName)) draft[item.defName] = new GoodsItemData
                { count = 1, price = product.defaultPrice > 0 ? product.defaultPrice : Mathf.Max(1f, item.BaseMarketValue * 1.5f) };
                if (!rules.ContainsKey(item)) rules[item] = new RestaurantStockRule
                { item = item, mode = product.deliveryMode, portions = product.defaultCount };
            }
            doCloseX = true;
            closeOnAccept = false;
            absorbInputAroundWindow = true;
        }

        //绘制统一表格，职责是为标题、搜索、正文和保存栏分别保留空间。
        public override void DoWindowContents(Rect rect)
        {
            using (new RestaurantGuiScope())
            {
                if (!cabinet.Spawned) { Close(); return; }
                float h = RestaurantUiStyle.ControlHeight(), row = h + 12f;
                float y = ShopUiVisualUtility.DrawPageHeading(rect, cabinet.LabelCap,
                    cabinet.IsRefrigerator ? SimTranslation.T("RSR.UI.KitchenStockHint") : SimTranslation.T("RSR.UI.SaleStockHint"), true);
                int total = draft.Values.Where(d => d.enabled).Sum(d => d.count);
                y += ShopUiVisualUtility.DrawMetrics(new Rect(0, y, rect.width, 0),
                    new[] { SimTranslation.T("RSR.UI.CurrentStock"), SimTranslation.T("RSR.UI.PendingStock"), SimTranslation.T("RSR.UI.StockTarget") },
                    new[] { cabinet.CountTotalStored() + " / " + cabinet.MaxTotalCapacity,
                        SimTranslation.T("RSR.UI.ItemCount", (cabinet.CountTotalPendingIn(false)).Named("count")), SimTranslation.T("RSR.UI.ItemCount", (total).Named("count")) }, rect.height < 580f) + 10f;
                string status = cabinet.IsRefrigerator ? cabinet.IsCooling ? SimTranslation.T("RSR.UI.CoolingHint") : SimTranslation.T("RSR.UI.UnpoweredCoolingHint") : SimTranslation.T("RSR.UI.SaleStockStatus");
                string sourceIssue = cabinet.RestockSourceIssue;
                if (!sourceIssue.NullOrEmpty()) status += "\n" + sourceIssue;
                float statusHeight = ShopUiVisualUtility.NoticeHeight(status, rect.width);
                ShopUiVisualUtility.DrawNotice(new Rect(0, y, rect.width, statusHeight), status,
                    cabinet.IsRefrigerator && !cabinet.IsCooling || !sourceIssue.NullOrEmpty());
                y += statusHeight + 8f;
                float registerWidth = Mathf.Max(140f, Text.CalcSize(SimTranslation.T("RSR.UI.RegisterProduct")).x + 24f);
                string next = ShopUiVisualUtility.DrawSearchField(new Rect(0, y, rect.width - registerWidth - 8f, h), search, SimTranslation.T("RSR.UI.SearchStock"));
                if (RestaurantUiStyle.DrawSecondaryButton(new Rect(rect.width - registerWidth, y, registerWidth, h), SimTranslation.T("RSR.UI.RegisterProduct")))
                    OpenRegistration();
                if (next != search) { search = next; scroll = Vector2.zero; }
                y += h + 10f;
                float footer = rect.height - h - RestaurantUiStyle.LineHeight(GameFont.Small) - 12f;
                float width = Mathf.Max(cabinet.IsRefrigerator ? 620f : 850f, rect.width - 16f);
                var shown = items.Where(t => RestaurantFoodUtility.MatchesSearch(t, search)).ToList();
                Rect outer = new Rect(0, y, rect.width, Mathf.Max(0f, footer - y - 10f));
                ShopUiVisualUtility.DrawSection(outer);
                if (shown.Count == 0) RestaurantBusinessUiUtility.DrawEmpty(outer, SimTranslation.T("RSR.UI.NoStockMatch"));
                else
                {
                    Rect view = new Rect(0, 0, width, Mathf.Max(outer.height - 16f, h + shown.Count * row));
                    Widgets.BeginScrollView(outer, ref scroll, view);
                    try
                    {
                        DrawRow(new Rect(0, 0, width, h), null, true);
                        for (int i = 0; i < shown.Count; i++)
                        {
                            var cell = new Rect(0, h + i * row, width, row);
                            ShopUiVisualUtility.DrawTableRowBackground(cell, i, draft[shown[i].defName].enabled);
                            DrawRow(cell, shown[i], false);
                        }
                    }
                    finally { Widgets.EndScrollView(); }
                }
                bool over = total > cabinet.MaxTotalCapacity;
                ShopUiVisualUtility.DrawCellLabel(new Rect(0, footer, rect.width, RestaurantUiStyle.LineHeight(GameFont.Small)),
                    over ? SimTranslation.T("RSR.UI.StockOverCapacity") : SimTranslation.T("RSR.UI.StockSaveHint"),
                    over ? RestaurantUiStyle.Warning : RestaurantUiStyle.MutedText);
                float bottom = rect.height - h;
                string restockLabel = SimTranslation.T("RSR.UI.RestockSavedTargets");
                string cancelLabel = SimTranslation.T("RSR.UI.Cancel");
                string saveLabel = SimTranslation.T("RSR.UI.SaveStock");
                float restockW = Mathf.Clamp(Text.CalcSize(restockLabel).x + 24f, 150f, rect.width * 0.42f);
                float saveW = Mathf.Clamp(Text.CalcSize(saveLabel).x + 26f, 130f, rect.width * 0.28f);
                float cancelW = Mathf.Clamp(Text.CalcSize(cancelLabel).x + 24f, 92f, rect.width * 0.2f);
                Rect restockRect = new Rect(0, bottom, restockW, h);
                if (RestaurantUiStyle.DrawSecondaryButton(restockRect, restockLabel))
                    SimShopUiApi.RequestSavedRestock(cabinet);
                TooltipHandler.TipRegion(restockRect, SimTranslation.T("RSR.UI.RestockSavedTargetsTip"));
                if (RestaurantUiStyle.DrawSecondaryButton(new Rect(rect.width - saveW - cancelW - 10f, bottom, cancelW, h), cancelLabel)) Close();
                if (RestaurantUiStyle.DrawPrimaryButton(new Rect(rect.width - saveW, bottom, saveW, h), saveLabel, !over)) Save();
            }
        }

        //沿用普通货柜的热注册资格，把未列入预设目录的商品加入本柜草稿。
        private void OpenRegistration()
        {
            var candidates = DefDatabase<ThingDef>.AllDefsListForReading.Where(t =>
                CustomGoodsDatabase.IsValidCandidateThing(t) && t.EverHaulable
                && cabinet.Goods.AllowsThingDef(t) && !items.Contains(t));
            Find.WindowStack.Add(new Dialog_SelectRestaurantFood(item =>
            {
                registeredProducts.Add(item);
                items.Add(item);
                items.Sort((a, b) => string.Compare(a.label, b.label, System.StringComparison.CurrentCulture));
                draft[item.defName] = new GoodsItemData { enabled = true, count = 1,
                    price = Mathf.Max(1f, item.BaseMarketValue * 1.5f) };
                rules[item] = new RestaurantStockRule { item = item,
                    mode = item.ingestible != null ? RestaurantDeliveryMode.Consume : RestaurantDeliveryMode.TakeAway, portions = 1 };
                search = item.label;
                scroll = Vector2.zero;
            }, candidates, registeringProduct: true));
        }

        //绘制物品与库存列，职责是按实际字体高度布局数量和销售控件。
        private void DrawRow(Rect rect, ThingDef item, bool header)
        {
            float extra = cabinet.IsRefrigerator ? 0f : 231f;
            float[] widths = { rect.width - 304f - extra, 44f, 48f, 48f, 48f, 58f, 58f, 62f, 42f, 85f, 42f };
            string[] labels = { SimTranslation.T("RSR.UI.Item"), SimTranslation.T("RSR.UI.Allowed"), SimTranslation.T("RSR.UI.Stored"), SimTranslation.T("RSR.UI.Reserved"), SimTranslation.T("RSR.UI.InTransit"), SimTranslation.T("RSR.UI.Target"), SimTranslation.T("RSR.UI.Threshold"), SimTranslation.T("RSR.UI.UnitPrice"), SimTranslation.T("RSR.UI.OnSale"), SimTranslation.T("RSR.UI.Delivery"), SimTranslation.T("RSR.UI.Portions") };
            if (header) ShopUiVisualUtility.DrawTableHeaderBackground(rect);
            GoodsItemData data = item == null ? null : draft[item.defName];
            RestaurantStockRule rule = item == null ? null : rules[item];
            float x = rect.x;
            for (int i = 0; i < (cabinet.IsRefrigerator ? 7 : 11); i++)
            {
                float control = RestaurantUiStyle.ControlHeight();
                Rect cell = new Rect(x + 3f, rect.center.y - control / 2f, widths[i] - 6f, control);
                x += widths[i];
                if (header) { ShopUiVisualUtility.DrawCellLabel(new Rect(cell.x, rect.y, cell.width, rect.height), labels[i], RestaurantUiStyle.MutedText); continue; }
                if (i == 0)
                {
                    RestaurantUiStyle.DrawThingIconOrMissing(new Rect(cell.x, cell.center.y - 16f, 32f, 32f), item);
                    ShopUiVisualUtility.DrawCellLabel(new Rect(cell.x + 38f, cell.y, cell.width - 38f, cell.height), item.LabelCap);
                }
                else if (i == 1) Widgets.CheckboxLabeled(cell, "", ref data.enabled);
                else if (i == 2) ShopUiVisualUtility.DrawCellLabel(cell, cabinet.CountStored(item).ToString());
                else if (i == 3) ShopUiVisualUtility.DrawCellLabel(cell, cabinet.CountReserved(item).ToString());
                else if (i == 4) ShopUiVisualUtility.DrawCellLabel(cell, cabinet.CountPending(item).ToString());
                else if (i == 5) Widgets.TextFieldNumeric(cell, ref data.count, ref data.countBuffer, 0, cabinet.MaxTotalCapacity);
                else if (i == 6) Widgets.TextFieldNumeric(cell, ref data.restockThreshold, ref data.restockThresholdBuffer, -1, data.count);
                else if (i == 7) Widgets.TextFieldNumeric(cell, ref data.price, ref data.priceBuffer, 1f, 100000f);
                else if (i == 8) Widgets.CheckboxLabeled(cell, "", ref rule.onSale);
                else if (i == 9 && RestaurantUiStyle.DrawSecondaryButton(cell, rule.mode == RestaurantDeliveryMode.Consume ? SimTranslation.T("RSR.UI.Consume") : SimTranslation.T("RSR.UI.TakeAway")))
                    rule.mode = rule.mode == RestaurantDeliveryMode.Consume ? RestaurantDeliveryMode.TakeAway : RestaurantDeliveryMode.Consume;
                else if (i == 10 && RestaurantUiStyle.DrawSecondaryButton(cell, rule.portions.ToString()))
                    Find.WindowStack.Add(new FloatMenu(Enumerable.Range(1, Mathf.Min(10, item.stackLimit))
                        .Select(n => new FloatMenuOption(n.ToString(), () => rule.portions = n)).ToList()));
            }
        }

        //验证并提交库存草稿，职责是清理配置失效的预留并通知补货和菜单快照。
        private void Save()
        {
            if (!cabinet.Spawned) { Close(); return; }
            if (draft.Values.Where(d => d.enabled).Sum(d => d.count) > cabinet.MaxTotalCapacity)
            { Messages.Message(SimTranslation.T("RSR.UI.TotalStockOverCapacity"), MessageTypeDefOf.RejectInput, false); return; }
            var invalid = rules.Values.FirstOrDefault(r => r.onSale && r.mode == RestaurantDeliveryMode.Consume && r.item.ingestible == null);
            if (invalid != null) { Messages.Message(SimTranslation.T("RSR.UI.CannotConsume", (invalid.item.LabelCap.ToString()).Named("item")), MessageTypeDefOf.RejectInput, false); return; }
            cabinet.registeredProducts = registeredProducts.ToList();
            cabinet.RegisterCatalog();
            cabinet.Goods.ApplySettings(cabinet.CatalogId, draft);
            cabinet.saleRules = rules.Values.Select(r => r.Clone()).ToList();
            RestaurantStorageConfiguration.Apply(cabinet);
            Close();
        }
    }
}
