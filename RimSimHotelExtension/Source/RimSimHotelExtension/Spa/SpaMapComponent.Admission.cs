using System.Linq;
using RimSimHotelExtension.GameComp;
using RimSimHotelExtension.Services;
using SimManagementLib.SimZone;
using Verse;

namespace RimSimHotelExtension.Spa
{
    //温泉客源、候位和购票共用同一套接待条件。
    public sealed partial class SpaMapComponent
    {
        //每位客人同时需要一个池位和一个柜子，排队不能额外增加接待名额。
        internal int CapacityFor(Zone_Shop shop)
        {
            int slots = Pools.Where(s => s.Shop == shop && s.Operational).Sum(s => s.Capacity);
            int lockers = Lockers.Count(l => l.Spawned && shop.ContainsCell(l.Position));
            return System.Math.Min(slots, lockers);
        }

        //已预订池位、正在排队和正在使用的顾客共享同一上限。
        internal bool HasRoomFor(Zone_Shop shop)
        {
            int remaining = CapacityFor(shop);
            foreach (var session in sessions)
                if (!session.IsTerminal && session.shopZoneId == shop.ID && --remaining <= 0) return false;
            return remaining > 0;
        }

        //散客不能用其他店的住宿合同入场，住客必须已办完入住且没有在找饭。
        internal static string AdmissionIssue(Pawn pawn, Zone_Shop shop)
        {
            if (shop == null) return "RSH.Text.ShopAreaWasRemoved";
            var hotel = HotelMapComponent.For(shop.Map);
            if (hotel.SettingsFor(shop).SpaGuestsOnly(shop) && hotel.FindStay(pawn)?.shopZoneId != shop.ID)
                return "RSH.Text.SpaResidentsOnly";
            if (HotelFoodUtility.IsHungry(pawn)) return "RSH.Text.SpaNeedsMeal";
            if (!HotelMoneyUtility.CanUseServices(pawn)) return "RSH.Text.GuestIsCheckingInOrOut";
            return null;
        }

        //保存接待范围、退房或需要进食时，未付款者立即交还柜位和排队号。
        private bool CheckAdmission(SpaSession session, Zone_Shop shop)
        {
            if (session.ticketPaid) return true;
            string issue = AdmissionIssue(session.customer, shop);
            if (issue == null) return true;
            Abort(session, issue);
            return false;
        }
    }
}
