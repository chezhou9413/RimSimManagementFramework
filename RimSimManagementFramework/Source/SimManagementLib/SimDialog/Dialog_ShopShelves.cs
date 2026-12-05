using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using SimManagementLib.Api;
using SimManagementLib.SimThingClass;
using SimManagementLib.SimThingComp;
using SimManagementLib.SimZone;
using SimManagementLib.Tool;
using UnityEngine;
using Verse;

namespace SimManagementLib.SimDialog
{
    //汇总一家店的所有货架，支持跨柜改价、按柜筛选和打开原有的单柜管理窗口。
    internal sealed class Dialog_ShopShelves : Window
    {
        private readonly Zone_Shop shop;
        private readonly List<(IShopStorage shelf, ShopShelfPriceRow row, string hint)> lines = new();
        private readonly HashSet<(IShopStorage, ThingDef, int, int)> selectable = new();
        private readonly HashSet<(IShopStorage, ThingDef, int, int)> selected = new();
        private readonly Dictionary<IShopStorage, List<(IShopStorage, ThingDef, int, int)>> shelfSelectable = new();
        private ShelfPriceMode mode;
        private string search = "";
        private string valueText = "";
        private Vector2 scroll;
        private long nextRefresh;

        public override Vector2 InitialSize => new(940f, 660f);

        //绑定店铺区域，打开、筛选和提交时都使用该店当前的设施。
        internal Dialog_ShopShelves(Zone_Shop shop)
        {
            this.shop = shop;
            doCloseX = true;
            draggable = true;
            resizeable = true;
            absorbInputAroundWindow = true;
        }

        //在固定工具栏下方绘制可滚动的货架和商品列表。
        public override void DoWindowContents(Rect rect)
        {
            if (shop?.Map == null || !shop.Map.zoneManager.AllZones.Contains(shop)) { Close(); return; }
            if (Environment.TickCount64 >= nextRefresh) RefreshRows();
            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            bool oldWrap = Text.WordWrap;
            Color oldColor = GUI.color;
            try
            {
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.MiddleLeft;
                Text.WordWrap = false;
                GUI.color = Color.white;

                float h = ShopUiVisualUtility.ControlHeight();
                float y = rect.y + ShopUiVisualUtility.DrawPageHeading(rect,
                    SimTranslation.T("RSMF.Shelves.Title", shop.label.Named("shop")), SimTranslation.T(HelpKey(mode)), true);
                string next = ShopUiVisualUtility.DrawSearchField(new Rect(rect.x, y, rect.width, h), search);
                if (next != search)
                {
                    search = next;
                    scroll = Vector2.zero;
                    RefreshRows();
                }
                y += h + 6f;
                DrawPricingBar(new Rect(rect.x, y, rect.width, h));
                y += h + 8f;
                DrawHeader(new Rect(rect.x, y, rect.width - 18f, h));
                y += h + 3f;
                DrawList(new Rect(rect.x, y, rect.width, Mathf.Max(0f, rect.yMax - y)), h + 6f);
            }
            finally
            {
                Text.Font = oldFont;
                Text.Anchor = oldAnchor;
                Text.WordWrap = oldWrap;
                GUI.color = oldColor;
            }
        }

        //列出所有匹配货架和品种，按稳定的货架与实物身份保留选择。
        private void RefreshRows()
        {
            lines.Clear();
            selectable.Clear();
            shelfSelectable.Clear();
            foreach (var shelf in ShopDataUtility.GetRetailStorages(shop, includeDisabled: true)
                .OrderBy(s => s.Host.LabelNoCount).ThenBy(s => s.Host.thingIDNumber))
            {
                int headerIndex = lines.Count;
                bool matchesShelf = Matches(ShelfLabel(shelf));
                var shelfKeys = new List<(IShopStorage, ThingDef, int, int)>();
                lines.Add((shelf, null, null));
                bool anyRow = false;
                foreach (ShopShelfPriceRow row in ShopShelfPriceRow.ForShelf(shelf))
                {
                    anyRow = true;
                    if (!matchesShelf && !Matches(row.Name) && !Matches(row.Def?.defName)) continue;
                    lines.Add((shelf, row, null));
                    if (row.Allows(mode))
                    {
                        selectable.Add(row.Key);
                        shelfKeys.Add(row.Key);
                    }
                }
                if (!anyRow && matchesShelf)
                {
                    string hintKey = !shelf.AllowsCustomerSelfPurchase && shelf is not ThingComp_StorageSales
                        ? "RSMF.Shelves.Hint.NotSelfService" : "RSMF.Shelves.Hint.EmptyShelf";
                    lines.Add((shelf, null, SimTranslation.T(hintKey)));
                }
                if (!matchesShelf && lines.Count == headerIndex + 1) lines.RemoveAt(headerIndex);
                else shelfSelectable[shelf] = shelfKeys;
            }
            selected.IntersectWith(selectable);
            nextRefresh = Environment.TickCount64 + 1000;
        }

