using RimWorld;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace SimManagementLib.Tool
{
    //维护商店顾客专用的隐藏中立派系和顾客身份。
    public static class CustomerNeutralFactionUtility
    {
        internal const string CustomerFactionDefName = "SimShop_NeutralCustomerFaction";

        /// <summary>
        /// 判断指定派系是否为商店顾客专用中立派系，供生成、战斗和兼容补丁统一识别顾客身份。
        /// </summary>
        public static bool IsCustomerFaction(Faction faction)
        {
            return faction?.def != null && faction.def.defName == CustomerFactionDefName;
        }

        //读档时只同步已存在的顾客派系，未营业的世界仍按需创建派系。
        internal static void RestoreCustomerRelations()
        {
            Faction faction = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(IsCustomerFaction);
            if (faction != null)
                EnsureNeutralRelations(faction);
        }

        //首次创建时先建立双向关系，再让地图和其他模组收到派系加入通知。
        public static Faction GetOrCreateCustomerFaction()
        {
            FactionDef factionDef = DefDatabase<FactionDef>.GetNamedSilentFail(CustomerFactionDefName);
            if (factionDef == null)
            {
                Log.Error("[SimShop] " + SimTranslation.T("RSMF.CustomerFaction.MissingDef", CustomerFactionDefName.Named("defName")));
                return null;
            }

            Faction faction = Find.FactionManager.AllFactionsListForReading
                .FirstOrDefault(f => f != null && f.def == factionDef);
            if (faction == null)
            {
                faction = CreateCustomerFactionWithoutLeader(factionDef);
                faction.Name = SimTranslation.T("RSMF.CustomerFaction.Name");
                faction.hidden = true;
                faction.temporary = true;
                EnsureNeutralRelations(faction);
                Find.FactionManager.Add(faction);
                return faction;
            }

            EnsureNeutralRelations(faction);
            return faction;
        }

        /// <summary>
        /// 判断 Pawn 是否是不能被转入顾客派系的真实世界派系领袖。
        /// </summary>
        public static bool IsProtectedFactionLeader(Pawn pawn)
        {
            if (pawn == null || !PawnUtility.IsFactionLeader(pawn)) return false;

            Faction leaderFaction = PawnUtility.GetFactionLeaderFaction(pawn);
            return leaderFaction != null && !IsCustomerFaction(leaderFaction);
        }

        /// <summary>
        /// 创建顾客专用隐藏派系，负责避开原版生成派系领袖时的亲属关系生成流程。
        /// </summary>
        private static Faction CreateCustomerFactionWithoutLeader(FactionDef factionDef)
        {
            Faction faction = new Faction
            {
                def = factionDef,
                loadID = Find.UniqueIDsManager.GetNextFactionID(),
                colorFromSpectrum = 0.5f,
                hidden = true,
                temporary = true
            };

            if (factionDef.humanlikeFaction)
            {
                faction.ideos = new FactionIdeosTracker(faction);
                if (ModsConfig.IdeologyActive)
                    faction.ideos.ChooseOrGenerateIdeo(new IdeoGenerationParms(factionDef, hidden: true, requiredPreceptsOnly: true));
            }

            return faction;
        }

        /// <summary>
        /// 将指定 Pawn 转入商店顾客中立派系，清空会干扰顾客访问的敌对和战斗状态。
        /// </summary>
        public static bool ConvertPawnToCustomerFaction(Pawn pawn, out Faction customerFaction)
        {
            customerFaction = GetOrCreateCustomerFaction();
            return ConvertPawnToCustomerFaction(pawn, customerFaction);
        }

        //将 Pawn 转入已经准备好的顾客派系，职责是避免同一次生成重复执行派系创建和关系维护。
        public static bool ConvertPawnToCustomerFaction(Pawn pawn, Faction customerFaction)
        {
            if (pawn == null || customerFaction == null || !IsCustomerFaction(customerFaction)) return false;

            if (IsProtectedFactionLeader(pawn))
            {
                Log.Warning("[SimShop] 跳过真实派系领袖顾客转换，避免原派系领袖被替换：" + pawn.LabelShortCap);
                return false;
            }

            if (pawn.Faction != customerFaction)
                pawn.SetFaction(customerFaction);

            pawn.mindState?.Reset(clearInspiration: false, clearMentalState: true);
            pawn.jobs?.StopAll();
            pawn.ClearAllReservations();
            if (pawn.drafter != null)
                pawn.drafter.Drafted = false;
            pawn.mindState.enemyTarget = null;
            pawn.mindState.lastAttackedTarget = null;
            pawn.mindState.lastAttackTargetTick = -999999;
            return true;
        }

        //把读档后出现的新派系也纳入顾客关系。
        private static void EnsureNeutralRelations(Faction customerFaction)
        {
            List<Faction> factions = Find.FactionManager.AllFactionsListForReading;
            for (int i = 0; i < factions.Count; i++)
            {
                Faction other = factions[i];
                if (other == null || other == customerFaction) continue;
                EnsureNeutralRelation(customerFaction, other);
            }
        }

        //原版 SetRelation 会同时建立反向关系，已有关系则原地更新。
        internal static void EnsureNeutralRelation(Faction faction, Faction other)
        {
            FactionRelation forward = faction.RelationWith(other, allowNull: true);
            FactionRelation reverse = other.RelationWith(faction, allowNull: true);
            if (forward == null || reverse == null)
            {
                faction.SetRelation(new FactionRelation(other, FactionRelationKind.Neutral) { baseGoodwill = 0 });
                return;
            }

            forward.kind = reverse.kind = FactionRelationKind.Neutral;
            forward.baseGoodwill = reverse.baseGoodwill = 0;
        }
    }
}
