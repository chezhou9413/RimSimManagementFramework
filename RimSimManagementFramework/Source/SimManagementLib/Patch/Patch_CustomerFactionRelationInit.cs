using System;
using HarmonyLib;
using RimWorld;
using SimManagementLib.Tool;
using Verse;

namespace SimManagementLib.Patch
{
    //仅在顾客派系参与时维护中立关系。
    [HarmonyPatch(typeof(Faction), nameof(Faction.TryMakeInitialRelationsWith))]
    public static class Patch_CustomerFactionRelationInit
    {
        //种族模组会在原版初始化后改写好感度，等所有后置补丁结束再同步双方。
        public static Exception Finalizer(Faction __instance, Faction other, Exception __exception)
        {
            if (!CustomerNeutralFactionUtility.IsCustomerFaction(__instance) && !CustomerNeutralFactionUtility.IsCustomerFaction(other))
                return __exception;

            if (__exception != null)
            {
                if (!IsAlienRaceRelationInferenceNullReference(__exception))
                    return __exception;

                Log.WarningOnce("[SimShop] Humanoid Alien Races 推断派系种族时发生空引用，已恢复顾客派系的中立关系。\n" + __exception, 74203191);
            }

            CustomerNeutralFactionUtility.EnsureNeutralRelation(__instance, other);
            return null;
        }

        //只处理 Humanoid Alien Races 推断派系种族时的空引用。
        private static bool IsAlienRaceRelationInferenceNullReference(Exception exception)
        {
            if (!(exception is NullReferenceException))
                return false;

            string stackTrace = exception.StackTrace;
            if (string.IsNullOrEmpty(stackTrace))
                return false;

            return stackTrace.Contains("AlienRace.HarmonyPatches")
                && stackTrace.Contains("TryMakeInitialRelationsWithPostfix");
        }
    }
}