        //同时支持搜索货架名、编号、商品名和商品定义名。
        private bool Matches(string value) => search.Length == 0 || value?.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;

        //显示自定义柜名和建筑编号，便于区分同名货架。
        private static string ShelfLabel(IShopStorage shelf) => shelf.Host.LabelCap + " #" + shelf.Host.thingIDNumber;

        //选择批量操作方式并编辑此次填写的价格或倍率。
        private void DrawPricingBar(Rect rect)
        {
            float modeW = Mathf.Clamp(rect.width * 0.36f, 210f, 340f);
            float applyW = Mathf.Clamp(rect.width * 0.28f, 180f, 270f);
            Rect modeRect = new Rect(rect.x, rect.y, modeW, rect.height);
            string modeLabel = SimTranslation.T("RSMF.Shelves.ModeButton", SimTranslation.T(ModeKey(mode)).Named("mode"));
            if (ShopUiVisualUtility.DrawSecondaryButton(modeRect, modeLabel))
            {
                var options = new List<FloatMenuOption>();
                foreach (ShelfPriceMode choice in Enum.GetValues<ShelfPriceMode>())
                    options.Add(new FloatMenuOption(SimTranslation.T(ModeKey(choice)), () => SelectMode(choice)));
                Find.WindowStack.Add(new FloatMenu(options));
            }
            Rect apply = new Rect(rect.xMax - applyW, rect.y, applyW, rect.height);
            if (mode != ShelfPriceMode.Market)
                DrawValueInput(new Rect(modeRect.xMax + 8f, rect.y, apply.x - modeRect.xMax - 16f, rect.height));
            bool valid = TryParseInput(out float amount);
            bool canApply = selected.Count > 0 && (mode == ShelfPriceMode.Market || valid);
            if (ShopUiVisualUtility.DrawPrimaryButton(apply, SimTranslation.T("RSMF.Shelves.Apply", selected.Count.Named("count")), canApply))
                ApplySelection(amount);
            if (!canApply)
                TooltipHandler.TipRegion(apply, SimTranslation.T(ApplyDisabledKey(valid)));
        }

        //在输入栏前标明银币或倍率含义，空值时显示淡色填写示例。
        private void DrawValueInput(Rect rect)
        {
            string label = SimTranslation.T(mode == ShelfPriceMode.Fixed ? "RSMF.Shelves.Input.Silver" : "RSMF.Shelves.Input.Multiplier");
            string placeholder = SimTranslation.T(mode == ShelfPriceMode.Fixed ? "RSMF.Shelves.Placeholder.Silver" : "RSMF.Shelves.Placeholder.Multiplier");
            float labelW = Mathf.Min(rect.width * 0.42f, Text.CalcSize(label).x + 10f);
            ShopUiVisualUtility.DrawCellLabel(new Rect(rect.x, rect.y, labelW, rect.height), label, ShopUiVisualUtility.MutedText);
            Rect field = new Rect(rect.x + labelW + 4f, rect.y, Mathf.Max(40f, rect.width - labelW - 4f), rect.height);
            valueText = Widgets.TextField(field, valueText);
            if (string.IsNullOrEmpty(valueText))
                ShopUiVisualUtility.DrawCellLabel(new Rect(field.x + 6f, field.y, field.width - 10f, field.height),
                    placeholder, new Color(0.55f, 0.55f, 0.55f, 0.85f));
        }

        //校验当前方式下填写的固定单价或市价倍率。
        private bool TryParseInput(out float amount)
        {
            if (mode == ShelfPriceMode.Market) { amount = 0f; return true; }
            if (!float.TryParse(valueText, out amount)) return false;
            return mode == ShelfPriceMode.Fixed
                ? float.IsFinite(amount) && amount >= 1f
                : Building_UniqueGoodsContainer.IsValidMultiplier(amount);
        }

        //为禁用的应用按钮提供具体引导。
        private string ApplyDisabledKey(bool valid)
        {
            if (selected.Count == 0) return "RSMF.Shelves.ApplyTip.SelectItems";
            return mode == ShelfPriceMode.Fixed ? "RSMF.Shelves.ApplyTip.EnterPrice" : "RSMF.Shelves.EnterMultiplier";
        }

