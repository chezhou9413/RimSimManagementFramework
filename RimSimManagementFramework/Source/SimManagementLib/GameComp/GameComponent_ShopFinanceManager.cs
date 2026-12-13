using RimWorld;
using SimManagementLib.Pojo;
using SimManagementLib.SimThingClass;
using SimManagementLib.SimZone;
using SimManagementLib.Tool;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace SimManagementLib.GameComp
{
    //管理商店收入、利润、待结账账单和历史账单，负责把商品、套餐和服务收入提交到统一财务统计。
    public partial class GameComponent_ShopFinanceManager : GameComponent
    {
        private const int DefaultMaxBillRecords = 2000;

        private float totalIncome;

        private Dictionary<string, int> productSoldCounts = new Dictionary<string, int>();
        private Dictionary<string, float> productRevenues = new Dictionary<string, float>();

        private Dictionary<string, int> comboSoldCounts = new Dictionary<string, int>();
        private Dictionary<string, float> comboRevenues = new Dictionary<string, float>();

        private Dictionary<string, int> serviceSoldCounts = new Dictionary<string, int>();
        private Dictionary<string, float> serviceRevenues = new Dictionary<string, float>();
        private Dictionary<string, int> customLineSoldCounts = new Dictionary<string, int>();
        private Dictionary<string, float> customLineRevenues = new Dictionary<string, float>();

        private Dictionary<int, ShopFinanceState> shopStates = new Dictionary<int, ShopFinanceState>();
        private Dictionary<int, float> dailyRevenue = new Dictionary<int, float>();
        private Dictionary<int, float> dailyProfit = new Dictionary<int, float>();

        private List<FinanceBillRecord> billRecords = new List<FinanceBillRecord>();
        private Dictionary<int, PendingFinanceBill> pendingBills = new Dictionary<int, PendingFinanceBill>();

        private List<int> tmpPendingKeys;
        private List<PendingFinanceBill> tmpPendingValues;
        private List<int> tmpStateKeys;
        private List<ShopFinanceState> tmpStateValues;

        // 旧存档兼容字段，用于把早期按区域分散保存的收入迁移到 ShopFinanceState。
        private Dictionary<int, float> legacyShopRevenue;
        private Dictionary<int, float> legacyShopProfit;
        private Dictionary<int, string> legacyShopLabels;
        private List<string> tmpLegacyLabels;

        public float TotalIncome => totalIncome;
        public IReadOnlyDictionary<string, int> ProductSoldCounts => productSoldCounts;
        public IReadOnlyDictionary<string, float> ProductRevenues => productRevenues;
        public IReadOnlyDictionary<string, int> ComboSoldCounts => comboSoldCounts;
        public IReadOnlyDictionary<string, float> ComboRevenues => comboRevenues;
        public IReadOnlyDictionary<string, int> ServiceSoldCounts => serviceSoldCounts;
        public IReadOnlyDictionary<string, float> ServiceRevenues => serviceRevenues;
        public IReadOnlyDictionary<string, int> CustomLineSoldCounts => customLineSoldCounts;
        public IReadOnlyDictionary<string, float> CustomLineRevenues => customLineRevenues;
        public IReadOnlyDictionary<int, float> ShopRevenue => shopStates.ToDictionary(kv => kv.Key, kv => kv.Value?.revenue ?? 0f);
        public IReadOnlyDictionary<int, float> ShopProfit => shopStates.ToDictionary(kv => kv.Key, kv => kv.Value?.profit ?? 0f);
        public IReadOnlyDictionary<int, float> DailyRevenue => dailyRevenue;
        public IReadOnlyDictionary<int, float> DailyProfit => dailyProfit;
        public IReadOnlyList<FinanceBillRecord> BillRecords => billRecords;

        //建立游戏财务组件，职责是承载全局经营统计和待结账明细。
        public GameComponent_ShopFinanceManager(Game game)
        {
        }

        //读写财务状态，职责是保存收入、成本、账单和各店统计。
        public override void ExposeData()
        {
            base.ExposeData();
            ExposeImmediateTransactions();

            Scribe_Values.Look(ref totalIncome, "totalIncome", 0f);

            Scribe_Collections.Look(ref productSoldCounts, "productSoldCounts", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref productRevenues, "productRevenues", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref comboSoldCounts, "comboSoldCounts", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref comboRevenues, "comboRevenues", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref serviceSoldCounts, "serviceSoldCounts", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref serviceRevenues, "serviceRevenues", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref customLineSoldCounts, "customLineSoldCounts", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref customLineRevenues, "customLineRevenues", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref shopStates, "shopStates", LookMode.Value, LookMode.Deep, ref tmpStateKeys, ref tmpStateValues);
            Scribe_Collections.Look(ref dailyRevenue, "dailyRevenue", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref dailyProfit, "dailyProfit", LookMode.Value, LookMode.Value);
            ExposeCandles();
            Scribe_Collections.Look(ref billRecords, "billRecords", LookMode.Deep);
            Scribe_Collections.Look(ref pendingBills, "pendingBills", LookMode.Value, LookMode.Deep, ref tmpPendingKeys, ref tmpPendingValues);

            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                Scribe_Collections.Look(ref legacyShopRevenue, "shopRevenue", LookMode.Value, LookMode.Value);
                Scribe_Collections.Look(ref legacyShopProfit, "shopProfit", LookMode.Value, LookMode.Value);
                Scribe_Collections.Look(ref legacyShopLabels, "shopLabels", LookMode.Value, LookMode.Value, ref tmpStateKeys, ref tmpLegacyLabels);
            }

            if (productSoldCounts == null) productSoldCounts = new Dictionary<string, int>();
            if (productRevenues == null) productRevenues = new Dictionary<string, float>();
            if (comboSoldCounts == null) comboSoldCounts = new Dictionary<string, int>();
            if (comboRevenues == null) comboRevenues = new Dictionary<string, float>();
            if (serviceSoldCounts == null) serviceSoldCounts = new Dictionary<string, int>();
            if (serviceRevenues == null) serviceRevenues = new Dictionary<string, float>();
            if (customLineSoldCounts == null) customLineSoldCounts = new Dictionary<string, int>();
            if (customLineRevenues == null) customLineRevenues = new Dictionary<string, float>();
            if (shopStates == null) shopStates = new Dictionary<int, ShopFinanceState>();
            if (dailyRevenue == null) dailyRevenue = new Dictionary<int, float>();
            if (dailyProfit == null) dailyProfit = new Dictionary<int, float>();
            if (billRecords == null) billRecords = new List<FinanceBillRecord>();
            if (pendingBills == null) pendingBills = new Dictionary<int, PendingFinanceBill>();

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                MigrateLegacyShopStates();
                TrimBillRecordsIfNeeded();
            }
        }

        public void QueueProductSale(Pawn customer, Zone_Shop zone, ThingDef productDef, int count, float amount, float cost = 0f)
        {
            if (customer == null || productDef == null || count <= 0 || amount <= 0f) return;

            PendingFinanceBill pending = GetOrCreatePending(customer, zone);
            pending.AddOrMergeLine(new FinanceLineItem
            {
                lineType = FinanceLineTypes.Product,
                isCombo = false,
                label = productDef.LabelCap.RawText,
                defName = productDef.defName,
                count = count,
                amount = amount,
                cost = Mathf.Max(0f, cost)
            });
        }

        public void QueueComboSale(Pawn customer, Zone_Shop zone, string comboName, float amount, float cost = 0f)
        {
            if (customer == null || amount <= 0f) return;
            string finalName = string.IsNullOrEmpty(comboName) ? SimTranslation.T("RSMF.Common.UnnamedCombo") : comboName;

            PendingFinanceBill pending = GetOrCreatePending(customer, zone);
            pending.AddOrMergeLine(new FinanceLineItem
            {
                lineType = FinanceLineTypes.Combo,
                isCombo = true,
                label = finalName,
                defName = "",
                count = 1,
                amount = amount,
                cost = Mathf.Max(0f, cost)
            });
        }

        //把顾客选择或完成的服务费用加入待结账账单。
        public void QueueServiceSale(Pawn customer, Zone_Shop zone, string serviceDefName, string serviceLabel, int count, float amount)
        {
            if (customer == null || string.IsNullOrEmpty(serviceDefName) || count <= 0 || amount <= 0f) return;

            PendingFinanceBill pending = GetOrCreatePending(customer, zone);
            pending.AddOrMergeLine(new FinanceLineItem
            {
                lineType = FinanceLineTypes.Service,
                isCombo = false,
                label = string.IsNullOrEmpty(serviceLabel) ? serviceDefName : serviceLabel,
                defName = serviceDefName,
                count = count,
                amount = amount,
                cost = 0f
            });
        }

        //把外部自定义财务明细加入顾客待结账账单。
        public void QueueCustomLine(Pawn customer, Zone_Shop zone, FinanceLineItem line)
        {
            if (customer == null || line == null || (line.amount <= 0f && line.cost <= 0f)) return;
            ShopFinanceLineTypeUtility.NormalizeLine(line);
            PendingFinanceBill pending = GetOrCreatePending(customer, zone);
            pending.AddOrMergeLine(line);
        }

        //提交自动售货机直接成交的商品收入，不经过顾客待结账账单和收银台。
        public void CommitVendingMachineSale(Pawn customer, Building_SimContainer machine, ThingDef productDef, int count, int paidSilver, float cost = 0f)
        {
            if (machine == null || productDef == null || count <= 0 || paidSilver <= 0) return;

            int machineId = GetVendingMachineFinanceKey(machine);
            string machineLabel = machine.StorageDisplayLabel;
            int gameDay = GenDate.DaysPassed;
            FinanceLineItem line = new FinanceLineItem
            {
                lineType = FinanceLineTypes.Product,
                isCombo = false,
                label = productDef.LabelCap.RawText,
                defName = productDef.defName,
                count = count,
                amount = paidSilver,
                cost = Mathf.Max(0f, cost)
            };

            billRecords.Add(new FinanceBillRecord
            {
                tickAbs = Find.TickManager.TicksAbs,
                gameDay = gameDay,
                zoneId = machineId,
                zoneLabel = SimTranslation.T("RSMF.Business.VendingMachineLabel", machineLabel.Named("label")),
                customerName = customer?.LabelShortCap ?? SimTranslation.T("RSMF.Business.VendingMachineCustomer"),
                paidSilver = paidSilver,
                lines = new List<FinanceLineItem> { line }
            });
            TrimBillRecordsIfNeeded();

            float profit = paidSilver - Mathf.Max(0f, cost);
            RecordProfitCandle(gameDay, profit, billRecords[^1]);
            totalIncome += paidSilver;
            AddFloat(dailyRevenue, gameDay, paidSilver);
            AddFloat(dailyProfit, gameDay, profit);
            AddInt(productSoldCounts, productDef.defName, count);
            AddFloat(productRevenues, productDef.defName, paidSilver);

            ShopFinanceState state = GetOrCreateShopState(machineId, SimTranslation.T("RSMF.Business.VendingMachineLabel", machineLabel.Named("label")));
            state.revenue += paidSilver;
            state.profit += profit;
        }

        //清除顾客待结账记录，职责是让失败或结束的交易不遗留待处理明细。
        public void ClearPendingBill(Pawn customer)
        {
            if (customer == null) return;
            pendingBills.Remove(customer.thingIDNumber);
        }

        //预算查询只读取合计，保留原明细供结账回调使用。
        internal float GetPendingBillAmount(int customerId) =>
            pendingBills.TryGetValue(customerId, out var bill) ? bill.TotalAmount : 0f;

        //返回顾客当前待结账账单明细副本，用于在提交或清理账单前生成顾客点评摘要。
        public List<FinanceLineItem> GetPendingBillLines(Pawn customer)
        {
            if (customer == null) return new List<FinanceLineItem>();
            if (!pendingBills.TryGetValue(customer.thingIDNumber, out PendingFinanceBill pending) || pending == null)
                return new List<FinanceLineItem>();
            return CloneLines(pending.lines);
        }

        //提交收银成功结果，职责是按实际付款更新收入、利润和账单历史。
        public void CommitCheckout(Pawn customer, Building_CashRegister register, int paidSilver)
        {
            if (customer == null || paidSilver <= 0) return;

            int customerId = customer.thingIDNumber;
            if (!pendingBills.TryGetValue(customerId, out PendingFinanceBill pending))
            {
                pending = new PendingFinanceBill();
            }

            if (pending.zoneId < 0 || string.IsNullOrEmpty(pending.zoneLabel))
            {
                Zone_Shop fallbackZone = FindZoneByRegister(register);
                if (fallbackZone != null)
                {
                    pending.zoneId = fallbackZone.ID;
                    pending.zoneLabel = fallbackZone.label;
                }
            }

            int gameDay = GenDate.DaysPassed;
            string zoneLabel = string.IsNullOrEmpty(pending.zoneLabel) ? SimTranslation.T("RSMF.Common.UnnamedShop") : pending.zoneLabel;
            int zoneId = pending.zoneId;

            FinanceBillRecord bill = new FinanceBillRecord
            {
                tickAbs = Find.TickManager.TicksAbs,
                gameDay = gameDay,
                zoneId = zoneId,
                zoneLabel = zoneLabel,
                customerName = customer.LabelShortCap,
                paidSilver = paidSilver,
                lines = CloneLines(pending.lines)
            };
            billRecords.Add(bill);
            TrimBillRecordsIfNeeded();

            totalIncome += paidSilver;
            float totalCost = 0f;

            ShopFinanceState shopState = zoneId >= 0 ? GetOrCreateShopState(zoneId, zoneLabel) : null;
            if (shopState != null)
            {
                shopState.revenue += paidSilver;
            }

            for (int i = 0; i < pending.lines.Count; i++)
            {
                FinanceLineItem line = pending.lines[i];
                if (line == null) continue;
                totalCost += Mathf.Max(0f, line.cost);
                if (line.count <= 0 || line.amount <= 0f) continue;

                string lineType = line.EffectiveLineType;
                if (lineType == FinanceLineTypes.Combo)
                {
                    string comboKey = string.IsNullOrEmpty(line.label) ? SimTranslation.T("RSMF.Common.UnnamedCombo") : line.label;
                    AddInt(comboSoldCounts, comboKey, line.count);
                    AddFloat(comboRevenues, comboKey, line.amount);
                }
                else if (lineType == FinanceLineTypes.Service)
                {
                    //动作编号只供付款回调，按服务名称合并长期统计。
                    string serviceKey = string.IsNullOrEmpty(line.defName) || line.defName.StartsWith("CustomerActionOrder/", System.StringComparison.Ordinal)
                        ? line.label : line.defName;
                    AddInt(serviceSoldCounts, serviceKey, line.count);
                    AddFloat(serviceRevenues, serviceKey, line.amount);
                }
                else if (!ShopFinanceLineTypeUtility.IsBuiltInLineType(lineType))
                {
                    string customKey = ShopFinanceLineTypeUtility.GetStatKey(line);
                    AddInt(customLineSoldCounts, customKey, line.count);
                    AddFloat(customLineRevenues, customKey, line.amount);
                }
                else
                {
                    string productKey = string.IsNullOrEmpty(line.defName) ? line.label : line.defName;
                    AddInt(productSoldCounts, productKey, line.count);
                    AddFloat(productRevenues, productKey, line.amount);
                }
            }

            float profit = paidSilver - totalCost;
            RecordProfitCandle(gameDay, profit, bill);
            AddFloat(dailyRevenue, gameDay, paidSilver);
            AddFloat(dailyProfit, gameDay, profit);
            if (shopState != null)
            {
                shopState.profit += profit;
            }

            pendingBills.Remove(customerId);
        }

        //查询财务记录中的店铺名称，职责是提供总览显示文本。
        public string GetShopLabel(int zoneId)
        {
            if (shopStates.TryGetValue(zoneId, out ShopFinanceState state) && state != null && !string.IsNullOrEmpty(state.label))
                return state.label;
            if (zoneId < 0) return SimTranslation.T("RSMF.Business.UnknownShop");
            return SimTranslation.T("RSMF.Business.ShopFallback", zoneId.Named("id"));
        }

        //取得顾客本店待付款账单，职责是集中追加未结算明细。
        private PendingFinanceBill GetOrCreatePending(Pawn customer, Zone_Shop zone)
        {
            int customerId = customer.thingIDNumber;
            if (!pendingBills.TryGetValue(customerId, out PendingFinanceBill pending))
            {
                pending = new PendingFinanceBill();
                pendingBills[customerId] = pending;
            }

            if (zone != null)
            {
                pending.zoneId = zone.ID;
                pending.zoneLabel = zone.label;
            }

            return pending;
        }

        //取得单店财务状态，职责是统一维护店名、收入及利润。
        private ShopFinanceState GetOrCreateShopState(int zoneId, string label)
        {
            if (!shopStates.TryGetValue(zoneId, out ShopFinanceState state) || state == null)
            {
                state = new ShopFinanceState();
                shopStates[zoneId] = state;
            }

            if (!string.IsNullOrEmpty(label))
            {
                state.label = label;
            }

            if (string.IsNullOrEmpty(state.label))
            {
                state.label = SimTranslation.T("RSMF.Business.ShopFallback", zoneId.Named("id"));
            }

            return state;
        }

        //为自动售货机生成不会与商店区域 ID 冲突的财务键。
        private static int GetVendingMachineFinanceKey(Building_SimContainer machine)
        {
            return -1000000 - Mathf.Max(0, machine?.thingIDNumber ?? 0);
        }

        //整合历史财务字典，职责是汇入统一的店铺财务状态。
        private void MigrateLegacyShopStates()
        {
            if (legacyShopRevenue == null && legacyShopProfit == null && legacyShopLabels == null)
            {
                return;
            }

            HashSet<int> keys = new HashSet<int>();
            AddKeys(keys, legacyShopRevenue);
            AddKeys(keys, legacyShopProfit);
            AddKeys(keys, legacyShopLabels);

            foreach (int zoneId in keys)
            {
                string label = TryGet(legacyShopLabels, zoneId, out string savedLabel) ? savedLabel : null;
                ShopFinanceState state = GetOrCreateShopState(zoneId, label);
                if (TryGet(legacyShopRevenue, zoneId, out float revenue)) state.revenue = revenue;
                if (TryGet(legacyShopProfit, zoneId, out float profit)) state.profit = profit;
            }
        }

        //汇集字典中的店铺编号，职责是保留所有已有统计对象。
        private static void AddKeys<T>(HashSet<int> keys, Dictionary<int, T> source)
        {
            if (source == null) return;
            foreach (int key in source.Keys)
            {
                keys.Add(key);
            }
        }

        //读取指定编号的统计值，职责是统一处理字典查询结果。
        private static bool TryGet<T>(Dictionary<int, T> source, int key, out T value)
        {
            if (source != null && source.TryGetValue(key, out value)) return true;
            value = default(T);
            return false;
        }

        //复制账单明细，职责是隔离待付款记录与历史快照。
        private static List<FinanceLineItem> CloneLines(List<FinanceLineItem> source)
        {
            List<FinanceLineItem> result = new List<FinanceLineItem>();
            if (source == null) return result;

            for (int i = 0; i < source.Count; i++)
            {
                FinanceLineItem line = source[i];
                if (line == null) continue;

                result.Add(new FinanceLineItem
                {
                    label = line.label,
                    defName = line.defName,
                    lineType = line.EffectiveLineType,
                    isCombo = line.isCombo,
                    count = line.count,
                    amount = line.amount,
                    cost = line.cost
                });
                ShopFinanceLineTypeUtility.NormalizeLine(result[result.Count - 1]);
            }

            return result;
        }

        //查找收银台所属店铺，职责是把付款归入对应经营区域。
        private static Zone_Shop FindZoneByRegister(Building_CashRegister register)
        {
            if (register?.Map == null || !register.Spawned) return null;
            return register.Map.zoneManager.AllZones
                .OfType<Zone_Shop>()
                .FirstOrDefault(z => z.Cells.Contains(register.Position));
        }

        //累加整数统计，职责是维护商品或业务成交次数。
        private static void AddInt(Dictionary<string, int> map, string key, int value)
        {
            if (string.IsNullOrEmpty(key) || value == 0) return;
            if (map.TryGetValue(key, out int old))
                map[key] = old + value;
            else
                map[key] = value;
        }

        //累加金额统计，职责是维护业务或日期维度的经营数值。
        private static void AddFloat(Dictionary<string, float> map, string key, float value)
        {
            if (string.IsNullOrEmpty(key) || Math.Abs(value) < 0.001f) return;
            if (map.TryGetValue(key, out float old))
                map[key] = old + value;
            else
                map[key] = value;
        }

        //累加金额统计，职责是维护业务或日期维度的经营数值。
        private static void AddFloat(Dictionary<int, float> map, int key, float value)
        {
            if (Math.Abs(value) < 0.001f) return;
            if (map.TryGetValue(key, out float old))
                map[key] = old + value;
            else
                map[key] = value;
        }

        //限制账单历史规模，职责是清理超出保留上限的记录。
        private void TrimBillRecordsIfNeeded()
        {
            if (billRecords == null) return;

            int maxRecords = SimManagementLibMod.Settings?.maxFinanceBillRecords ?? DefaultMaxBillRecords;
            maxRecords = Mathf.Clamp(maxRecords, 200, 50000);
            while (billRecords.Count > maxRecords)
            {
                billRecords.RemoveAt(0);
            }
        }
    }
}
