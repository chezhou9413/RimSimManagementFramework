using SimManagementLib.Api;
using SimManagementLib.Tool;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace SimManagementLib.SimDialog
{
    //按名称和来源查找物品分类，长列表只绘制可见行。
    internal sealed class Dialog_GoodsThingCategoryFilter : Window
    {
        private readonly List<ThingCategoryDef> categories;
        private readonly ThingCategoryDef current;
        private readonly Action<ThingCategoryDef> select;
        private List<ThingCategoryDef> shown;
        private Vector2 scroll;
        private string search = "";

        //复用商品注册窗口已整理的候选分类。
        internal Dialog_GoodsThingCategoryFilter(List<ThingCategoryDef> categories, ThingCategoryDef current, Action<ThingCategoryDef> select)
        {
            this.categories = shown = categories;
            this.current = current;
            this.select = select;
            doCloseX = true;
            closeOnClickedOutside = true;
            closeOnAccept = false;
            absorbInputAroundWindow = true;
        }

        public override Vector2 InitialSize => new(Mathf.Min(530f, UI.screenWidth - 48f), Mathf.Min(590f, UI.screenHeight - 48f));

        //固定搜索和重置按钮，在滚动区按可见索引选择分类。
        public override void DoWindowContents(Rect rect)
        {
            float height = ShopUiVisualUtility.ControlHeight();
            string next = ShopUiVisualUtility.DrawSearchField(new Rect(rect.x, rect.y, rect.width - 38f, height), search,
                SimTranslation.T("RSMF.CustomGoods.SearchPlaceholder"));
            if (next != search)
            {
                search = next;
                string key = next.Trim();
                shown = key.Length == 0 ? categories : categories.Where(c => CustomGoodsDatabase.MatchesSearch(c, key)).ToList();
                scroll = Vector2.zero;
            }

            Rect all = new Rect(rect.x, rect.y + height + 8f, rect.width, height);
            if (SimUiStyle.DrawSecondaryButton(all, SimTranslation.T("RSMF.CustomGoods.AllThingCategories")))
            {
                select(null);
                Close();
                return;
            }
            Rect list = new Rect(rect.x, all.yMax + 8f, rect.width, rect.yMax - all.yMax - 8f);
            Rect view = new Rect(0f, 0f, list.width - 16f, Mathf.Max(list.height, shown.Count * height));
            Widgets.BeginScrollView(list, ref scroll, view);
            int first = Mathf.Max(0, Mathf.FloorToInt(scroll.y / height));
            int end = Mathf.Min(shown.Count, Mathf.CeilToInt((scroll.y + list.height) / height));
            for (int i = first; i < end; i++)
            {
                ThingCategoryDef category = shown[i];
                Rect row = new Rect(0f, i * height, view.width, height);
                ShopUiVisualUtility.DrawTableRowBackground(row, i, category == current);
                ShopUiVisualUtility.DrawCellLabel(row.ContractedBy(6f, 0f), category.LabelCap + " · " + category.defName);
                if (!Widgets.ButtonInvisible(row)) continue;
                select(category);
                Close();
                break;
            }
            Widgets.EndScrollView();
        }
    }
}