        //切换操作时重算可编辑行，倍率输入从一倍开始。
        private void SelectMode(ShelfPriceMode choice)
        {
            if (mode == choice) return;
            mode = choice;
            valueText = choice == ShelfPriceMode.Multiplier ? "1" : "";
            RefreshRows();
        }

        //取得定价操作的显示名称。
        private static string ModeKey(ShelfPriceMode choice) => choice switch
        {
            ShelfPriceMode.Fixed => "RSMF.Shelves.Fixed",
            ShelfPriceMode.Multiplier => "RSMF.Shelves.Multiplier",
            _ => "RSMF.Shelves.Market"
        };

        //说明当前方式的适用对象和市价基准。
        private static string HelpKey(ShelfPriceMode choice) => choice switch
        {
            ShelfPriceMode.Fixed => "RSMF.Shelves.FixedHelp",
            ShelfPriceMode.Multiplier => "RSMF.Shelves.MultiplierHelp",
            _ => "RSMF.Shelves.MarketHelp"
        };

        //提交前重新读取货架和商品，保证顾客已取走或已经换货的槽位不会被改价。
        private void ApplySelection(float amount)
        {
            int requested = selected.Count;
            RefreshRows();
            var changes = new List<(ShopShelfPriceRow row, float price)>();
            foreach (var (_, row, _) in lines)
            {
                if (row == null || !selected.Contains(row.Key)) continue;
                float price = row.CalculatePrice(mode, amount);
                if (!float.IsFinite(price))
                {
                    Messages.Message(SimTranslation.T("RSMF.UniqueGoods.Pricing.Invalid"), MessageTypeDefOf.RejectInput, false);
                    return;
                }
                changes.Add((row, price));
            }
            foreach (var group in changes.GroupBy(change => change.row.Shelf))
                ShopShelfPriceRow.Apply(group.Key, group);
            int skipped = requested - changes.Count;
            string message = skipped > 0
                ? SimTranslation.T("RSMF.Shelves.Applied", changes.Count.Named("count"), skipped.Named("skipped"))
                : SimTranslation.T("RSMF.Shelves.AppliedAll", changes.Count.Named("count"));
            Messages.Message(message, MessageTypeDefOf.TaskCompletion, false);
            RefreshRows();
        }

        //表头复选框选中或清除所有搜索匹配且可使用当前定价方式的条目。
        private void DrawHeader(Rect rect)
        {
            ShopUiVisualUtility.DrawTableHeaderBackground(rect);
            bool all = selectable.Count > 0 && selected.Count == selectable.Count;
            bool toggle = all;
            Widgets.Checkbox(rect.x + 4f, rect.center.y - 12f, ref toggle, disabled: selectable.Count == 0);
            TooltipHandler.TipRegion(new Rect(rect.x, rect.y, 32f, rect.height), SimTranslation.T("RSMF.Shelves.SelectAll"));
            if (toggle != all)
            {
                if (toggle) selected.UnionWith(selectable);
                else selected.Clear();
            }
            DrawColumns(rect, SimTranslation.T("RSMF.ShopManager.Header.Name"), SimTranslation.T("RSMF.Shelves.Stock"),
                SimTranslation.T("RSMF.ShopManager.Header.Price"));
        }

        //只绘制视口内的货架标题、说明和商品，维持大店铺滚动时的开销。
        private void DrawList(Rect rect, float rowHeight)
        {
            if (lines.Count == 0)
            {
                string message = SimTranslation.T(search.Length == 0 ? "RSMF.Business.Storage.NotFoundMessage" : "RSMF.Business.Operations.NoMatches");
                ShopUiVisualUtility.DrawNotice(new Rect(rect.x, rect.y, rect.width, ShopUiVisualUtility.NoticeHeight(message, rect.width)), message);
                return;
            }
            Rect view = new Rect(0f, 0f, rect.width - 18f, Mathf.Max(rect.height, lines.Count * rowHeight));
            scroll.y = Mathf.Clamp(scroll.y, 0f, view.height - rect.height);
            Widgets.BeginScrollView(rect, ref scroll, view);
            try
            {
                int start = Mathf.Max(0, Mathf.FloorToInt(scroll.y / rowHeight));
                int end = Mathf.Min(lines.Count, Mathf.CeilToInt((scroll.y + rect.height) / rowHeight) + 1);
                for (int i = start; i < end; i++)
                {
                    var (shelf, row, hint) = lines[i];
                    Rect line = new Rect(0f, i * rowHeight, view.width, rowHeight - 2f);
                    if (row != null) DrawItem(line, row, i);
                    else if (hint != null) ShopUiVisualUtility.DrawCellLabel(new Rect(line.x + 36f, line.y, line.width - 42f, line.height), hint, ShopUiVisualUtility.MutedText);
                    else DrawShelf(line, shelf);
                }
            }
            finally { Widgets.EndScrollView(); }
        }

