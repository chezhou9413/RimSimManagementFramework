using SimManagementLib.SimZone;
using System.Collections.Generic;
using Verse;

namespace SimManagementLib.SimMapComp
{
    //类职责：保存单个商店的原子刷新快照，避免刷新热路径重新扫描货柜和服务设施。
    internal sealed class CustomerArrivalShopContext
    {
        public Zone_Shop Shop;
        public int CurrentCustomers;
        public int Capacity;
        public float DemandFactor = 1f;
        public bool HasCheckoutService;
        public bool IsOpen;
        public bool SnapshotReady;
        public IntVec3 EntryCell = IntVec3.Invalid;
        public readonly Dictionary<string, int> KindLimits = new();

        public bool IsAtCapacity => CurrentCustomers >= Capacity;

        //额度来自设施快照，实时扣除已在店内或正前往本店的人数。
        public int AvailablePlaces(string kindId)
        {
            if (!KindLimits.TryGetValue(kindId ?? "", out int limit)) return 0;
            return System.Math.Max(0, System.Math.Min(limit, Capacity) - CurrentCustomers);
        }

        //只读取已经完成的快照和实时客流。
        public bool CanSpawn(Pojo.RuntimeCustomerKind kind, bool requireCheckoutService = true)
        {
            return Shop != null
                && kind != null
                && !kind.pawnKindDefs.NullOrEmpty()
                && IsOpen
                && (!requireCheckoutService || HasCheckoutService)
                && AvailablePlaces(kind.kindId) > 0;
        }
    }
}
