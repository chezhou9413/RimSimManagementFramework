using System;
using System.Collections.Generic;
using RimWorld;
using SimManagementLib.Api;
using SimManagementLib.SimThingClass;
using SimManagementLib.Tool;
using UnityEngine;
using Verse;

namespace SimManagementLib.SimDialog
{
    //编辑单柜自动上架条件，确认后才影响店员的搬运队列。
    internal sealed class Dialog_UniqueStockFilter : Window
    {
        private static readonly string[] DisallowedSpecialFilterNames =
        {
            "AllowDeadmansApparel",
            "AllowBiocodedWeapons",
            "AllowBiocodedApparel"
        };

        private static readonly string[] ForcedAllowedSpecialFilterNames =
        {
            "AllowNonDeadmansApparel",
            "AllowNonBiocodedWeapons",
            "AllowNonBiocodedApparel"
        };

        private readonly Building_UniqueGoodsContainer shelf;
        private readonly Action onSaved;
        private readonly ThingFilter eligible = new();
        private readonly ThingFilter draft = new();
        private readonly List<SpecialThingFilterDef> hiddenSpecialFilters = new();
        private readonly ThingFilterUI.UIState filterState = new();
        private readonly bool wasEnabled;
        private bool enabled;
        private string multiplierText;

        public override Vector2 InitialSize => new(520f, 680f);