        //货架标题提供本柜全选、地图定位和单柜管理入口。
        private void DrawShelf(Rect rect, IShopStorage shelf)
        {
            ShopUiVisualUtility.DrawTableHeaderBackground(rect);
            shelfSelectable.TryGetValue(shelf, out var keys);
            bool hasKeys = keys != null && keys.Count > 0;
            bool allInShelf = hasKeys && keys.All(selected.Contains);
            bool toggle = allInShelf;
            Widgets.Checkbox(rect.x + 4f, rect.center.y - 12f, ref toggle, disabled: !hasKeys);
            TooltipHandler.TipRegion(new Rect(rect.x, rect.y, 32f, rect.height), SimTranslation.T("RSMF.Shelves.SelectShelf"));
            if (toggle != allInShelf && hasKeys)
            {
                if (toggle) selected.UnionWith(keys);
                else selected.ExceptWith(keys);
            }
            string label = ShelfLabel(shelf);
            if (shelf is ThingComp_StorageSales sales && !sales.SalesEnabled)
                label += " · " + SimTranslation.T("RSMF.StorageSales.Filter.Paused");
            float detailsW = Mathf.Clamp(Text.CalcSize(SimTranslation.T("RSMF.Shelves.Details")).x + 24f, 96f, rect.width * 0.24f);
            float locateW = Mathf.Clamp(Text.CalcSize(SimTranslation.T("RSMF.Common.Locate")).x + 20f, 64f, rect.width * 0.16f);
            Rect detailsRect = new Rect(rect.xMax - detailsW, rect.y, detailsW, rect.height);
            Rect locateRect = new Rect(detailsRect.x - locateW - 6f, rect.y, locateW, rect.height);
            ShopUiVisualUtility.DrawCellLabel(new Rect(rect.x + 36f, rect.y, locateRect.x - rect.x - 44f, rect.height), label);
            if (ShopUiVisualUtility.DrawSecondaryButton(locateRect, SimTranslation.T("RSMF.Common.Locate"), shelf.Host.Spawned))
                CameraJumper.TryJump(shelf.Host);
            if (ShopUiVisualUtility.DrawSecondaryButton(detailsRect, SimTranslation.T("RSMF.Shelves.Details"), shelf.Host.Spawned))
            {
                shelf.OpenInventoryManagement();
                nextRefresh = 0;
            }
        }

        //可选商品展示所属柜的实际标价和数量，支持整行点击勾选，不可选行给出原因提示。
        private void DrawItem(Rect rect, ShopShelfPriceRow row, int index)
        {
            bool canSelect = selectable.Contains(row.Key);
            bool marked = selected.Contains(row.Key);
            ShopUiVisualUtility.DrawTableRowBackground(rect, index, marked);
            bool toggle = marked;
            Widgets.Checkbox(rect.x + 4f, rect.center.y - 12f, ref toggle, disabled: !canSelect);
            if (canSelect && Widgets.ButtonInvisible(new Rect(rect.x + 32f, rect.y, rect.width - 32f, rect.height), false))
                toggle = !marked;
            if (toggle != marked && canSelect)
            {
                if (toggle) selected.Add(row.Key);
                else selected.Remove(row.Key);
            }
            if (!canSelect)
            {
                string reason = row.DisabledReason(mode);
                if (!reason.NullOrEmpty()) TooltipHandler.TipRegion(new Rect(rect.x, rect.y, 32f, rect.height), reason);
            }
            DrawColumns(rect, row.Name, row.Stock, row.PriceLabel);
        }

        //表头与商品行共用列宽，长名称和价格会提供完整悬停提示。
        private static void DrawColumns(Rect rect, string name, string stock, string price)
        {
            float x = rect.x + 36f, width = rect.width - 42f;
            ShopUiVisualUtility.DrawCellLabel(new Rect(x, rect.y, width * 0.53f - 4f, rect.height), name);
            ShopUiVisualUtility.DrawCellLabel(new Rect(x + width * 0.53f, rect.y, width * 0.25f - 4f, rect.height), stock);
            ShopUiVisualUtility.DrawCellLabel(new Rect(x + width * 0.78f, rect.y, width * 0.22f, rect.height), price);
        }
    }
}
