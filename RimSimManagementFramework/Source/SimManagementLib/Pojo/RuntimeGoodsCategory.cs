using SimManagementLib.SimDef;
using System.Collections.Generic;
using Verse;

namespace SimManagementLib.Pojo
{
    //保存分类内的显示顺序和按商品定义名查找的索引。
    public sealed class RuntimeGoodsCategory
    {
        public string categoryId;
        public string label;
        public GoodsDef sourceDef;
        public bool hasPlayerDefinedConfig;

        private readonly List<RuntimeGoodsItem> items = new List<RuntimeGoodsItem>();
        private readonly Dictionary<string, ThingDef> defsByName = new Dictionary<string, ThingDef>();
        private readonly HashSet<string> playerDefinedThingDefNames = new HashSet<string>();
        private readonly HashSet<string> adaptiveNames = new HashSet<string>();

        public IReadOnlyList<RuntimeGoodsItem> Items => items;
        public bool IsBuiltInCategory => sourceDef != null;
        public bool IsPlayerCategory => sourceDef == null && hasPlayerDefinedConfig;

        //判断分类中是否有该商品。
        public bool Contains(ThingDef thingDef)
        {
            return thingDef != null && defsByName.ContainsKey(thingDef.defName);
        }

        //按货柜保存的定义名匹配本分类商品。
        internal ThingDef FindDef(string name) => defsByName.GetValueOrDefault(name);

        //自动备货建议只对自动注册的关联生效。
        internal bool IsAdaptive(ThingDef def) => adaptiveNames.Contains(def.defName);

        //区分可移除的自定义关联和 XML 自带的商品。
        public bool IsPlayerDefinedItem(ThingDef thingDef)
        {
            return thingDef != null && playerDefinedThingDefNames.Contains(thingDef.defName);
        }

        //同一分类中保留首次注册的来源。
        internal bool TryAdd(RuntimeGoodsItem item, bool playerDefined, bool adaptive = false)
        {
            if (item?.thingDef == null) return false;
            if (!defsByName.TryAdd(item.thingDef.defName, item.thingDef)) return false;
            items.Add(item);
            if (playerDefined)
                playerDefinedThingDefNames.Add(item.thingDef.defName);
            if (adaptive)
                adaptiveNames.Add(item.thingDef.defName);
            return true;
        }

        //在编辑器中移除一项，保留其他分类及商品的顺序。
        internal void RemovePlayerItem(ThingDef def)
        {
            if (!playerDefinedThingDefNames.Remove(def.defName)) return;
            defsByName.Remove(def.defName);
            adaptiveNames.Remove(def.defName);
            items.RemoveAll(item => item.thingDef == def);
        }

        //重置内容与来源标记。
        internal void Clear()
        {
            items.Clear();
            defsByName.Clear();
            adaptiveNames.Clear();
            playerDefinedThingDefNames.Clear();
            hasPlayerDefinedConfig = false;
        }
    }
}
