using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using DTMAPI.Abstractions;
using DolocTown;
using DolocTown.Config.Global;
using DolocTown.Config.Item;
using HarmonyLib;

namespace Local.MonsterDropTuner
{
    /// <summary>
    /// 本地 Mod 配置：DTMAPI/config/Local.MonsterDropTuner.json
    /// 所有物品 ID 均为游戏内 itemName（例如物品配置表里的 item id 字符串）。
    /// </summary>
    public sealed class TunerConfig
    {
        public bool Enabled = true;

        /// <summary>屏蔽"多洛可优化"的采集工具倍率在敌人掉落上的串扰。</summary>
        public bool SuppressToolMultiplierOnMonsterDrop = true;

        /// <summary>敌人掉落全局倍率。默认 10.0 = 敌人掉落 10 倍。</summary>
        public double GlobalMultiplier = 10.0;

        /// <summary>是否将全局倍率与单物品倍率相乘（false 时单物品倍率覆盖全局倍率）。</summary>
        public bool StackGlobalWithItem = false;

        /// <summary>按物品 ID 单独设置敌人掉落倍率。</summary>
        public Dictionary<string, double> ItemMultipliers = new Dictionary<string, double>();

        /// <summary>按物品 ID 调整敌人掉落表权重（2.0 = 权重翻倍，0.0 = 不再随机掉出）。</summary>
        public Dictionary<string, double> WeightMultipliers = new Dictionary<string, double>();

        /// <summary>按物品 ID 直接覆盖敌人掉落表权重（优先于 WeightMultipliers）。</summary>
        public Dictionary<string, double> WeightOverrides = new Dictionary<string, double>();

        public bool DebugLog = false;
    }

    internal sealed class ScopeState
    {
        public bool Active;
        public float SavedLastToolAt;
        public string SavedLastToolId;
        public readonly List<WeightBackup> Weights = new List<WeightBackup>();
    }

    internal struct WeightBackup
    {
        public SpawnData Data;
        public float OriginalWeight;
    }

    public sealed class ModEntry : DtmMod
    {
        internal const string HarmonyId = "Local.MonsterDropTuner";
        internal const string Version = "1.0.0";

        internal static TunerConfig Config = new TunerConfig();
        internal static new IMonitor Monitor;

        [ThreadStatic]
        internal static int s_inMonsterDrop;

        internal static PropertyInfo s_spawnWeightProp;
        internal static FieldInfo s_dshLastToolAt;
        internal static FieldInfo s_dshLastToolId;
        internal static bool s_dshResolved;

        public override void Entry(IDtmHelper helper)
        {
            Monitor = helper?.Monitor;
            try
            {
                Config = helper.ReadConfig<TunerConfig>() ?? new TunerConfig();
            }
            catch (Exception ex)
            {
                Monitor?.LogException(ex, "[Local.MonsterDropTuner] 读取配置失败，使用默认值");
                Config = new TunerConfig();
            }
            Normalize();

            try
            {
                helper.WriteConfig(Config);
            }
            catch (Exception ex)
            {
                Monitor?.LogException(ex, "[Local.MonsterDropTuner] 写回配置文件失败");
            }

            int ok = 0;
            int fail = 0;
            try
            {
                Harmony harmony = new Harmony(HarmonyId);
                foreach (Type type in typeof(ModEntry).Assembly.GetTypes())
                {
                    if (type.GetCustomAttributes(typeof(HarmonyPatch), true).Length == 0)
                    {
                        continue;
                    }
                    try
                    {
                        harmony.CreateClassProcessor(type).Patch();
                        ok++;
                    }
                    catch (Exception ex)
                    {
                        fail++;
                        Monitor?.LogException(ex, "[Local.MonsterDropTuner] 补丁失败: " + type.Name);
                    }
                }
            }
            catch (Exception ex)
            {
                Monitor?.LogException(ex, "[Local.MonsterDropTuner] 初始化 Harmony 失败");
            }

            RegisterConfigMenu(helper);

            Monitor?.Log(string.Format(
                "[Local.MonsterDropTuner] 已加载 v{0}：补丁 {1} 成功 / {2} 失败；敌人全局倍率={3}，屏蔽工具串扰={4}，单物品倍率={5}，权重乘数={6}，权重覆盖={7}。",
                Version, ok, fail, Config.GlobalMultiplier, Config.SuppressToolMultiplierOnMonsterDrop,
                Config.ItemMultipliers.Count, Config.WeightMultipliers.Count, Config.WeightOverrides.Count));
        }

