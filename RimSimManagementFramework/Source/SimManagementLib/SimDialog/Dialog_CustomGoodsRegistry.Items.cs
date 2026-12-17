using SimManagementLib.Api;
using SimManagementLib.Pojo;
using SimManagementLib.Tool;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace SimManagementLib.SimDialog
{
    //浏览已注册商品，并在全目录中查找各商品所属分类。
    public partial class Dialog_CustomGoodsRegistry
    {
        private const float ItemCardMinWidth = 282f;
        private readonly List<(RuntimeGoodsCategory category, RuntimeGoodsItem item)> registryMatches = new();
        private string registrySearch = "";
        private bool registrySearchDirty;

        //未搜索时直接使用当前分类的有序列表，搜索结果仅随关键词和关联变化重建。
        private void RefreshRegistrySearch()
        {
            registrySearchDirty = false;
            registryMatches.Clear();
            string key = registrySearch.Trim();
            if (key.Length == 0) return;
            foreach (RuntimeGoodsCategory category in previewCategories)
            {
                foreach (RuntimeGoodsItem item in category.Items)
                    if (CustomGoodsDatabase.MatchesSearch(item.thingDef, key))
                        registryMatches.Add((category, item));
            }
        }

        //按实际字体高度计算卡片网格，只访问视口覆盖的行。
        private void DrawSelectedItems(Rect rect, RuntimeGoodsCategory category)
        {
            Widgets.DrawBoxSolid(rect, PanelBg);
            SimUiStyle.DrawBorder(rect, new Color(1f, 1f, 1f, 0.08f));
            float line = ShopUiVisualUtility.LineHeight(GameFont.Small);
            float tiny = ShopUiVisualUtility.LineHeight(GameFont.Tiny);
            float control = ShopUiVisualUtility.ControlHeight();
            float searchWidth = Mathf.Min(410f, rect.width * 0.56f);
            Rect searchRect = new Rect(rect.xMax - searchWidth - 12f, rect.y + 8f, searchWidth, control);
            string next = ShopUiVisualUtility.DrawSearchField(searchRect, registrySearch, SimTranslation.T("RSMF.Adaptive.Search"));
            if (next != registrySearch)
            {
                registrySearch = next;
                registrySearchDirty = true;
                currentItemsScroll = Vector2.zero;
            }
            if (registrySearchDirty) RefreshRegistrySearch();
            bool searching = !string.IsNullOrWhiteSpace(registrySearch);
            int count = searching ? registryMatches.Count : category.Items.Count;
            string title = searching ? SimTranslation.T("RSMF.Adaptive.Matches", count.Named("count"))
                : SimTranslation.T("RSMF.CustomGoods.CurrentItems");
            ShopUiVisualUtility.DrawCellLabel(new Rect(rect.x + 12f, searchRect.y, searchRect.x - rect.x - 20f, control), title);
            ShopUiVisualUtility.DrawCellLabel(new Rect(rect.x + 12f, searchRect.yMax + 2f, rect.width - 24f, tiny),
                SimTranslation.T("RSMF.CustomGoods.LockedTip"), MutedText, GameFont.Tiny);

            float top = searchRect.yMax + tiny + 8f;
            Rect list = new Rect(rect.x + 12f, top, rect.width - 24f, Mathf.Max(0f, rect.yMax - top - 8f));
            float width = list.width - ScrollbarWidth;
            int columns = Mathf.Max(1, Mathf.FloorToInt((width + 8f) / (ItemCardMinWidth + 8f)));
            float cardWidth = (width + 8f) / columns - 8f;
            float stride = line + tiny * 2f + 32f;
            int rows = (count + columns - 1) / columns;
            Rect view = new Rect(0f, 0f, width, Mathf.Max(list.height, rows * stride));
            currentItemsScroll.y = Mathf.Clamp(currentItemsScroll.y, 0f, view.height - list.height);
            Widgets.BeginScrollView(list, ref currentItemsScroll, view);
            int first = Mathf.Max(0, Mathf.FloorToInt(currentItemsScroll.y / stride)) * columns;
            int end = Mathf.Min(count, Mathf.CeilToInt((currentItemsScroll.y + list.height) / stride) * columns);
            for (int i = first; i < end; i++)
            {
                var (owner, item) = searching ? registryMatches[i] : (category, category.Items[i]);
                Rect card = new Rect((i % columns) * (cardWidth + 8f), (i / columns) * stride, cardWidth, stride - 8f);
                if (DrawSelectedItemCard(card, owner, item, searching, line, tiny))
                {
                    RemoveItemFromCategory(owner, item.thingDef);
                    break;
                }
            }
            Widgets.EndScrollView();
        }

        //商品卡显示来源或搜索命中的分类，自动商品展示首次上架建议。
        private static bool DrawSelectedItemCard(Rect rect, RuntimeGoodsCategory category, RuntimeGoodsItem item,
            bool searching, float line, float tiny)
        {
            ThingDef def = item.thingDef;
            bool adaptive = category.IsAdaptive(def);
            bool custom = category.IsPlayerDefinedItem(def);
            Widgets.DrawBoxSolid(rect, new Color(1f, 1f, 1f, 0.03f));
            SimUiStyle.DrawBorder(rect, new Color(1f, 1f, 1f, 0.05f));
            Rect icon = new Rect(rect.x + 8f, rect.y + 8f, 40f, 40f);
            Widgets.ThingIcon(icon, def);
            float x = icon.xMax + 6f;
            Rect badge = new Rect(rect.xMax - 86f, rect.y + 6f, 78f, tiny + 2f);
            string key = adaptive ? "RSMF.Adaptive.Badge" : custom ? "RSMF.Common.BadgeCustom" : "RSMF.Common.BadgeLocked";
            DrawBadge(badge, SimTranslation.T(key), adaptive ? BuiltInBadge : custom ? CustomBadge : LockedBadge);
            ShopUiVisualUtility.DrawCellLabel(new Rect(x, rect.y + 6f, badge.x - x - 4f, line), item.label);
            string source = def.modContentPack?.Name ?? def.defName;
            ShopUiVisualUtility.DrawCellLabel(new Rect(x, rect.y + 8f + line, rect.xMax - x - 8f, tiny),
                searching ? category.label : source, MutedText, GameFont.Tiny);
            string market = SimTranslation.T("RSMF.CustomGoods.MarketValue", item.baseMarketValue.ToString("F1").Named("value"));
            string values = market;
            if (adaptive)
            {
                var suggestion = AdaptiveGoodsUtility.Suggest(def, def.stackLimit);
                values = SimTranslation.T("RSMF.Adaptive.Values", suggestion.price.Named("price"),
                    suggestion.count.Named("stock"), suggestion.restockThreshold.Named("threshold"));
            }
            Rect bottom = new Rect(rect.x + 8f, rect.yMax - tiny - 10f, rect.width - (custom ? 100f : 16f), tiny);
            ShopUiVisualUtility.DrawCellLabel(bottom, values, adaptive ? ShopUiVisualUtility.PositiveText : MutedText, GameFont.Tiny);
            TooltipHandler.TipRegion(icon, item.label + " · " + def.defName + "\n" + category.label + " · " + source
                + "\n" + market + (adaptive ? "\n" + values : ""));
            return custom && SimUiStyle.DrawDangerButton(new Rect(badge.x, bottom.y - 4f, badge.width, tiny + 8f),
                SimTranslation.T("RSMF.CustomGoods.Remove"), true, GameFont.Tiny);
        }
    }
}
