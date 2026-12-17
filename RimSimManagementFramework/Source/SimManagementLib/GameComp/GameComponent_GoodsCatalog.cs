using SimManagementLib.Pojo;
using SimManagementLib.SimDef;
using SimManagementLib.Tool;
using System.Collections.Generic;
using Verse;

namespace SimManagementLib.GameComp
{
    //维护当前游戏的商品分类和商品索引。
    public class GameComponent_GoodsCatalog : GameComponent
    {
        private Dictionary<string, RuntimeGoodsCategory> categoriesById = new Dictionary<string, RuntimeGoodsCategory>();
        private Dictionary<string, RuntimeGoodsItem> itemsByDefName = new Dictionary<string, RuntimeGoodsItem>();
        private bool initialized;

        public GameComponent_GoodsCatalog(Game game)
        {
        }

        public IReadOnlyCollection<RuntimeGoodsCategory> Categories
        {
            get
            {
                EnsureInitialized();
                return categoriesById.Values;
            }
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            EnsureInitialized();
        }

        public void EnsureInitialized()
        {
            if (initialized) return;
            RebuildFromDefs();
        }

        //游戏和编辑器使用同一套 XML 优先规则重建商品索引。
        public void RebuildFromDefs()
        {
            categoriesById.Clear();
            itemsByDefName.Clear();
            GoodsCatalog.BuildCatalog(categoriesById, itemsByDefName, CustomGoodsDatabase.Load());
            initialized = true;
        }

        public RuntimeGoodsCategory GetCategory(string categoryId)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(categoryId)) return null;
            categoriesById.TryGetValue(categoryId, out RuntimeGoodsCategory category);
            return category;
        }

        public RuntimeGoodsItem GetItem(ThingDef thingDef)
        {
            EnsureInitialized();
            if (thingDef == null) return null;
            itemsByDefName.TryGetValue(thingDef.defName, out RuntimeGoodsItem item);
            return item;
        }

        public IReadOnlyList<RuntimeGoodsItem> GetItemsForCategory(string categoryId)
        {
            return GetCategory(categoryId)?.Items ?? EmptyItems;
        }

        public bool CategoryContains(string categoryId, ThingDef thingDef)
        {
            RuntimeGoodsCategory category = GetCategory(categoryId);
            return category != null && category.Contains(thingDef);
        }

        public RuntimeGoodsCategory RegisterCategory(string categoryId, string label, IEnumerable<ThingDef> goodsList, GoodsDef sourceDef = null, bool replace = false)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(categoryId)) return null;
            if (categoriesById.ContainsKey(categoryId) && !replace) return categoriesById[categoryId];

            RuntimeGoodsCategory category = GetOrCreateCategory(categoryId, label, sourceDef);
            category.label = string.IsNullOrEmpty(label) ? categoryId : label;
            category.sourceDef = sourceDef;
            category.Clear();

            if (goodsList != null)
            {
                foreach (ThingDef thingDef in goodsList)
                {
                    RegisterItemToCategory(categoryId, thingDef);
                }
            }

            return category;
        }

        public bool RegisterItemToCategory(string categoryId, ThingDef thingDef)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(categoryId) || thingDef == null) return false;

            RuntimeGoodsCategory category = GetOrCreateCategory(categoryId, categoryId, null);
            return category.TryAdd(GetOrCreateItem(thingDef), true);
        }

        //复用目录中的商品和分类对象。
        private RuntimeGoodsCategory GetOrCreateCategory(string categoryId, string label, GoodsDef sourceDef) =>
            GoodsCatalog.GetOrCreateCategory(categoriesById, categoryId, label, sourceDef);

        //按定义名复用商品。
        private RuntimeGoodsItem GetOrCreateItem(ThingDef thingDef) => GoodsCatalog.GetOrCreateItem(itemsByDefName, thingDef);

        private static IReadOnlyList<RuntimeGoodsItem> EmptyItems { get; } = new List<RuntimeGoodsItem>();
    }
}