        //以货柜的硬限制约束原版筛选器，载入已有设置用于编辑。
        internal Dialog_UniqueStockFilter(Building_UniqueGoodsContainer shelf, Action onSaved = null)
        {
            this.shelf = shelf;
            this.onSaved = onSaved;
            wasEnabled = shelf.AutomaticStockEnabled;
            enabled = wasEnabled;
            multiplierText = shelf.NewGoodsMultiplier.ToString("G");
            if (shelf.AutomaticFilter != null) draft.CopyAllowancesFrom(shelf.AutomaticFilter);
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.category == ThingCategory.Item && def.EverStorable(false) && shelf.AllowsInventoryItem(def))
                    eligible.SetAllow(def, true);
            }
            ConfigureSpecialFilters();
            doCloseX = true;
            draggable = true;
            resizeable = true;
            absorbInputAroundWindow = true;
        }

        //隐藏底层硬规则必然拒绝或强制保留的特殊筛选，避免误导玩家勾选无效条件。
        private void ConfigureSpecialFilters()
        {
            foreach (string defName in DisallowedSpecialFilterNames)
            {
                SpecialThingFilterDef sf = DefDatabase<SpecialThingFilterDef>.GetNamedSilentFail(defName);
                if (sf == null) continue;
                eligible.SetAllow(sf, false);
                draft.SetAllow(sf, false);
                hiddenSpecialFilters.Add(sf);
            }
            foreach (string defName in ForcedAllowedSpecialFilterNames)
            {
                SpecialThingFilterDef sf = DefDatabase<SpecialThingFilterDef>.GetNamedSilentFail(defName);
                if (sf == null) continue;
                draft.SetAllow(sf, true);
                hiddenSpecialFilters.Add(sf);
            }
        }

        //展示物品、品质与耐久范围，并把新货倍率与筛选条件一起提交。
        public override void DoWindowContents(Rect rect)
        {
            if (shelf == null || !shelf.Spawned) { Close(); return; }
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

                float y = rect.y + ShopUiVisualUtility.DrawPageHeading(rect, SimTranslation.T("RSMF.Shelves.AutoRules"),
                    shelf.StorageDisplayLabel, true);
                float height = ShopUiVisualUtility.ControlHeight();
                Rect enableRect = new Rect(rect.x, y, rect.width, height);
                Widgets.CheckboxLabeled(enableRect, SimTranslation.T("RSMF.Shelves.AutoEnable"), ref enabled);
                y += height + 4f;

                if (wasEnabled && !enabled)
                {
                    string disableNotice = SimTranslation.T("RSMF.Shelves.AutoDisableNotice");
                    float noticeH = ShopUiVisualUtility.NoticeHeight(disableNotice, rect.width);
                    ShopUiVisualUtility.DrawNotice(new Rect(rect.x, y, rect.width, noticeH), disableNotice, warning: true);
                    y += noticeH + 6f;
                }

                Rect multiplierRow = new Rect(rect.x, y, rect.width, height);
                ShopUiVisualUtility.DrawCellLabel(new Rect(rect.x, y, rect.width * 0.65f, height),
                    SimTranslation.T("RSMF.Shelves.FutureMultiplier"));
                multiplierText = Widgets.TextField(new Rect(rect.x + rect.width * 0.67f, y, rect.width * 0.33f, height), multiplierText);
                TooltipHandler.TipRegion(multiplierRow, SimTranslation.T("RSMF.Shelves.FutureMultiplierTip"));
                y += height + 6f;

                float cancelW = Mathf.Clamp(Text.CalcSize(SimTranslation.T("RSMF.Common.Cancel")).x + 28f, 88f, rect.width * 0.32f);
                Rect cancelRect = new Rect(rect.x, rect.yMax - height, cancelW, height);
                Rect saveRect = new Rect(cancelRect.xMax + 8f, rect.yMax - height, rect.width - cancelW - 8f, height);

                DrawFilter(new Rect(rect.x, y, rect.width, Mathf.Max(80f, saveRect.y - y - 8f)));

                if (ShopUiVisualUtility.DrawSecondaryButton(cancelRect, SimTranslation.T("RSMF.Common.Cancel")))
                {
                    Close();
                    return;
                }

                bool valid = float.TryParse(multiplierText, out float multiplier)
                    && Building_UniqueGoodsContainer.IsValidMultiplier(multiplier);
                bool itemsSelected = !enabled || draft.AllowedDefCount > 0;
                string label = !itemsSelected ? "RSMF.Shelves.ChooseItems"
                    : !valid ? "RSMF.Shelves.EnterMultiplier" : "RSMF.GoodsManager.Save";
                if (ShopUiVisualUtility.DrawPrimaryButton(saveRect, SimTranslation.T(label), valid && itemsSelected))
                {
                    NormalizeHiddenSpecialFilters();
                    shelf.SetNewGoodsMultiplier(multiplier);
                    shelf.SetAutomaticStock(draft, enabled);
                    onSaved?.Invoke();
                    Close();
                }
            }
            finally
            {
                Text.Font = oldFont;
                Text.Anchor = oldAnchor;
                Text.WordWrap = oldWrap;
                GUI.color = oldColor;
            }
        }

        //提交前确保隐藏的特殊筛选维持与货柜硬限制一致。
        private void NormalizeHiddenSpecialFilters()
        {
            foreach (string defName in DisallowedSpecialFilterNames)
            {
                SpecialThingFilterDef sf = DefDatabase<SpecialThingFilterDef>.GetNamedSilentFail(defName);
                if (sf != null) draft.SetAllow(sf, false);
            }
            foreach (string defName in ForcedAllowedSpecialFilterNames)
            {
                SpecialThingFilterDef sf = DefDatabase<SpecialThingFilterDef>.GetNamedSilentFail(defName);
                if (sf != null) draft.SetAllow(sf, true);
            }
        }

        //原版筛选树会调整字体与对齐方式，离开时还原窗口的绘制状态。
        private void DrawFilter(Rect rect)
        {
            var font = Text.Font;
            var anchor = Text.Anchor;
            bool wrap = Text.WordWrap;
            var color = GUI.color;
            try
            {
                ThingFilterUI.DoThingFilterConfigWindow(rect, filterState, draft, eligible,
                    forceHiddenFilters: hiddenSpecialFilters, map: shelf.Map);
            }
            finally
            {
                Text.Font = font;
                Text.Anchor = anchor;
                Text.WordWrap = wrap;
                GUI.color = color;
            }
        }
    }
}
