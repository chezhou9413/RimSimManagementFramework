using HarmonyLib;
using RimWorld;
using SimManagementLib.SimMapComp;
using SimManagementLib.SimThingClass;
using SimManagementLib.SimThingComp;
using Verse;
using Verse.AI;

namespace SimManagementLib.Patch
{
    //排队中的补货任务被取消或清空时同步释放其预预约租约与在途登记。
    [HarmonyPatch(typeof(QueuedJob), nameof(QueuedJob.Cleanup))]
    public static class Patch_QueuedJob_Cleanup_RestockLease
    {
        //仅清理已经进入补货队列租约的普通与专业补货任务。
        public static void Prefix(QueuedJob __instance, Pawn pawn)
        {
            Job job = __instance?.job;
            if (job?.def == null)
                return;
            string defName = job.def.defName;
            if (defName != "DepositToMegaStorage" && defName != "RestockUniqueGoodsContainer")
                return;

            Thing storageThing = job.GetTarget(TargetIndex.B).Thing;
            Map map = storageThing?.MapHeld ?? pawn?.MapHeld;
            if (defName == "DepositToMegaStorage"
                && pawn != null
                && storageThing is IHaulEnroute route
                && storageThing is not ISlotGroupParent
                && ShopStorage.For(storageThing) is ThingComp_StorageSales)
            {
                map?.enrouteManager.ReleaseFor(route, pawn);
            }
            map?.GetComponent<MapComponent_RestockTaskQueue>()?.ReleaseLease(job, "排队补货任务取消");
        }
    }
}