        private static void RegisterConfigMenu(IDtmHelper helper)
        {
            try
            {
                IDtmConfigMenuApi menu = helper.ModRegistry.GetApi<IDtmConfigMenuApi>("DTMAPI.ModConfigMenu");
                if (menu == null)
                {
                    Monitor?.Log("[Local.MonsterDropTuner] 配置菜单 API 不可用，跳过 F8 配置页注册。");
                    return;
                }
                menu.Register(helper.ModManifest, delegate
                {
                    Config = new TunerConfig();
                    helper.WriteConfig(Config);
                }, delegate
                {
                    helper.WriteConfig(Config);
                }, false);
                menu.SetDisplayName(helper.ModManifest, () => "敌人掉落调节器");
                menu.AddSectionTitle(helper.ModManifest, () => "敌人掉落");
                menu.AddBoolOption(helper.ModManifest, () => "启用", () => "总开关。",
                    () => Config.Enabled, delegate(bool v) { Config.Enabled = v; helper.WriteConfig(Config); });
                menu.AddNumberOption(helper.ModManifest, () => "敌人掉落倍率", () => "击败敌人时的掉落数量倍率，默认 10 倍。",
                    () => Config.GlobalMultiplier, delegate(double v) { Config.GlobalMultiplier = v; helper.WriteConfig(Config); },
                    0.0, 100.0, 0.5);
                menu.AddBoolOption(helper.ModManifest, () => "屏蔽采集工具倍率串扰", () => "阻止多洛可优化的采集工具倍率作用于敌人掉落。",
                    () => Config.SuppressToolMultiplierOnMonsterDrop, delegate(bool v) { Config.SuppressToolMultiplierOnMonsterDrop = v; helper.WriteConfig(Config); });
                menu.AddBoolOption(helper.ModManifest, () => "调试日志", () => "在日志中输出每次敌人掉落的物品与倍率，便于确定物品 ID。",
                    () => Config.DebugLog, delegate(bool v) { Config.DebugLog = v; helper.WriteConfig(Config); });
            }
            catch (Exception ex)
            {
                Monitor?.LogException(ex, "[Local.MonsterDropTuner] 注册 F8 配置页失败");
            }
        }

        internal static void Normalize()
        {
            if (Config.ItemMultipliers == null) Config.ItemMultipliers = new Dictionary<string, double>();
            if (Config.WeightMultipliers == null) Config.WeightMultipliers = new Dictionary<string, double>();
            if (Config.WeightOverrides == null) Config.WeightOverrides = new Dictionary<string, double>();
            if (Config.GlobalMultiplier < 0) Config.GlobalMultiplier = 0;
            Config.ItemMultipliers = CopyIgnoreCase(Config.ItemMultipliers);
            Config.WeightMultipliers = CopyIgnoreCase(Config.WeightMultipliers);
            Config.WeightOverrides = CopyIgnoreCase(Config.WeightOverrides);
        }

        private static Dictionary<string, double> CopyIgnoreCase(Dictionary<string, double> src)
        {
            Dictionary<string, double> dst = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, double> kv in src)
            {
                if (!string.IsNullOrWhiteSpace(kv.Key) && kv.Value >= 0)
                {
                    dst[kv.Key.Trim()] = kv.Value;
                }
            }
            return dst;
        }

