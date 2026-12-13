using System.Collections.Generic;
using System.Linq;
using RimWorld;
using SimManagementLib.SimZone;
using Verse;

namespace RimSimHotelExtension.Models
{
    //自动模式在有登记客床时仅接待本店住客，独立温泉继续对外开放。
    public enum SpaAccess { Automatic, GuestsOnly, Public }

    //保存单家旅馆的经营开关、作息、床位及成交前报价。
    public sealed class HotelShopSettings : IExposable
    {
        public int shopZoneId;
        public bool enabled = true;
        public List<Building_Bed> registeredBeds = new List<Building_Bed>();
        public int singlePrice = 55;
        public int doublePrice = 90;
        public int woodSpaPrice = 30;
        public int stoneSpaPrice = 45;
        public bool spaEnabled = true;
        public SpaAccess spaAccess;
        public int atmFee = 2;
        public int atmDailyLimit = 250;
        public bool acceptRenewals = true;
        public int sleepStartHour = 22;
        public int wakeHour = 7;
        public int metricsDay = -1;
        public int arrivalsToday;
        public int departuresToday;
        public int earnedRoomRevenueToday;

        //已拆除或移出店铺的床不参与旅馆判定。
        public bool HasGuestRooms(Zone_Shop shop)
            => registeredBeds.Any(b => b != null && b.Spawned && shop.ContainsCell(b.Position));

        //自动模式取决于登记床位，与当前空房数和前台班次无关。
        public bool SpaGuestsOnly(Zone_Shop shop)
            => spaAccess == SpaAccess.GuestsOnly || (spaAccess == SpaAccess.Automatic && HasGuestRooms(shop));

        //保存经营设置，床位仅保留原建筑引用。
        public void ExposeData()
        {
            Scribe_Values.Look(ref shopZoneId, "shopZoneId");
            Scribe_Values.Look(ref enabled, "enabled", true);
            Scribe_Collections.Look(ref registeredBeds, "registeredBeds", LookMode.Reference);
            Scribe_Values.Look(ref singlePrice, "singlePrice", 55);
            Scribe_Values.Look(ref doublePrice, "doublePrice", 90);
            Scribe_Values.Look(ref woodSpaPrice, "woodSpaPrice", 30);
            Scribe_Values.Look(ref stoneSpaPrice, "stoneSpaPrice", 45);
            Scribe_Values.Look(ref spaEnabled, "spaEnabled", true);
            Scribe_Values.Look(ref spaAccess, "spaAccess", SpaAccess.Automatic);
            Scribe_Values.Look(ref atmFee, "atmFee", 2);
            Scribe_Values.Look(ref atmDailyLimit, "atmDailyLimit", 250);
            Scribe_Values.Look(ref acceptRenewals, "acceptRenewals", true);
            Scribe_Values.Look(ref sleepStartHour, "sleepStartHour", 22);
            Scribe_Values.Look(ref wakeHour, "wakeHour", 7);
            Scribe_Values.Look(ref metricsDay, "metricsDay", -1);
            Scribe_Values.Look(ref arrivalsToday, "arrivalsToday");
            Scribe_Values.Look(ref departuresToday, "departuresToday");
            Scribe_Values.Look(ref earnedRoomRevenueToday, "earnedRoomRevenueToday");
        }
    }
}
