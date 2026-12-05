using SimManagementLib.SimThingComp;
using System;
using SimManagementLib.Tool;
using Verse;

namespace SimManagementLib.Pojo
{
    //汇总店内同种商品的库存、参考配置及各柜标价。
    public class ShopItemStatus
    {
        public ThingDef Def;
        //保存销售配置的副本，供既有库存查询使用。
        public GoodsItemData Config;
        public int CurrentStock;
        private float lowestPrice = float.PositiveInfinity;
        private float highestPrice;
        private bool includesMarketPrice;

        //计入每个实际标价，单独保留按实物市价销售的货架。
        internal void IncludeListingPrice(float price)
        {
            if (price <= 0f) includesMarketPrice = true;
            else
            {
                lowestPrice = Math.Min(lowestPrice, price);
                highestPrice = Math.Max(highestPrice, price);
            }
        }

        //将固定价、价格区间与动态市价显示在同一单元格中。
        internal string ListingPriceLabel()
        {
            if (float.IsPositiveInfinity(lowestPrice)) return SimTranslation.T("RSMF.Shelves.Market");
            string range = lowestPrice == highestPrice ? $"¥{lowestPrice:0.##}" : $"¥{lowestPrice:0.##}–{highestPrice:0.##}";
            return includesMarketPrice ? range + " / " + SimTranslation.T("RSMF.Shelves.Market") : range;
        }
    }
}
