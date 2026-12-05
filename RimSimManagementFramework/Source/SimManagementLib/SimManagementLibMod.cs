using HarmonyLib;
using RimWorld;
using SimManagementLib.SimDialog;
using SimManagementLib.SimZone;
using SimManagementLib.Pojo;
using SimManagementLib.Tool;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace SimManagementLib
{
    //保存模拟经营框架的模组设置，负责顾客系统、财务日志和 AI 顾客评价配置的持久化。
    public class SimManagementLibSettings : ModSettings
    {
        public bool showCustomerArrivalMessage = true;
        public bool showCustomerInspectDetails = true;
        public bool showShopOperatingAlerts = true;
        public int customerArrivalCheckIntervalTicks = 500;
        public int largeRaidCombatPowerThreshold = CustomerSafetyUtility.DefaultLargeRaidCombatPowerThreshold;
        public int maxFinanceBillRecords = 2000;
        public int financeLogPageSize = 30;
        public bool enableJourneyDebugLog;
        public bool mirrorJourneyDebugLogToGameLog;
        public int journeyDebugLogMaxBytes = 4194304;
        public string debugForcedCustomerKindId = "";
        public bool showExtensionRecommendationPage = true;
        public List<string> businessManagerPageOrder = new List<string>();
        public List<string> businessManagerHiddenPages = new List<string>();
        public List<AnnouncementReadRecord> announcementReadRecords = new List<AnnouncementReadRecord>();
        public List<string> announcementReadKeys = new List<string>();
        public bool llmEnabled;
        public bool advisorEnabled;
        public int advisorMaxRounds;
        public bool advisorJsonMode = true;
        public bool advisorAutoApprove;
        public string advisorName = "经营顾问";
        public string advisorPersonality = "务实、耐心，回答简洁，说明数据依据。";
        public string advisorExpectations = "优先解决停业与缺货，兼顾利润、顾客体验和员工负担。";
        public string advisorAvatarId = "";
        public string advisorModel = "";
        public bool advisorSeparateConnection;
        public SimLlmProvider advisorProvider = SimLlmProvider.OpenAICompatible;
        public string advisorBaseUrl = "https://api.openai.com/v1";
        public string advisorApiKey = "";
        public SimLlmProvider llmProvider = SimLlmProvider.OpenAICompatible;
        public string llmOpenAiBaseUrl = "https://api.openai.com/v1";
        public string llmOpenAiApiKey = "";
        public string llmOpenAiModel = "gpt-4o-mini";
        public string llmAnthropicApiKey = "";
        public string llmAnthropicModel = "claude-3-5-haiku-latest";
        public bool reviewAiEnabled;
        public CustomerReviewProvider reviewProvider = CustomerReviewProvider.OpenAICompatible;
        public string openAiBaseUrl = "https://api.openai.com/v1";
        public string openAiApiKey = "";
        public string openAiModel = "gpt-4o-mini";
        public string anthropicApiKey = "";
        public string anthropicModel = "claude-3-5-haiku-latest";
        public float reviewSampleRate = 0.30f;
        public int reviewRequestsPerMinute = 2;
        public int maxReviewRecords = 1000;
        public float reviewTemperature = 1.05f;
        public float reviewForumReactionChance = 0.95f;
        public float reviewForumReplyChance = 0.75f;
        public int reviewRequestTimeoutSeconds = 90;
        public bool reviewHeavyModeEnabled;
        public bool reviewInfluencesCustomerSpawn;
        public bool reviewAbsurdNitpickEnabled;
        public float reviewAbsurdNitpickChance = 0.12f;
        public string reviewRootPrompt = CustomerReviewPromptDefaults.RootPrompt;
        public string reviewSystemPrompt = CustomerReviewPromptDefaults.SystemPrompt;
        public string reviewUserPrompt = CustomerReviewPromptDefaults.UserPrompt;
        public string reviewNicknamePrefixes = CustomerReviewPromptDefaults.NicknamePrefixes;
        public string reviewNicknameSuffixes = CustomerReviewPromptDefaults.NicknameSuffixes;
        public string reviewToneWords = CustomerReviewPromptDefaults.ToneWords;
        public string reviewPositiveWords = CustomerReviewPromptDefaults.PositiveWords;
        public string reviewNegativeWords = CustomerReviewPromptDefaults.NegativeWords;
        public string reviewBannedWords = CustomerReviewPromptDefaults.BannedWords;
        public int reviewConversationContextMaxChars = 48000;
        public string reviewPromptInputFormat = CustomerReviewPromptInjector.PromptInputFormatXml;
        public string reviewPromptEnabledNodeIds = "";
        public string reviewPromptNodeOrder = "";
        public string reviewPromptCustomNodes = "";
        //读写模组设置数据，负责兼容旧配置并限制数值范围。
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref showCustomerArrivalMessage, "showCustomerArrivalMessage", true);
            Scribe_Values.Look(ref showCustomerInspectDetails, "showCustomerInspectDetails", true);
            Scribe_Values.Look(ref showShopOperatingAlerts, "showShopOperatingAlerts", true);
            Scribe_Values.Look(ref customerArrivalCheckIntervalTicks, "customerArrivalCheckIntervalTicks", 500);
            Scribe_Values.Look(ref largeRaidCombatPowerThreshold, "largeRaidCombatPowerThreshold", CustomerSafetyUtility.DefaultLargeRaidCombatPowerThreshold);
            Scribe_Values.Look(ref maxFinanceBillRecords, "maxFinanceBillRecords", 2000);
            Scribe_Values.Look(ref financeLogPageSize, "financeLogPageSize", 30);
            Scribe_Values.Look(ref enableJourneyDebugLog, "enableJourneyDebugLog", false);
            Scribe_Values.Look(ref mirrorJourneyDebugLogToGameLog, "mirrorJourneyDebugLogToGameLog", false);
            Scribe_Values.Look(ref journeyDebugLogMaxBytes, "journeyDebugLogMaxBytes", 4194304);
            Scribe_Values.Look(ref debugForcedCustomerKindId, "debugForcedCustomerKindId", "");
            Scribe_Values.Look(ref showExtensionRecommendationPage, "showExtensionRecommendationPage", true);
            Scribe_Collections.Look(ref businessManagerPageOrder, "businessManagerPageOrder", LookMode.Value);
            Scribe_Collections.Look(ref businessManagerHiddenPages, "businessManagerHiddenPages", LookMode.Value);
            Scribe_Collections.Look(ref announcementReadRecords, "announcementReadRecords", LookMode.Deep);
            Scribe_Collections.Look(ref announcementReadKeys, "announcementReadKeys", LookMode.Value);
            Scribe_Values.Look(ref llmEnabled, "llmEnabled", false);
            Scribe_Values.Look(ref advisorEnabled, "advisorEnabled", false);
            Scribe_Values.Look(ref advisorMaxRounds, "advisorMaxRounds", 0);
            Scribe_Values.Look(ref advisorJsonMode, "advisorJsonMode", true);
            Scribe_Values.Look(ref advisorAutoApprove, "advisorAutoApprove", false);
            Scribe_Values.Look(ref advisorName, "advisorName", "经营顾问");
            Scribe_Values.Look(ref advisorPersonality, "advisorPersonality", "务实、耐心，回答简洁，说明数据依据。");
            Scribe_Values.Look(ref advisorExpectations, "advisorExpectations", "优先解决停业与缺货，兼顾利润、顾客体验和员工负担。");
            Scribe_Values.Look(ref advisorAvatarId, "advisorAvatarId", "");
            Scribe_Values.Look(ref advisorModel, "advisorModel", "");
            Scribe_Values.Look(ref advisorSeparateConnection, "advisorSeparateConnection", false);
            Scribe_Values.Look(ref advisorProvider, "advisorProvider", SimLlmProvider.OpenAICompatible);
            Scribe_Values.Look(ref advisorBaseUrl, "advisorBaseUrl", "https://api.openai.com/v1");
            Scribe_Values.Look(ref advisorApiKey, "advisorApiKey", "");
            Scribe_Values.Look(ref llmProvider, "llmProvider", SimLlmProvider.OpenAICompatible);
            Scribe_Values.Look(ref llmOpenAiBaseUrl, "llmOpenAiBaseUrl", "https://api.openai.com/v1");
            Scribe_Values.Look(ref llmOpenAiApiKey, "llmOpenAiApiKey", "");
            Scribe_Values.Look(ref llmOpenAiModel, "llmOpenAiModel", "gpt-4o-mini");
            Scribe_Values.Look(ref llmAnthropicApiKey, "llmAnthropicApiKey", "");
            Scribe_Values.Look(ref llmAnthropicModel, "llmAnthropicModel", "claude-3-5-haiku-latest");
            Scribe_Values.Look(ref reviewAiEnabled, "reviewAiEnabled", false);
            Scribe_Values.Look(ref reviewProvider, "reviewProvider", CustomerReviewProvider.OpenAICompatible);
            Scribe_Values.Look(ref openAiBaseUrl, "openAiBaseUrl", "https://api.openai.com/v1");
            Scribe_Values.Look(ref openAiApiKey, "openAiApiKey", "");
            Scribe_Values.Look(ref openAiModel, "openAiModel", "gpt-4o-mini");
            Scribe_Values.Look(ref anthropicApiKey, "anthropicApiKey", "");
            Scribe_Values.Look(ref anthropicModel, "anthropicModel", "claude-3-5-haiku-latest");
            Scribe_Values.Look(ref reviewSampleRate, "reviewSampleRate", 0.30f);
            Scribe_Values.Look(ref reviewRequestsPerMinute, "reviewRequestsPerMinute", 2);
            Scribe_Values.Look(ref maxReviewRecords, "maxReviewRecords", 1000);
            Scribe_Values.Look(ref reviewTemperature, "reviewTemperature", 1.05f);
            Scribe_Values.Look(ref reviewForumReactionChance, "reviewForumReactionChance", 0.95f);
            Scribe_Values.Look(ref reviewForumReplyChance, "reviewForumReplyChance", 0.75f);
            Scribe_Values.Look(ref reviewRequestTimeoutSeconds, "reviewRequestTimeoutSeconds", 90);
            Scribe_Values.Look(ref reviewHeavyModeEnabled, "reviewHeavyModeEnabled", false);
            Scribe_Values.Look(ref reviewInfluencesCustomerSpawn, "reviewInfluencesCustomerSpawn", false);
            Scribe_Values.Look(ref reviewAbsurdNitpickEnabled, "reviewAbsurdNitpickEnabled", false);
            Scribe_Values.Look(ref reviewAbsurdNitpickChance, "reviewAbsurdNitpickChance", 0.12f);
            Scribe_Values.Look(ref reviewRootPrompt, "reviewRootPrompt", CustomerReviewPromptDefaults.DefaultRootPrompt);
            Scribe_Values.Look(ref reviewSystemPrompt, "reviewSystemPrompt", CustomerReviewPromptDefaults.DefaultSystemPrompt);
            Scribe_Values.Look(ref reviewUserPrompt, "reviewUserPrompt", CustomerReviewPromptDefaults.DefaultUserPrompt);
            Scribe_Values.Look(ref reviewNicknamePrefixes, "reviewNicknamePrefixes", CustomerReviewPromptDefaults.DefaultNicknamePrefixes);
            Scribe_Values.Look(ref reviewNicknameSuffixes, "reviewNicknameSuffixes", CustomerReviewPromptDefaults.DefaultNicknameSuffixes);
            Scribe_Values.Look(ref reviewToneWords, "reviewToneWords", CustomerReviewPromptDefaults.DefaultToneWords);
            Scribe_Values.Look(ref reviewPositiveWords, "reviewPositiveWords", CustomerReviewPromptDefaults.DefaultPositiveWords);
            Scribe_Values.Look(ref reviewNegativeWords, "reviewNegativeWords", CustomerReviewPromptDefaults.DefaultNegativeWords);
            Scribe_Values.Look(ref reviewBannedWords, "reviewBannedWords", CustomerReviewPromptDefaults.DefaultBannedWords);
            Scribe_Values.Look(ref reviewConversationContextMaxChars, "reviewConversationContextMaxChars", 48000);
            Scribe_Values.Look(ref reviewPromptInputFormat, "reviewPromptInputFormat", CustomerReviewPromptInjector.PromptInputFormatXml);
            Scribe_Values.Look(ref reviewPromptEnabledNodeIds, "reviewPromptEnabledNodeIds", "");
            Scribe_Values.Look(ref reviewPromptNodeOrder, "reviewPromptNodeOrder", "");
            Scribe_Values.Look(ref reviewPromptCustomNodes, "reviewPromptCustomNodes", "");

            customerArrivalCheckIntervalTicks = Mathf.Clamp(customerArrivalCheckIntervalTicks, 120, 5000);
            largeRaidCombatPowerThreshold = Mathf.Clamp(largeRaidCombatPowerThreshold, 0, 100000);
            advisorMaxRounds = Math.Max(0, advisorMaxRounds);
            maxFinanceBillRecords = Mathf.Clamp(maxFinanceBillRecords, 200, 50000);
            financeLogPageSize = Mathf.Clamp(financeLogPageSize, 10, 200);
            journeyDebugLogMaxBytes = Mathf.Clamp(journeyDebugLogMaxBytes, 262144, 16777216);
            reviewSampleRate = Mathf.Clamp01(reviewSampleRate);
            reviewRequestsPerMinute = Mathf.Clamp(reviewRequestsPerMinute, 1, 60);
            maxReviewRecords = Mathf.Clamp(maxReviewRecords, 50, 10000);
            reviewTemperature = Mathf.Clamp(reviewTemperature, 0.1f, 2f);
            reviewForumReactionChance = Mathf.Clamp01(reviewForumReactionChance);
            reviewForumReplyChance = Mathf.Clamp01(reviewForumReplyChance);
            reviewRequestTimeoutSeconds = Mathf.Clamp(reviewRequestTimeoutSeconds, 20, 180);
            reviewAbsurdNitpickChance = Mathf.Clamp01(reviewAbsurdNitpickChance);
            reviewConversationContextMaxChars = Mathf.Clamp(reviewConversationContextMaxChars, 0, 64000);
            if (debugForcedCustomerKindId == null)
                debugForcedCustomerKindId = "";
            NormalizeBusinessManagerPageSettings();
            AnnouncementClientState.NormalizeHistory(this);
            NormalizeLlmSettingsText();
            MigrateLegacyReviewAiConnectionSettings();
            SyncLegacyReviewAiConnectionFields();
            NormalizeReviewSettingsText();
        }
        //规范化经商管理页面配置，负责移除空白和重复的页面标识。
        private void NormalizeBusinessManagerPageSettings()
        {
            businessManagerPageOrder = NormalizeStringList(businessManagerPageOrder);
            businessManagerHiddenPages = NormalizeStringList(businessManagerHiddenPages);
        }
        //规范化字符串列表，负责保证持久化的页面标识稳定且没有重复项。
        private static List<string> NormalizeStringList(List<string> values)
        {
            List<string> result = new List<string>();
            if (values == null)
                return result;

            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < values.Count; i++)
            {
                string value = StringEncodingUtility.SanitizeUtf16(values[i]);
                if (string.IsNullOrWhiteSpace(value) || !seen.Add(value))
                    continue;

                result.Add(value);
            }

            return result;
        }
        //规范化通用 LLM 设置文本，负责旧存档缺失字段时补齐安全默认值。
        private void NormalizeLlmSettingsText()
        {
            if (llmOpenAiBaseUrl == null) llmOpenAiBaseUrl = "https://api.openai.com/v1";
            if (llmOpenAiApiKey == null) llmOpenAiApiKey = "";
            if (llmOpenAiModel == null) llmOpenAiModel = "gpt-4o-mini";
            if (llmAnthropicApiKey == null) llmAnthropicApiKey = "";
            if (llmAnthropicModel == null) llmAnthropicModel = "claude-3-5-haiku-latest";
            SanitizeLlmSettingsText();
        }
        //清理通用 LLM 设置里的非法 UTF-16 字符，负责避免 HTTP、JSON 和日志路径遇到孤立代理字符。
        public void SanitizeLlmSettingsText()
        {
            llmOpenAiBaseUrl = StringEncodingUtility.SanitizeUtf16(llmOpenAiBaseUrl);
            llmOpenAiApiKey = StringEncodingUtility.SanitizeUtf16(llmOpenAiApiKey);
            llmOpenAiModel = StringEncodingUtility.SanitizeUtf16(llmOpenAiModel);
            llmAnthropicApiKey = StringEncodingUtility.SanitizeUtf16(llmAnthropicApiKey);
            llmAnthropicModel = StringEncodingUtility.SanitizeUtf16(llmAnthropicModel);
        }
        //从旧评价 AI 连接字段迁移通用 LLM 配置，负责让旧设置无需重新填写密钥。
        private void MigrateLegacyReviewAiConnectionSettings()
        {
            bool hasNewCredential = !string.IsNullOrWhiteSpace(llmOpenAiApiKey) || !string.IsNullOrWhiteSpace(llmAnthropicApiKey);
            bool hasLegacyOpenAi = !string.IsNullOrWhiteSpace(openAiApiKey) || !string.IsNullOrWhiteSpace(openAiModel) || !string.IsNullOrWhiteSpace(openAiBaseUrl);
            bool hasLegacyAnthropic = !string.IsNullOrWhiteSpace(anthropicApiKey) || !string.IsNullOrWhiteSpace(anthropicModel);
            if (hasNewCredential || (!hasLegacyOpenAi && !hasLegacyAnthropic))
                return;

            llmEnabled = reviewAiEnabled;
            llmProvider = reviewProvider == CustomerReviewProvider.Anthropic ? SimLlmProvider.Anthropic : SimLlmProvider.OpenAICompatible;
            llmOpenAiBaseUrl = openAiBaseUrl;
            llmOpenAiApiKey = openAiApiKey;
            llmOpenAiModel = openAiModel;
            llmAnthropicApiKey = anthropicApiKey;
            llmAnthropicModel = anthropicModel;
            SanitizeLlmSettingsText();
        }
        //将通用 LLM 连接字段同步给旧评价字段，负责兼容仍读取旧字段的调试和存档路径。
        public void SyncLegacyReviewAiConnectionFields()
        {
            reviewProvider = llmProvider == SimLlmProvider.Anthropic ? CustomerReviewProvider.Anthropic : CustomerReviewProvider.OpenAICompatible;
            openAiBaseUrl = llmOpenAiBaseUrl;
            openAiApiKey = llmOpenAiApiKey;
            openAiModel = llmOpenAiModel;
            anthropicApiKey = llmAnthropicApiKey;
            anthropicModel = llmAnthropicModel;
        }
        //规范化 AI 点评设置文本，负责旧存档缺失字段时补齐安全默认值。
        private void NormalizeReviewSettingsText()
        {
            if (openAiBaseUrl == null) openAiBaseUrl = "https://api.openai.com/v1";
            if (openAiApiKey == null) openAiApiKey = "";
            if (openAiModel == null) openAiModel = "gpt-4o-mini";
            if (anthropicApiKey == null) anthropicApiKey = "";
            if (anthropicModel == null) anthropicModel = "claude-3-5-haiku-latest";
            if (string.IsNullOrEmpty(reviewRootPrompt)) reviewRootPrompt = CustomerReviewPromptDefaults.DefaultRootPrompt;
            if (string.IsNullOrEmpty(reviewSystemPrompt)) reviewSystemPrompt = CustomerReviewPromptDefaults.DefaultSystemPrompt;
            if (string.IsNullOrEmpty(reviewUserPrompt)) reviewUserPrompt = CustomerReviewPromptDefaults.DefaultUserPrompt;
            if (reviewNicknamePrefixes == null) reviewNicknamePrefixes = CustomerReviewPromptDefaults.DefaultNicknamePrefixes;
            if (reviewNicknameSuffixes == null) reviewNicknameSuffixes = CustomerReviewPromptDefaults.DefaultNicknameSuffixes;
            if (reviewToneWords == null) reviewToneWords = CustomerReviewPromptDefaults.DefaultToneWords;
            if (reviewPositiveWords == null) reviewPositiveWords = CustomerReviewPromptDefaults.DefaultPositiveWords;
            if (reviewNegativeWords == null) reviewNegativeWords = CustomerReviewPromptDefaults.DefaultNegativeWords;
            if (reviewBannedWords == null) reviewBannedWords = CustomerReviewPromptDefaults.DefaultBannedWords;
            if (reviewPromptInputFormat != CustomerReviewPromptInjector.PromptInputFormatPlain && reviewPromptInputFormat != CustomerReviewPromptInjector.PromptInputFormatXml) reviewPromptInputFormat = CustomerReviewPromptInjector.PromptInputFormatXml;
            if (reviewPromptEnabledNodeIds == null) reviewPromptEnabledNodeIds = "";
            if (reviewPromptNodeOrder == null) reviewPromptNodeOrder = "";
            if (reviewPromptCustomNodes == null) reviewPromptCustomNodes = "";
            SanitizeReviewSettingsText();
            UpgradeLegacyReviewForumDefaults();
            UpgradeLegacyReviewPromptDefaults();
        }
        //清理 AI 点评设置里的非法 UTF-16 字符，负责避免 HTTP、JSON 和日志路径遇到孤立代理字符。
        public void SanitizeReviewSettingsText()
        {
            debugForcedCustomerKindId = StringEncodingUtility.SanitizeUtf16(debugForcedCustomerKindId);
            SanitizeLlmSettingsText();
            openAiBaseUrl = StringEncodingUtility.SanitizeUtf16(openAiBaseUrl);
            openAiApiKey = StringEncodingUtility.SanitizeUtf16(openAiApiKey);
            openAiModel = StringEncodingUtility.SanitizeUtf16(openAiModel);
            anthropicApiKey = StringEncodingUtility.SanitizeUtf16(anthropicApiKey);
            anthropicModel = StringEncodingUtility.SanitizeUtf16(anthropicModel);
            reviewRootPrompt = StringEncodingUtility.SanitizeUtf16(reviewRootPrompt);
            reviewSystemPrompt = StringEncodingUtility.SanitizeUtf16(reviewSystemPrompt);
            reviewUserPrompt = StringEncodingUtility.SanitizeUtf16(reviewUserPrompt);
            reviewNicknamePrefixes = StringEncodingUtility.SanitizeUtf16(reviewNicknamePrefixes);
            reviewNicknameSuffixes = StringEncodingUtility.SanitizeUtf16(reviewNicknameSuffixes);
            reviewToneWords = StringEncodingUtility.SanitizeUtf16(reviewToneWords);
            reviewPositiveWords = StringEncodingUtility.SanitizeUtf16(reviewPositiveWords);
            reviewNegativeWords = StringEncodingUtility.SanitizeUtf16(reviewNegativeWords);
            reviewBannedWords = StringEncodingUtility.SanitizeUtf16(reviewBannedWords);
            reviewPromptInputFormat = StringEncodingUtility.SanitizeUtf16(reviewPromptInputFormat);
            reviewPromptEnabledNodeIds = StringEncodingUtility.SanitizeUtf16(reviewPromptEnabledNodeIds);
            reviewPromptNodeOrder = StringEncodingUtility.SanitizeUtf16(reviewPromptNodeOrder);
            reviewPromptCustomNodes = StringEncodingUtility.SanitizeUtf16(reviewPromptCustomNodes);
        }
        //将旧版论坛互动默认概率升级为更活跃的默认值。
        private void UpgradeLegacyReviewForumDefaults()
        {
            if (Mathf.Approximately(reviewForumReactionChance, 0.60f) || Mathf.Approximately(reviewForumReactionChance, 0.85f)) reviewForumReactionChance = 0.95f;
            if (Mathf.Approximately(reviewForumReplyChance, 0.35f) || Mathf.Approximately(reviewForumReplyChance, 0.65f)) reviewForumReplyChance = 0.75f;
        }
        //将未手动改动过的旧默认提示词升级为更口语、多样的默认文本。
        private void UpgradeLegacyReviewPromptDefaults()
        {
            if (reviewSystemPrompt == CustomerReviewPromptDefaults.LegacySystemPrompt) reviewSystemPrompt = CustomerReviewPromptDefaults.DefaultSystemPrompt;
            if (reviewUserPrompt == CustomerReviewPromptDefaults.LegacyUserPrompt) reviewUserPrompt = CustomerReviewPromptDefaults.DefaultUserPrompt;
            if (reviewUserPrompt == CustomerReviewPromptDefaults.LegacyAggressiveUserPrompt) reviewUserPrompt = CustomerReviewPromptDefaults.DefaultUserPrompt;
            if (reviewUserPrompt == CustomerReviewPromptDefaults.LegacyAggressiveUserPromptWithBackstory) reviewUserPrompt = CustomerReviewPromptDefaults.DefaultUserPrompt;
            if (reviewUserPrompt == CustomerReviewPromptDefaults.LegacyReviewCoupledNicknamePrompt) reviewUserPrompt = CustomerReviewPromptDefaults.DefaultUserPrompt;
            if (reviewUserPrompt == CustomerReviewPromptDefaults.LegacyReceiptLikeUserPrompt) reviewUserPrompt = CustomerReviewPromptDefaults.DefaultUserPrompt;
            if (reviewUserPrompt == CustomerReviewPromptDefaults.LegacyNaturalVoiceUserPrompt) reviewUserPrompt = CustomerReviewPromptDefaults.DefaultUserPrompt;
            if (reviewSystemPrompt == CustomerReviewPromptDefaults.LegacyVerboseSystemPrompt) reviewSystemPrompt = CustomerReviewPromptDefaults.DefaultSystemPrompt;
            if (reviewUserPrompt == CustomerReviewPromptDefaults.LegacyVerboseUserPrompt) reviewUserPrompt = CustomerReviewPromptDefaults.DefaultUserPrompt;
            if (reviewNicknamePrefixes == CustomerReviewPromptDefaults.LegacyNicknamePrefixes) reviewNicknamePrefixes = CustomerReviewPromptDefaults.DefaultNicknamePrefixes;
            if (reviewNicknameSuffixes == CustomerReviewPromptDefaults.LegacyNicknameSuffixes) reviewNicknameSuffixes = CustomerReviewPromptDefaults.DefaultNicknameSuffixes;
            if (reviewNicknamePrefixes == CustomerReviewPromptDefaults.LegacyTemplateNicknamePrefixes) reviewNicknamePrefixes = CustomerReviewPromptDefaults.DefaultNicknamePrefixes;
            if (reviewNicknameSuffixes == CustomerReviewPromptDefaults.LegacyTemplateNicknameSuffixes) reviewNicknameSuffixes = CustomerReviewPromptDefaults.DefaultNicknameSuffixes;
            if (reviewToneWords == CustomerReviewPromptDefaults.LegacyToneWords) reviewToneWords = CustomerReviewPromptDefaults.DefaultToneWords;
            if (reviewPositiveWords == CustomerReviewPromptDefaults.LegacyPositiveWords) reviewPositiveWords = CustomerReviewPromptDefaults.DefaultPositiveWords;
            if (reviewNegativeWords == CustomerReviewPromptDefaults.LegacyNegativeWords) reviewNegativeWords = CustomerReviewPromptDefaults.DefaultNegativeWords;
            if (reviewBannedWords == CustomerReviewPromptDefaults.LegacyBannedWords) reviewBannedWords = CustomerReviewPromptDefaults.DefaultBannedWords;
        }
        //判断当前通用 LLM 配置是否具备发起请求的必要字段。
        public bool HasValidLlmConfig()
        {
            if (!llmEnabled) return false;
            return HasLlmConnectionFields();
        }
        //判断当前通用 LLM 供应商的连接字段是否齐全，负责让测试按钮不依赖功能启用开关。
        public bool HasLlmConnectionFields()
        {
            if (llmProvider == SimLlmProvider.Anthropic)
                return !string.IsNullOrEmpty(llmAnthropicApiKey) && !string.IsNullOrEmpty(llmAnthropicModel);

            return !string.IsNullOrEmpty(llmOpenAiBaseUrl)
                && !string.IsNullOrEmpty(llmOpenAiApiKey)
                && !string.IsNullOrEmpty(llmOpenAiModel);
        }
        //判断当前 AI 点评配置是否具备发起请求的必要字段。
        public bool HasValidReviewAiConfig()
        {
            if (!reviewAiEnabled) return false;
            return HasValidLlmConfig();
        }
        //判断当前供应商的连接字段是否齐全，负责让测试按钮不依赖功能启用开关。
        public bool HasReviewAiConnectionFields()
        {
            return HasLlmConnectionFields();
        }
    }
    //RimWorld 模组入口，负责初始化 Harmony、读取设置并绘制模组设置页。
    public class SimManagementLibMod : Mod
    {
        private const float SettingsScrollBottomPadding = 24f;
        public static SimManagementLibSettings Settings { get; private set; } = new SimManagementLibSettings();
        public static ModContentPack ActiveContentPack { get; private set; }
        private Vector2 settingsScrollPosition;
        private float settingsViewHeight = 700f;
        private string raidThresholdBuffer;
        //初始化模组设置实例，负责保存内容包引用并读取玩家配置。
        public SimManagementLibMod(ModContentPack content) : base(content)
        {
            ActiveContentPack = content;
            Settings = GetSettings<SimManagementLibSettings>();
        }
        //返回模组设置页名称，负责让 RimWorld 在设置列表中显示本模组入口。
        public override string SettingsCategory()
        {
            return SimTranslation.T("RSMF.Settings.Category");
        }
        //绘制模组设置页面，负责提供顾客、财务、评价和注册面板入口。
        public override void DoSettingsWindowContents(Rect inRect)
        {
            if (Settings == null)
                Settings = new SimManagementLibSettings();

            Rect outRect = inRect.ContractedBy(2f);
            Rect viewRect = new Rect(0f, 0f, outRect.width - 18f, Mathf.Max(settingsViewHeight, outRect.height));
            Widgets.BeginScrollView(outRect, ref settingsScrollPosition, viewRect);

            Listing_Standard list = new Listing_Standard();
            list.maxOneColumn = true;
            list.Begin(viewRect);

            list.Label(SimTranslation.T("RSMF.Settings.CustomerSystem"));
            list.CheckboxLabeled(SimTranslation.T("RSMF.Settings.ShowCustomerArrivalMessage"), ref Settings.showCustomerArrivalMessage, SimTranslation.T("RSMF.Settings.ShowCustomerArrivalMessageTip"));
            list.CheckboxLabeled(SimTranslation.T("RSMF.Settings.ShowCustomerInspectDetails"), ref Settings.showCustomerInspectDetails, SimTranslation.T("RSMF.Settings.ShowCustomerInspectDetailsTip"));
            string operatingAlertLabel = SimTranslation.T("RSMF.Settings.ShowShopOperatingAlerts");
            list.CheckboxLabeled(operatingAlertLabel, ref Settings.showShopOperatingAlerts,
                SimTranslation.T("RSMF.Settings.ShowShopOperatingAlertsTip"),
                Mathf.Max(Text.LineHeight, Text.CalcHeight(operatingAlertLabel, viewRect.width - 30f)));
            bool oldShowExtensionRecommendationPage = Settings.showExtensionRecommendationPage;
            list.CheckboxLabeled(SimTranslation.T("RSMF.Settings.ShowExtensionRecommendationPage"), ref Settings.showExtensionRecommendationPage, SimTranslation.T("RSMF.Settings.ShowExtensionRecommendationPageTip"));
            if (oldShowExtensionRecommendationPage != Settings.showExtensionRecommendationPage)
                Api.SimShopUiApi.RequestRefresh();
            list.Label(SimTranslation.T("RSMF.Settings.CustomerArrivalCheckInterval", Settings.customerArrivalCheckIntervalTicks.Named("ticks")));
            Settings.customerArrivalCheckIntervalTicks = (int)list.Slider(Settings.customerArrivalCheckIntervalTicks, 120f, 5000f);
            DrawLargeRaidThresholdControl(list, viewRect.width);
            DrawDebugForcedCustomerKindSelector(list);

            list.GapLine();
            list.Label(SimTranslation.T("RSMF.Settings.FinanceAndLogs"));
            list.Label(SimTranslation.T("RSMF.Settings.MaxFinanceBillRecords", Settings.maxFinanceBillRecords.Named("count")));
            Settings.maxFinanceBillRecords = (int)list.Slider(Settings.maxFinanceBillRecords, 200f, 50000f);
            list.Label(SimTranslation.T("RSMF.Settings.FinanceLogPageSize", Settings.financeLogPageSize.Named("count")));
            Settings.financeLogPageSize = (int)list.Slider(Settings.financeLogPageSize, 10f, 200f);
            list.CheckboxLabeled(SimTranslation.T("RSMF.Settings.JourneyLog.Enable"), ref Settings.enableJourneyDebugLog, SimTranslation.T("RSMF.Settings.JourneyLog.Location"));
            list.CheckboxLabeled(SimTranslation.T("RSMF.Settings.JourneyLog.Mirror"), ref Settings.mirrorJourneyDebugLogToGameLog, SimTranslation.T("RSMF.Settings.JourneyLog.MirrorTip"));
            list.Label(SimTranslation.T("RSMF.Settings.JourneyLog.MaxSize", (Settings.journeyDebugLogMaxBytes / 1024).Named("size")));
            Settings.journeyDebugLogMaxBytes = (int)list.Slider(Settings.journeyDebugLogMaxBytes, 262144f, 16777216f);
            Rect clearJourneyLogRect = list.GetRect(32f);
            if (Widgets.ButtonText(clearJourneyLogRect, SimTranslation.T("RSMF.Settings.JourneyLog.Clear")))
                SimDebugLogger.ClearJourneyLog();

            list.GapLine();
            list.Label(SimTranslation.T("RSMF.Settings.CustomerReviews"));
            bool reviewsWereEnabled = Settings.reviewAiEnabled;
            list.CheckboxLabeled(SimTranslation.T("RSMF.Settings.EnableCustomerReviews"), ref Settings.reviewAiEnabled, SimTranslation.T("RSMF.Settings.EnableCustomerReviewsTip"));
            if (reviewsWereEnabled != Settings.reviewAiEnabled)
                Api.SimShopUiApi.RequestRefresh();
            string reviewState = Settings.HasValidLlmConfig() ? SimTranslation.T("RSMF.Settings.ReviewStateValid") : SimTranslation.T("RSMF.Settings.ReviewStateInvalid");
            list.Label(SimTranslation.T(
                "RSMF.Settings.ReviewStatusLine",
                reviewState.Named("state"),
                (Settings.reviewSampleRate * 100f).ToString("F0").Named("sampleRate"),
                Settings.reviewRequestsPerMinute.Named("rpm"),
                Settings.reviewRequestTimeoutSeconds.Named("timeout"),
                Settings.reviewConversationContextMaxChars.Named("chars")));
            Rect reviewSettingsRect = list.GetRect(40f);
            if (Widgets.ButtonText(reviewSettingsRect, SimTranslation.T("RSMF.Settings.OpenCustomerReviewSettings")))
                Find.WindowStack.Add(new Dialog_CustomerReviewAiSettings());

            list.GapLine();
            Rect customGoodsButtonRect = list.GetRect(40f);
            if (Widgets.ButtonText(customGoodsButtonRect, SimTranslation.T("RSMF.Settings.OpenCustomGoodsRegistry")))
                Find.WindowStack.Add(new Dialog_CustomGoodsRegistry());

            Rect customCustomerButtonRect = list.GetRect(40f);
            if (Widgets.ButtonText(customCustomerButtonRect, SimTranslation.T("RSMF.Settings.OpenCustomCustomerRegistry")))
                Find.WindowStack.Add(new Dialog_CustomCustomerRegistry());

            Rect resetRect = list.GetRect(36f);
            if (Widgets.ButtonText(resetRect, SimTranslation.T("RSMF.Settings.ResetDefaults")))
            {
                Settings.showCustomerArrivalMessage = true;
                Settings.showCustomerInspectDetails = true;
                Settings.showShopOperatingAlerts = true;
                Settings.customerArrivalCheckIntervalTicks = 500;
                Settings.largeRaidCombatPowerThreshold = CustomerSafetyUtility.DefaultLargeRaidCombatPowerThreshold;
                raidThresholdBuffer = Settings.largeRaidCombatPowerThreshold.ToString();
                CustomerSafetyUtility.ClearRaidCache();
                Settings.maxFinanceBillRecords = 2000;
                Settings.financeLogPageSize = 30;
                Settings.enableJourneyDebugLog = false;
                Settings.mirrorJourneyDebugLogToGameLog = false;
                Settings.journeyDebugLogMaxBytes = 4194304;
                Settings.debugForcedCustomerKindId = "";
                Settings.showExtensionRecommendationPage = true;
                Api.SimShopUiApi.RequestRefresh();
            }

            list.End();
            settingsViewHeight = Mathf.Max(outRect.height, list.CurHeight + SettingsScrollBottomPadding);
            Widgets.EndScrollView();
            Settings.Write();
        }
        //绘制大型袭击停客战斗力阈值滑块与输入框，支持精确填写或设为零关闭拦截。
        private void DrawLargeRaidThresholdControl(Listing_Standard list, float width)
        {
            int previous = Settings.largeRaidCombatPowerThreshold;
            string label = previous > 0
                ? SimTranslation.T("RSMF.Settings.LargeRaidThreshold", previous.Named("points"))
                : SimTranslation.T("RSMF.Settings.LargeRaidThresholdDisabled");
            list.Label(label);

            float rowHeight = Mathf.Max(28f, Text.LineHeightOf(GameFont.Small) + 6f);
            Rect row = list.GetRect(rowHeight);
            float inputWidth = Mathf.Min(110f, row.width * 0.28f);
            Rect sliderRect = new Rect(row.x, row.y + (row.height - 22f) * 0.5f, Mathf.Max(80f, row.width - inputWidth - 12f), 22f);
            Rect inputRect = new Rect(row.xMax - inputWidth, row.y, inputWidth, row.height);

            float sliderValue = Mathf.Clamp(Settings.largeRaidCombatPowerThreshold, 0, 20000);
            float newSliderValue = Widgets.HorizontalSlider(sliderRect, sliderValue, 0f, 20000f, true);
            int snappedSlider = Mathf.RoundToInt(newSliderValue / 100f) * 100;
            if (Mathf.Abs(newSliderValue - sliderValue) > 0.5f && snappedSlider != Settings.largeRaidCombatPowerThreshold)
            {
                Settings.largeRaidCombatPowerThreshold = snappedSlider;
                raidThresholdBuffer = snappedSlider.ToString();
            }

            if (raidThresholdBuffer == null)
                raidThresholdBuffer = Settings.largeRaidCombatPowerThreshold.ToString();
            int edited = Settings.largeRaidCombatPowerThreshold;
            Widgets.TextFieldNumeric(inputRect, ref edited, ref raidThresholdBuffer, 0, 100000);
            Settings.largeRaidCombatPowerThreshold = Mathf.Clamp(edited, 0, 100000);

            if (Settings.largeRaidCombatPowerThreshold != previous)
                CustomerSafetyUtility.ClearRaidCache();

            GameFont oldFont = Text.Font;
            Color oldColor = GUI.color;
            try
            {
                Text.Font = GameFont.Tiny;
                GUI.color = new Color(0.72f, 0.76f, 0.82f, 1f);
                string tip = SimTranslation.T("RSMF.Settings.LargeRaidThresholdTip");
                float tipHeight = Mathf.Max(Text.LineHeightOf(GameFont.Tiny), Text.CalcHeight(tip, Mathf.Max(1f, width)));
                Widgets.Label(list.GetRect(tipHeight), tip);
            }
            finally
            {
                GUI.color = oldColor;
                Text.Font = oldFont;
            }
            list.Gap(4f);
        }

        //绘制用于测试刷客的强制顾客组选择控件。
        private static void DrawDebugForcedCustomerKindSelector(Listing_Standard list)
        {
            CustomerCatalog.EnsureInitialized();
            IReadOnlyCollection<RuntimeCustomerKind> kinds = CustomerCatalog.Kinds ?? new List<RuntimeCustomerKind>();
            RuntimeCustomerKind selected = string.IsNullOrEmpty(Settings.debugForcedCustomerKindId)
                ? null
                : CustomerCatalog.GetKind(Settings.debugForcedCustomerKindId);
            string label = selected != null
                ? $"{selected.label} / {selected.kindId}"
                : (string.IsNullOrEmpty(Settings.debugForcedCustomerKindId)
                    ? SimTranslation.T("RSMF.Common.Off")
                    : SimTranslation.T("RSMF.Settings.InvalidForcedCustomerKind", Settings.debugForcedCustomerKindId.Named("kindId")));

            Rect rect = list.GetRect(34f);
            if (Widgets.ButtonText(rect, SimTranslation.T("RSMF.Settings.DebugForcedCustomerKind", label.Truncate(rect.width - 170f).Named("label"))))
            {
                List<FloatMenuOption> options = new List<FloatMenuOption>
                {
                    new FloatMenuOption(SimTranslation.T("RSMF.Common.Off"), () => Settings.debugForcedCustomerKindId = "")
                };

                foreach (RuntimeCustomerKind kind in kinds
                    .Where(k => k != null)
                    .OrderBy(k => k.sourceDef != null ? 0 : 1)
                    .ThenBy(k => k.label))
                {
                    string optionLabel = $"{kind.label} / {kind.kindId}";
                    options.Add(new FloatMenuOption(optionLabel, () => Settings.debugForcedCustomerKindId = kind.kindId));
                }

                Find.WindowStack.Add(new FloatMenu(options));
            }

            Text.Font = GameFont.Tiny;
            GUI.color = new Color(0.72f, 0.76f, 0.82f, 1f);
            list.Label(SimTranslation.T("RSMF.Settings.DebugForcedCustomerKindTip"));
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
        }
    }

    //在游戏加载时安装框架补丁并注册区划指令。
    [StaticConstructorOnStartup]
    public static class SimManagementLibBootstrap
    {
        //初始化框架补丁和快捷指令注册，负责在 Def 加载后接入必要的运行时入口。
        static SimManagementLibBootstrap()
        {
            Harmony harmony = new Harmony("com.Chezhou.simmanagementlib");
            harmony.PatchAll(typeof(SimManagementLibBootstrap).Assembly);
            EnsureShopDesignatorRegistered();
        }
        //将商店区和快捷商品注册指令接入原版区划分类，负责兼容只打开原版区划页的玩家操作路径。
        private static void EnsureShopDesignatorRegistered()
        {
            DesignationCategoryDef zoneCategory = DefDatabase<DesignationCategoryDef>.GetNamedSilentFail("Zone");
            if (zoneCategory == null)
                return;

            if (zoneCategory.specialDesignatorClasses == null)
                zoneCategory.specialDesignatorClasses = new List<Type>();

            Type shopDesignatorType = typeof(Designator_ZoneAdd_Shop);
            if (!zoneCategory.specialDesignatorClasses.Contains(shopDesignatorType))
                zoneCategory.specialDesignatorClasses.Add(shopDesignatorType);

            Type quickRegisterDesignatorType = typeof(Designator_RegisterGoodsFromSelection);
            if (zoneCategory.specialDesignatorClasses.Contains(quickRegisterDesignatorType))
                return;

            int shopIndex = zoneCategory.specialDesignatorClasses.IndexOf(shopDesignatorType);
            if (shopIndex >= 0 && shopIndex < zoneCategory.specialDesignatorClasses.Count - 1)
                zoneCategory.specialDesignatorClasses.Insert(shopIndex + 1, quickRegisterDesignatorType);
            else
                zoneCategory.specialDesignatorClasses.Add(quickRegisterDesignatorType);
        }
    }
}