        private static void ResolveDshToolContext()
        {
            if (s_dshResolved) return;
            s_dshResolved = true;
            try
            {
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type type = null;
                    try { type = asm.GetType("DolocTools.Patches.ToolContext", false); } catch { }
                    if (type == null) continue;
                    const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                    s_dshLastToolAt = type.GetField("LastToolAt", flags);
                    s_dshLastToolId = type.GetField("LastToolId", flags);
                    if (s_dshLastToolAt != null || s_dshLastToolId != null)
                    {
                        if (Config.DebugLog) Monitor?.Log("[Local.MonsterDropTuner] 已定位多洛可优化的 ToolContext 串扰字段。");
                        return;
                    }
                }
                Monitor?.Log("[Local.MonsterDropTuner] 未找到多洛可优化的 ToolContext；串扰屏蔽不可用，但敌人独立倍率仍生效。");
            }
            catch (Exception ex)
            {
                Monitor?.LogException(ex, "[Local.MonsterDropTuner] 定位 ToolContext 失败");
            }
        }

        internal static void SuppressDshToolContext(ScopeState state)
        {
            ResolveDshToolContext();
            if (s_dshLastToolAt != null)
            {
                state.SavedLastToolAt = (float)s_dshLastToolAt.GetValue(null);
                s_dshLastToolAt.SetValue(null, -999f);
            }
            if (s_dshLastToolId != null)
            {
                state.SavedLastToolId = (string)s_dshLastToolId.GetValue(null);
                s_dshLastToolId.SetValue(null, null);
            }
        }

        internal static void RestoreDshToolContext(ScopeState state)
        {
            if (s_dshLastToolAt != null) s_dshLastToolAt.SetValue(null, state.SavedLastToolAt);
            if (s_dshLastToolId != null) s_dshLastToolId.SetValue(null, state.SavedLastToolId);
        }

        internal static void ApplyWeightOverrides(ItemSpawnInfo lut, ScopeState state)
        {
            bool hasMul = Config.WeightMultipliers.Count > 0;
            bool hasOvr = Config.WeightOverrides.Count > 0;
            if ((!hasMul && !hasOvr) || lut?.SpawnDatas == null) return;
            if (s_spawnWeightProp == null)
            {
                s_spawnWeightProp = typeof(SpawnData).GetProperty(
                    "SpawnWeight", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            }
            if (s_spawnWeightProp == null)
            {
                Monitor?.Log("[Local.MonsterDropTuner] 无法反射 SpawnWeight，概率调整跳过。");
                return;
            }
            foreach (ItemSpawnData data in lut.SpawnDatas)
            {
                if (data == null || string.IsNullOrEmpty(data.ItemName)) continue;
                double target;
                if (hasOvr && Config.WeightOverrides.TryGetValue(data.ItemName, out double ovr))
                {
                    target = ovr;
                }
                else if (hasMul && Config.WeightMultipliers.TryGetValue(data.ItemName, out double mul))
                {
                    target = data.SpawnWeight * mul;
                }
                else
                {
                    continue;
                }
                if (target < 0) target = 0;
                if (Math.Abs(target - data.SpawnWeight) < 1e-6) continue;
                state.Weights.Add(new WeightBackup { Data = data, OriginalWeight = data.SpawnWeight });
                s_spawnWeightProp.SetValue(data, (float)target);
                if (Config.DebugLog)
                {
                    Monitor?.Log(string.Format("[Local.MonsterDropTuner] 权重 {0}: {1} -> {2}",
                        data.ItemName, data.SpawnWeight, target));
                }
            }
        }

        internal static void RestoreWeights(ScopeState state)
        {
            for (int i = state.Weights.Count - 1; i >= 0; i--)
            {
                WeightBackup backup = state.Weights[i];
                if (backup.Data != null && s_spawnWeightProp != null)
                {
                    s_spawnWeightProp.SetValue(backup.Data, backup.OriginalWeight);
                }
            }
            state.Weights.Clear();
        }
    }

    /// <summary>
    /// 敌人掉落专属入口：进入时屏蔽 DSH 工具倍率串扰并临时调整掉落权重，退出时恢复。
    /// </summary>
    [HarmonyPatch(typeof(GuaranteedManager), "SpawnMonsterDropItems", typeof(Monster))]
    internal static class MonsterDropScopePatch
    {
        private static void Prefix(Monster monster, out ScopeState __state)
        {
            __state = new ScopeState();
            if (!ModEntry.Config.Enabled || monster == null) return;
            __state.Active = true;
            ModEntry.s_inMonsterDrop++;
            try
            {
                if (ModEntry.Config.SuppressToolMultiplierOnMonsterDrop)
                {
                    ModEntry.SuppressDshToolContext(__state);
                }
                ItemSpawnEntry entry = monster.proto.DropSpawnEntry;
                if (entry != null)
                {
                    ModEntry.ApplyWeightOverrides(entry.SpawnLut_Ref, __state);
                }
            }
            catch (Exception ex)
            {
                ModEntry.Monitor?.LogException(ex, "[Local.MonsterDropTuner] 敌人掉落入口 Prefix 异常");
            }
        }

        private static void Postfix(ScopeState __state)
        {
            if (__state == null || !__state.Active) return;
            try
            {
                ModEntry.RestoreWeights(__state);
                if (ModEntry.Config.SuppressToolMultiplierOnMonsterDrop)
                {
                    ModEntry.RestoreDshToolContext(__state);
                }
            }
            catch (Exception ex)
            {
                ModEntry.Monitor?.LogException(ex, "[Local.MonsterDropTuner] 敌人掉落入口 Postfix 异常");
            }
            finally
            {
                ModEntry.s_inMonsterDrop--;
            }
        }
    }

    /// <summary>
    /// ItemSpawnInfo.SpawnItems(int,int,...) 是敌人掉落实际入口。
    /// 注意：不要同时 patch SpawnItems(int,...) 重载，因为 former 内部会调用 latter，会导致倍率被平方。
    /// </summary>
    [HarmonyPatch(typeof(ItemSpawnInfo), "SpawnItems", typeof(int), typeof(int), typeof(Func<ItemSpawnData, bool>), typeof(string))]
    internal static class MonsterDropMultiplierByRange
    {
        private static void Postfix(ref CountItem[] __result)
        {
            MonsterDropMultiplier.Apply(ref __result);
        }
    }

    internal static class MonsterDropMultiplier
    {
        internal static void Apply(ref CountItem[] result)
        {
            if (!ModEntry.Config.Enabled || ModEntry.s_inMonsterDrop <= 0) return;
            if (result == null || result.Length == 0) return;
            try
            {
                for (int i = 0; i < result.Length; i++)
                {
                    CountItem item = result[i];
                    if (string.IsNullOrEmpty(item.itemName) || item.itemCount <= 0) continue;
                    double mult = ModEntry.Config.GlobalMultiplier;
                    if (ModEntry.Config.ItemMultipliers.TryGetValue(item.itemName, out double specific))
                    {
                        mult = ModEntry.Config.StackGlobalWithItem ? mult * specific : specific;
                    }
                    if (Math.Abs(mult - 1.0) < 1e-9) continue;
                    int next = (int)Math.Round(item.itemCount * mult, MidpointRounding.AwayFromZero);
                    if (next < 0) next = 0;
                    if (ModEntry.Config.DebugLog)
                    {
                        ModEntry.Monitor?.Log(string.Format("[Local.MonsterDropTuner] 敌人掉落 {0}: {1} -> {2} (x{3})",
                            item.itemName, item.itemCount, next, mult));
                    }
                    item.itemCount = next;
                    result[i] = item;
                }
            }
            catch (Exception ex)
            {
                ModEntry.Monitor?.LogException(ex, "[Local.MonsterDropTuner] 应用敌人掉落倍率异常");
            }
        }
    }
}
