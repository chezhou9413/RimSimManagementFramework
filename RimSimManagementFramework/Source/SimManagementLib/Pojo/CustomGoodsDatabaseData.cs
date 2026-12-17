using System.Collections.Generic;
using System.Runtime.Serialization;

namespace SimManagementLib.Pojo
{
    //保存玩家注册的商品及分类。
    [DataContract]
    public sealed class CustomGoodsDatabaseData
    {
        [DataMember]
        public int version = 1;

        [DataMember]
        public List<CustomGoodsCategoryRecord> categories = new List<CustomGoodsCategoryRecord>();
    }

    //记录一个分类的自定义关联和使用自动备货建议的商品。
    [DataContract]
    public sealed class CustomGoodsCategoryRecord
    {
        [DataMember]
        public string categoryId = "";

        [DataMember]
        public string label = "";

        [DataMember]
        public bool builtInCategory;

        [DataMember]
        public List<string> itemDefNames = new List<string>();

        [DataMember]
        public HashSet<string> adaptiveItemDefNames = new HashSet<string>();
    }
}
