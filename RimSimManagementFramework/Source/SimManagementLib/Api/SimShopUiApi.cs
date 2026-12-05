using SimManagementLib.SimDef;
using SimManagementLib.SimMapComp;
using SimManagementLib.SimThingClass;
using SimManagementLib.Tool;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace SimManagementLib.Api
{
    //提供商店 UI 插件化入口，负责页面查询、运行时注册、刷新请求和当前上下文访问。
    public static class SimShopUiApi
    {
        private static readonly List<ShopUiPageDef> runtimePages = new List<ShopUiPageDef>();
        private static readonly Dictionary<string, ShopUiContext> activeContextsByDefName = new Dictionary<string, ShopUiContext>();
        private static ShopUiContext currentContext;
        internal static uint RefreshVersion { get; private set; }

        //从货柜管理窗口提交已保存的补货缺口，并提示玩家当前结果。
        public static void RequestSavedRestock(IShopStorage storage)
        {
            if (storage?.Host?.Spawned != true) return;
            string issue = storage.RestockSourceIssue;
            if (!issue.NullOrEmpty())
            {
                Messages.Message(issue, storage.Host, MessageTypeDefOf.RejectInput, false);
                return;
            }
            var queue = storage.Host.Map.GetComponent<MapComponent_RestockTaskQueue>();
            int requested = queue.ActivateSavedRestockTargets(storage, out bool hasTargets, out bool capacityBlocked);
            if (requested > 0)
            {
                Messages.Message(SimTranslation.T("RSMF.StorageSales.RestockTriggered", requested.Named("count")),
                    storage.Host, MessageTypeDefOf.TaskCompletion, false);
                return;
            }
            string key = capacityBlocked ? "RSMF.Restock.NoFreeCapacity"
                : hasTargets ? "RSMF.Restock.TargetsCovered" : "RSMF.Restock.NoSavedTargets";
            Messages.Message(SimTranslation.T(key), storage.Host, MessageTypeDefOf.RejectInput, false);
        }

        //按范围、可见性和排序返回可绘制页面。
        public static List<ShopUiPageDef> GetPages(ShopUiPageScope scope, ShopUiContext context)
        {
            IEnumerable<ShopUiPageDef> xmlPages = DefDatabase<ShopUiPageDef>.AllDefsListForReading ?? new List<ShopUiPageDef>();
            return xmlPages.Concat(runtimePages)
                .Where(page => PageMatchesScope(page, scope))
                .Where(page => RequiredModsLoaded(page))
                .Where(page => SafeCanShow(page, context))
                .OrderBy(page => page.order)
                .ThenBy(page => page.defName)
                .ToList();
        }

        //运行时注册 UI 页面，负责给代码模组提供无需 XML 的挂载方式。
        public static ShopUiPageDef RegisterRuntimePage(string defName, string label, ShopUiPageScope scope, int order, Type workerClass, bool replace = false)
        {
            if (string.IsNullOrWhiteSpace(defName))
                throw new ArgumentException("运行时页面 defName 不能为空。", nameof(defName));

            ShopUiPageDef existing = runtimePages.FirstOrDefault(page => page.defName == defName);
            if (existing != null && !replace)
                return existing;
            if (existing != null)
                runtimePages.Remove(existing);

            ShopUiPageDef pageDef = new ShopUiPageDef
            {
                defName = defName,
                label = label ?? defName,
                scope = scope,
                order = order,
                workerClass = workerClass ?? typeof(ShopUiPageWorker),
                defaultVisible = true
            };
            runtimePages.Add(pageDef);
            RequestRefresh();
            return pageDef;
        }

        //注册服务子页，沿用普通页面的可见性、排序和统一保存流程。
        public static ShopUiPageDef RegisterRuntimeServicePage(string defName, string label, int order, Type workerClass, bool replace = false)
        {
            ShopUiPageDef page = RegisterRuntimePage(defName, label, ShopUiPageScope.ShopManager, order, workerClass, replace);
            page.isServicePage = true;
            RequestRefresh();
            return page;
        }

        //请求窗口重建页面缓存。
        public static void RequestRefresh()
        {
            RefreshVersion++;
        }

        //报告外部玩法的 Pawn 进度，职责是让扩展通过公开 API 复用框架头顶进度条。
        public static void ReportPawnProgress(Pawn pawn, float progress)
        {
            Tool.ShopProgressBarUtility.Report(pawn, UnityEngine.Mathf.Clamp01(progress));
        }

        //清除外部玩法的 Pawn 进度，职责是保证成功、中断和失败路径都能释放框架进度状态。
        public static void ClearPawnProgress(Pawn pawn)
        {
            Tool.ShopProgressBarUtility.Clear(pawn);
        }

        //尝试获取当前绘制中的上下文，负责让外部工具和 Worker 安全访问窗口状态。
        public static bool TryGetContext<TContext>(out TContext context) where TContext : ShopUiContext
        {
            context = currentContext as TContext;
            if (context != null)
                return true;

            foreach (ShopUiContext activeContext in activeContextsByDefName.Values)
            {
                if (activeContext is TContext typed)
                {
                    context = typed;
                    return true;
                }
            }

            return false;
        }

        //在受保护环境中执行页面回调，负责隔离外部模组异常和恢复 GUI 状态。
        internal static void SafeInvoke(ShopUiPageDef page, ShopUiContext context, string stage, Action<ShopUiPageWorker> action)
        {
            GameFont oldFont = Text.Font;
            UnityEngine.TextAnchor oldAnchor = Text.Anchor;
            bool oldWordWrap = Text.WordWrap;
            UnityEngine.Color oldColor = UnityEngine.GUI.color;
            currentContext = context;

            try
            {
                if (context != null)
                {
                    //切换页面或开始本轮绘制时清除旧异常，只展示当前页面本次调用的错误。
                    if (context.PageDef != page || stage == "DrawPage")
                        context.RecordException(null);
                    context.PageDef = page;
                    if (page != null)
                        activeContextsByDefName[page.defName] = context;
                }
                action?.Invoke(page?.Worker);
            }
            catch (Exception ex)
            {
                context?.RecordException(ex);
                Log.Error($"[SimShop.UI] 页面 {page?.defName ?? "<null>"} 在 {stage} 阶段出错: {ex}");
            }
            finally
            {
                currentContext = null;
                Text.Font = oldFont;
                Text.Anchor = oldAnchor;
                Text.WordWrap = oldWordWrap;
                UnityEngine.GUI.color = oldColor;
            }
        }

        //显示确定的物品图标气泡，职责是让外部玩法复用顾客气泡动画且不受随机表情概率影响。
        public static void ShowCustomerThingBubble(Pawn customer, ThingDef thingDef)
        {
            if (customer?.Spawned == true && thingDef != null)
                SimManagementLib.Tool.ShopBubbleUtility.ShowThingBubble(customer, thingDef);
        }

        //清理窗口持有的上下文，负责避免关闭窗口后外部代码拿到过期对象。
        internal static void ClearContext(ShopUiContext context)
        {
            if (context == null) return;
            context.ClearPageStates();
            List<string> removeKeys = activeContextsByDefName
                .Where(pair => ReferenceEquals(pair.Value, context))
                .Select(pair => pair.Key)
                .ToList();
            for (int i = 0; i < removeKeys.Count; i++)
                activeContextsByDefName.Remove(removeKeys[i]);
        }

        //判断页面是否匹配指定挂载范围。
        private static bool PageMatchesScope(ShopUiPageDef page, ShopUiPageScope scope)
        {
            if (page == null) return false;
            return page.scope == ShopUiPageScope.Both || page.scope == scope;
        }

        //判断页面依赖的模组是否已启用。
        private static bool RequiredModsLoaded(ShopUiPageDef page)
        {
            if (page?.requiredModPackageIds == null || page.requiredModPackageIds.Count == 0)
                return true;

            for (int i = 0; i < page.requiredModPackageIds.Count; i++)
            {
                string packageId = page.requiredModPackageIds[i];
                if (!string.IsNullOrWhiteSpace(packageId) && ModLister.GetActiveModWithIdentifier(packageId, true) == null)
                    return false;
            }

            return true;
        }

        //安全执行页面可见性判断。
        private static bool SafeCanShow(ShopUiPageDef page, ShopUiContext context)
        {
            try
            {
                if (context != null)
                    context.PageDef = page;
                return page?.Worker?.CanShow(context) != false;
            }
            catch (Exception ex)
            {
                Log.Error($"[SimShop.UI] 页面 {page?.defName ?? "<null>"} 可见性判断失败: {ex}");
                return false;
            }
        }
    }
}
