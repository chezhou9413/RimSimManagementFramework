using RimWorld;
using SimManagementLib.Pojo;
using SimManagementLib.SimDef;
using System;
using System.Collections.Generic;
using Verse;

namespace SimManagementLib.Tool
{
    //批量补录未配置的商品，并为首次上架计算建议值。
    internal static class AdaptiveGoodsUtility
    {
        private const string OtherCategory = "RSMF_AdaptiveOther";

        //扫描所有模组最终生效的商品定义，包含由 XML 补丁追加的条目。
        internal static HashSet<string> XmlItemNames()
        {
            HashSet<string> names = new();
            foreach (GoodsDef category in DefDatabase<GoodsDef>.AllDefsListForReading)
            {
                if (category.GoodsList == null) continue;
                foreach (ThingDef def in category.GoodsList)
                    if (def != null) names.Add(def.defName);
            }
            return names;
        }

        //每种商品只补录一次，整个批次只写入一次注册表并通知一次地图。
        internal static int Register(CustomGoodsDatabaseData data, IEnumerable<ThingDef> candidates, bool save)
        {
            HashSet<string> registered = XmlItemNames();
            Dictionary<string, CustomGoodsCategoryRecord> records = new(StringComparer.OrdinalIgnoreCase);
            foreach (CustomGoodsCategoryRecord record in data.categories)
            {
                records[record.categoryId] = record;
                registered.UnionWith(record.itemDefNames);
            }

            int added = 0;
            int skipped = 0;
            HashSet<string> changed = new();
            foreach (ThingDef def in candidates)
            {
                if (!registered.Add(def.defName))
                {
                    skipped++;
                    continue;
                }

                string id = Classify(def);
                if (DefDatabase<GoodsDef>.GetNamedSilentFail(id) == null) id = OtherCategory;
                if (!records.TryGetValue(id, out CustomGoodsCategoryRecord record))
                {
                    record = new CustomGoodsCategoryRecord
                    {
                        categoryId = id,
                        builtInCategory = id != OtherCategory,
                        label = id == OtherCategory ? SimTranslation.T("RSMF.Adaptive.Other") : ""
                    };
                    records.Add(id, record);
                    data.categories.Add(record);
                }
                record.itemDefNames.Add(def.defName);
                record.adaptiveItemDefNames.Add(def.defName);
                changed.Add(id);
                added++;
            }

            if (added > 0 && save)
            {
                CustomGoodsDatabase.Save(data);
                CustomGoodsDatabase.NotifyRuntimeChanged();
            }
            string key = added == 0 ? "RSMF.Adaptive.NoChange" : save ? "RSMF.Adaptive.Saved" : "RSMF.Adaptive.Draft";
            Messages.Message(SimTranslation.T(key, added.Named("added"), skipped.Named("skipped"), changed.Count.Named("categories")),
                added == 0 ? MessageTypeDefOf.NeutralEvent : MessageTypeDefOf.PositiveEvent, false);
            return added;
        }

        //先识别具体用途，再沿模组物品分类的父级识别原版大类，避免依赖本地化名称。
        private static string Classify(ThingDef def)
        {
            if (def.IsMedicine) return "Goods_Medicine";
            if (def.IsDrug) return def.ingestible.drugCategory == DrugCategory.Hard ? "Goods_AddictiveDrugs" : "Goods_Drugs";
            if (def.IsShell) return "Goods_Ammo";
            if (def.isTechHediff) return "Goods_BodyParts";
            if (def.IsApparel) return "Goods_ApparelBasic";
            if (def.ingestible?.IsMeal == true) return "Goods_Meals";

            if (def.thingCategories != null)
            {
                foreach (ThingCategoryDef category in def.thingCategories)
                {
                    for (ThingCategoryDef child = category; child != null; child = child.parent)
                    {
                        switch (child.defName)
                        {
                            case "MortarShells":
                            case "Grenades":
                            case "Ammo": return "Goods_Ammo";
                            case "Books": return "Goods_Books";
                            case "BodyParts": return "Goods_BodyParts";
                            case "Medicine": return "Goods_Medicine";
                            case "Drugs": return "Goods_Drugs";
                            case "FoodMeals": return "Goods_Meals";
                            case "Foods": return "Goods_Foods";
                            case "Apparel": return "Goods_ApparelBasic";
                            case "WeaponsMelee": return "Goods_MeleeWeapons";
                            case "WeaponsRanged": return "Goods_Weapons";
                            case "ResourcesRaw":
                            case "Manufactured":
                            case "Chunks": return "Goods_ResourcesBasic";
                        }
                    }
                }
            }
            if (def.IsRangedWeapon) return "Goods_Weapons";
            if (def.IsMeleeWeapon) return "Goods_MeleeWeapons";
            if (def.IsIngestible) return "Goods_Foods";
            return def.IsStuff ? "Goods_ResourcesBasic" : OtherCategory;
        }

        //按当前参考市价递减加价，消耗品预留更多货值，目标量不超过一叠和货柜可用容量。
        internal static (float price, int count, int restockThreshold) Suggest(ThingDef def, int capacity)
        {
            float value = CustomerPriceUtility.GetReferenceMarketValue(def);
            bool consumable = def.IsIngestible || def.IsMedicine || def.IsShell;
            double markup = 0.2 / (1.0 + value / 80.0);
            int limit = Math.Max(1, Math.Min(capacity, def.stackLimit));
            int count = Math.Clamp((int)Math.Round((consumable ? 120f : 80f) / value), 1, limit);
            float price = (float)Math.Clamp(Math.Round(value * (1.0 + markup)), 1.0, 99999.0);
            return (price, count, count / (consumable ? 2 : 4));
        }
    }
}
