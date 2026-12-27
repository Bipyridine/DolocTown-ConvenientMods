using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using DTMAPI.Abstractions;
using DolocTown;
using HarmonyLib;
using UnityEngine;

namespace Local.ProcessingBatchTuner
{
    /// <summary>
    /// 配置文件：DTMAPI/config/Local.ProcessingBatchTuner.json
    /// 仅作用于「多洛可储物」加工扩展覆盖的 4 台设备，其它界面完全不受影响。
    /// </summary>
    public sealed class TunerConfig
    {
        public bool Enabled = true;

        /// <summary>Shift+左键 自定义放入/取出数量（1~999）。</summary>
        public int BatchPutCount = 10;

        /// <summary>是否把四档鼠标操作应用到所有 use_conversion_mode 设备（含植物分析仪等）。</summary>
        public bool ApplyToAllConversionDevices = true;

        /// <summary>是否把四档鼠标操作应用到垃圾分解机。</summary>
        public bool EnableGarbageShredder = true;

        /// <summary>多洛可储物并行加工的耗时倍率（默认 10，1 = 原版）。</summary>
        public int DshProcessingSpeed = 10;

        /// <summary>烹饪面板批量制作时并入共享储物假背包的所有页（而非仅当前页）。</summary>
        public bool IncludeAllSharedPages = true;

        /// <summary>启用 Shift+右键取一半 / 放一半。</summary>
        public bool EnableHalfOnShiftRightClick = true;

        /// <summary>启用背包侧 Shift+右键放一半。</summary>
        public bool EnableHalfOnBackpack = true;

        /// <summary>输出操作日志便于核对。</summary>
        public bool DebugLog = false;
    }

    public sealed class ModEntry : DtmMod
    {
        internal const string HarmonyId = "Local.ProcessingBatchTuner";
        internal const string Version = "1.2.1";

        internal static TunerConfig Config = new TunerConfig();
        internal static new IMonitor Monitor;

        /// <summary>标记本次交互已由本 Mod 处理，用于短路 DSH 的 SlotHandler.Handle。</summary>
        [ThreadStatic]
        internal static bool s_handled;

        private static readonly HashSet<string> TargetIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "large_brewing_barrel",
            "pickled_jar_big",
            "brewing_rack",
            "air_drying_box_big"
        };

        private static FieldInfo s_inBackpack;
        private static PropertyInfo s_container;
        private static PropertyInfo s_containerInventory;
        private static PropertyInfo s_backpackInventory;
        private static PropertyInfo s_currentInventory;
        private static PropertyInfo s_selectedItem;
        private static FieldInfo s_currentIndex;
        private static PropertyInfo s_maxCraftCount;

        private static FieldInfo s_dshPerSlotLimit;
        private static MethodInfo s_dshSlotHandle;
        private static MethodInfo s_dshReturnMaterial;
        private static MethodInfo s_dshStashMaterial;
        private static bool s_dshResolved;
        private static bool s_slotShortCircuitPatched;
        private static long s_lastTargetTraceTicks;

        public override void Entry(IDtmHelper helper)
        {
            Monitor = helper?.Monitor;
            try
            {
                Config = helper.ReadConfig<TunerConfig>() ?? new TunerConfig();
            }
            catch (Exception ex)
            {
                Monitor?.LogException(ex, "[Local.ProcessingBatchTuner] 读取配置失败，使用默认值");
                Config = new TunerConfig();
            }
            Normalize();
            try
            {
                helper.WriteConfig(Config);
            }
            catch (Exception ex)
            {
                Monitor?.LogException(ex, "[Local.ProcessingBatchTuner] 写回配置失败");
            }

            ResolveReflection();
            ResolveDsh();

            int ok = 0;
            int fail = 0;
            try
            {
                Harmony harmony = new Harmony(HarmonyId);
                foreach (Type type in typeof(ModEntry).Assembly.GetTypes())
                {
                    if (type.GetCustomAttributes(typeof(HarmonyPatch), true).Length == 0) continue;
                    try
                    {
                        harmony.CreateClassProcessor(type).Patch();
                        ok++;
                    }
                    catch (Exception ex)
                    {
                        fail++;
                        Monitor?.LogException(ex, "[Local.ProcessingBatchTuner] 补丁失败: " + type.Name);
                    }
                }

                // 动态定位 DSH 的 SlotHandler.Handle，存在则打短路补丁
                if (s_dshSlotHandle != null)
                {
                    try
                    {
                        MethodInfo prefix = typeof(SlotHandlerShortCircuit).GetMethod("Prefix", BindingFlags.Static | BindingFlags.NonPublic);
                        harmony.Patch(s_dshSlotHandle, prefix: new HarmonyMethod(prefix));
                        s_slotShortCircuitPatched = true;
                        ok++;
                    }
                    catch (Exception ex)
                    {
                        fail++;
                        Monitor?.LogException(ex, "[Local.ProcessingBatchTuner] SlotHandler 短路补丁失败");
                    }
                }

                // 方案 A：加速多洛可储物并行加工计时（UnitTime 直接返回 recipe.CostTime）
                MethodInfo unitTime = FindStaticMethod("DolocProcessing.Machines", "UnitTime", typeof(float), new Type[] { typeof(IRecipe) });
                if (unitTime != null)
                {
                    try
                    {
                        MethodInfo postfix = typeof(ModEntry).GetMethod("DshUnitTimePostfix", BindingFlags.Static | BindingFlags.NonPublic);
                        harmony.Patch(unitTime, postfix: new HarmonyMethod(postfix));
                        ok++;
                    }
                    catch (Exception ex)
                    {
                        fail++;
                        Monitor?.LogException(ex, "[Local.ProcessingBatchTuner] DSH 加工计时补丁失败");
                    }
                }
                else
                {
                    Monitor?.Log("[Local.ProcessingBatchTuner] 未找到 DolocProcessing.Machines.UnitTime，加工计时加速不可用。");
                }

                // 方案 B：烹饪面板批量制作时并入共享储物假背包的所有页
                MethodInfo recipeOpen = FindStaticMethod("DolocSharedStorage.RecipeOpenPatch", "Prefix", typeof(void),
                    new Type[] { typeof(RecipePanelUiState) });
                if (recipeOpen != null)
                {
                    try
                    {
                        MethodInfo postfix = typeof(ModEntry).GetMethod("DshRecipeAllPagesPostfix", BindingFlags.Static | BindingFlags.NonPublic);
                        harmony.Patch(recipeOpen, postfix: new HarmonyMethod(postfix));
                        ok++;
                    }
                    catch (Exception ex)
                    {
                        fail++;
                        Monitor?.LogException(ex, "[Local.ProcessingBatchTuner] 共享储物全页并入补丁失败");
                    }
                }
                else
                {
                    Monitor?.Log("[Local.ProcessingBatchTuner] 未找到 DolocSharedStorage.RecipeOpenPatch.Prefix，全页并入不可用。");
                }
            }
            catch (Exception ex)
            {
                Monitor?.LogException(ex, "[Local.ProcessingBatchTuner] Harmony 初始化失败");
            }

            RegisterConfigMenu(helper);

            Monitor?.Log(string.Format(
                "[Local.ProcessingBatchTuner] 已加载 v{0}：补丁 {1} 成功 / {2} 失败；Shift+左键数量={3}，DSH 加工速度=×{4}，垃圾分解机={5}，共享储物全页并入={6}，取半={7}，DSH 桥接={8}，Q/E/F 已屏蔽。",
                Version, ok, fail, Config.BatchPutCount, Config.DshProcessingSpeed,
                Config.EnableGarbageShredder, Config.IncludeAllSharedPages,
                Config.EnableHalfOnShiftRightClick, s_dshReturnMaterial != null && s_dshStashMaterial != null));
        }

        private static void Normalize()
        {
            if (Config.BatchPutCount < 1) Config.BatchPutCount = 1;
            if (Config.BatchPutCount > 999) Config.BatchPutCount = 999;
            if (Config.DshProcessingSpeed < 1) Config.DshProcessingSpeed = 1;
            if (Config.DshProcessingSpeed > 100) Config.DshProcessingSpeed = 100;
        }

        private static void DshUnitTimePostfix(ref float __result)
        {
            if (Config.DshProcessingSpeed > 1 && __result > 0f)
            {
                __result /= Config.DshProcessingSpeed;
            }
        }

        private static FieldInfo s_dshContexts;
        private static FieldInfo s_dshDevicePages;
        private static FieldInfo s_recipeInventories;
        private static bool s_recipePagesResolved;

        private static void ResolveRecipePagesReflection()
        {
            s_recipePagesResolved = true;
            const BindingFlags F = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            const BindingFlags I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            s_recipeInventories = FindField(typeof(RecipePanelUiState), "inventoriesAround", I);
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (s_dshContexts == null)
                {
                    Type t = SafeGetType(asm, "DolocSharedStorage.Holding");
                    if (t != null) s_dshContexts = t.GetField("Contexts", F);
                }
                if (s_dshDevicePages == null)
                {
                    Type t = SafeGetType(asm, "DolocSharedStorage.DeviceContext");
                    if (t != null) s_dshDevicePages = t.GetField("Pages", I);
                }
            }
        }

        /// <summary>
        /// 多洛可储物 RecipeOpenPatch 只把当前页并入 RecipePanelUiState.inventoriesAround，
        /// 这里把同一 DeviceContext 的其余页也并入，使靠后箱子原料能参与批量制作统计。
        /// </summary>
        private static void DshRecipeAllPagesPostfix(RecipePanelUiState __instance)
        {
            if (!Config.Enabled || !Config.IncludeAllSharedPages || __instance == null) return;
            try
            {
                if (!s_recipePagesResolved || s_dshContexts == null || s_dshDevicePages == null || s_recipeInventories == null)
                {
                    ResolveRecipePagesReflection();
                }
                if (s_dshContexts == null || s_dshDevicePages == null || s_recipeInventories == null) return;
                System.Collections.IDictionary dict = s_dshContexts.GetValue(null) as System.Collections.IDictionary;
                if (dict == null || !dict.Contains(__instance)) return;
                object ctx = dict[__instance];
                System.Collections.IEnumerable pages = s_dshDevicePages.GetValue(ctx) as System.Collections.IEnumerable;
                if (pages == null) return;
                LinearInventory[] existing = s_recipeInventories.GetValue(__instance) as LinearInventory[];
                List<LinearInventory> merged = new List<LinearInventory>();
                if (existing != null) merged.AddRange(existing);
                int added = 0;
                foreach (object p in pages)
                {
                    LinearInventory inv = p as LinearInventory;
                    if (inv != null && !merged.Contains(inv))
                    {
                        merged.Add(inv);
                        added++;
                    }
                }
                if (added > 0)
                {
                    s_recipeInventories.SetValue(__instance, merged.ToArray());
                    Trace(string.Format("共享储物全页并入：新增 {0} 页，共 {1} 页", added, merged.Count));
                }
            }
            catch (Exception ex)
            {
                Monitor?.LogException(ex, "[Local.ProcessingBatchTuner] 共享储物全页并入异常");
            }
        }

        private static MethodInfo FindStaticMethod(string typeName, string methodName, Type returnType, Type[] paramTypes)
        {
            try
            {
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type t = SafeGetType(asm, typeName);
                    if (t == null) continue;
                    foreach (MethodInfo m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        if (m.Name != methodName || m.ReturnType != returnType) continue;
                        ParameterInfo[] p = m.GetParameters();
                        if (p.Length != paramTypes.Length) continue;
                        bool match = true;
                        for (int i = 0; i < p.Length; i++)
                        {
                            if (p[i].ParameterType != paramTypes[i]) { match = false; break; }
                        }
                        if (match) return m;
                    }
                }
            }
            catch { }
            return null;
        }

        private static void ResolveReflection()
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Type t = typeof(ContainerBaseUiState);
            s_inBackpack = FindField(t, "inBackpack", F);
            s_container = FindProperty(t, "container", F);
            s_containerInventory = FindProperty(t, "containerInventory", F);
            s_backpackInventory = FindProperty(t, "backpackInventory", F);
            s_currentInventory = FindProperty(t, "currentInventory", F);
            s_selectedItem = FindProperty(t, "selectedItem", F);
            s_currentIndex = FindField(t, "currentIndex", F);
            if (s_currentIndex == null) s_currentIndex = FindFieldInHierarchy(t, "currentIndex", F);
            s_maxCraftCount = FindProperty(typeof(ConversionRecipeUiState), "maxCraftCount", F);
        }

        private static void ResolveDsh()
        {
            if (s_dshResolved && s_dshSlotHandle != null && s_dshReturnMaterial != null && s_dshStashMaterial != null) return;
            try
            {
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (s_dshSlotHandle == null)
                    {
                        Type t = SafeGetType(asm, "DolocProcessing.SlotHandler");
                        if (t != null)
                        {
                            foreach (MethodInfo m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                            {
                                if (m.Name == "Handle" && m.ReturnType == typeof(bool))
                                {
                                    ParameterInfo[] p = m.GetParameters();
                                    if (p.Length == 2 && p[0].ParameterType == typeof(ContainerBaseUiState) && p[1].ParameterType == typeof(int))
                                    {
                                        s_dshSlotHandle = m;
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    if (s_dshPerSlotLimit == null)
                    {
                        Type t = SafeGetType(asm, "DolocProcessing.Machines");
                        if (t != null)
                        {
                            s_dshPerSlotLimit = t.GetField("PerSlotLimit", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        }
                    }
                    if (s_dshReturnMaterial == null)
                    {
                        Type t = SafeGetType(asm, "DolocSharedStorage.ProcessingBridge");
                        if (t != null)
                        {
                            foreach (MethodInfo m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                            {
                                if (m.Name == "ReturnMaterial" && m.ReturnType == typeof(bool))
                                {
                                    ParameterInfo[] p = m.GetParameters();
                                    if (p.Length == 2 && p[0].ParameterType == typeof(ContainerBaseUiState) && p[1].ParameterType == typeof(int))
                                    {
                                        s_dshReturnMaterial = m;
                                        break;
                                    }
                                }
                                if (m.Name == "StashMaterial" && m.ReturnType == typeof(bool))
                                {
                                    ParameterInfo[] p = m.GetParameters();
                                    if (p.Length == 2 && p[0].ParameterType == typeof(LinearInventory) && p[1].ParameterType == typeof(Item))
                                    {
                                        s_dshStashMaterial = m;
                                    }
                                }
                            }
                            if (s_dshStashMaterial == null)
                            {
                                foreach (MethodInfo m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                                {
                                    if (m.Name == "StashMaterial")
                                    {
                                        ParameterInfo[] p = m.GetParameters();
                                        if (p.Length == 2 && p[0].ParameterType == typeof(LinearInventory) && p[1].ParameterType == typeof(Item))
                                        {
                                            s_dshStashMaterial = m;
                                            break;
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
                if (s_dshSlotHandle != null && s_dshReturnMaterial != null && s_dshStashMaterial != null)
                {
                    s_dshResolved = true;
                }
            }
            catch (Exception ex)
            {
                Monitor?.LogException(ex, "[Local.ProcessingBatchTuner] 反射 DSH 桥接失败");
            }
        }

        private static Type SafeGetType(Assembly asm, string name)
        {
            try { return asm.GetType(name, false); } catch { return null; }
        }

        private static FieldInfo FindField(Type t, string name, BindingFlags flags)
        {
            try { return t?.GetField(name, flags); } catch { return null; }
        }

        private static FieldInfo FindFieldInHierarchy(Type t, string name, BindingFlags flags)
        {
            for (Type cur = t; cur != null; cur = cur.BaseType)
            {
                FieldInfo f = FindField(cur, name, flags);
                if (f != null) return f;
            }
            return null;
        }

        private static PropertyInfo FindProperty(Type t, string name, BindingFlags flags)
        {
            for (Type cur = t; cur != null; cur = cur.BaseType)
            {
                try
                {
                    PropertyInfo p = cur?.GetProperty(name, flags);
                    if (p != null) return p;
                }
                catch { }
            }
            return null;
        }

        private static void RegisterConfigMenu(IDtmHelper helper)
        {
            try
            {
                IDtmConfigMenuApi menu = helper.ModRegistry.GetApi<IDtmConfigMenuApi>("DTMAPI.ModConfigMenu");
                if (menu == null)
                {
                    Monitor?.Log("[Local.ProcessingBatchTuner] 配置菜单 API 不可用。");
                    return;
                }
                menu.Register(helper.ModManifest, delegate
                {
                    Config = new TunerConfig();
                    helper.WriteConfig(Config);
                }, delegate
                {
                    Normalize();
                    helper.WriteConfig(Config);
                });
                menu.SetDisplayName(helper.ModManifest, () => "加工批量操作");
                menu.AddSectionTitle(helper.ModManifest, () => "转换模式加工设备（含植物分析仪、基因提取器等）");
                menu.AddParagraph(helper.ModManifest, () => "操作：左键 整格放入/取出　右键 1 个　Shift+右键 一半　Shift+左键 自定义数量。Q/E/F 已屏蔽，防止误操作导致物品丢失。");
                menu.AddBoolOption(helper.ModManifest,
                    () => "应用到所有转换模式设备",
                    () => "开启：覆盖植物分析仪 / 基因提取器 / 种子压缩机 / 大腌制罐等全部 11 台；关闭：仅覆盖多洛可储物扩展的 4 台。",
                    () => Config.ApplyToAllConversionDevices,
                    v => Config.ApplyToAllConversionDevices = v);
                menu.AddNumberOption(helper.ModManifest,
                    () => "Shift+左键 自定义数量",
                    () => "按住 Shift 再按左键时，单次放入/取出的数量（1~999）。默认 10。",
                    () => Config.BatchPutCount,
                    v => Config.BatchPutCount = (int)Math.Round(v),
                    1.0, 999.0, 1.0);
                menu.AddSectionTitle(helper.ModManifest, () => "多洛可储物并行加工加速");
                menu.AddNumberOption(helper.ModManifest,
                    () => "DSH 加工时间倍率",
                    () => "大腌制罐 / 大酿酒桶 / 电力烘干箱 / 窖藏架 的并行加工耗时 ÷ 该倍率；1 = 原版，默认 10。",
                    () => Config.DshProcessingSpeed,
                    v => Config.DshProcessingSpeed = (int)Math.Round(v),
                    1.0, 100.0, 1.0);
                menu.AddBoolOption(helper.ModManifest,
                    () => "共享储物全部页参与批量制作",
                    () => "修复烹饪面板只统计假背包当前页导致靠后箱子原料无法批量制作的问题；需同时把多洛可储物的「最多页数」调大。",
                    () => Config.IncludeAllSharedPages,
                    v => Config.IncludeAllSharedPages = v);
                menu.AddBoolOption(helper.ModManifest,
                    () => "启用垃圾分解机四档操作",
                    () => "把左键整格 / 右键 1 个 / Shift+右键一半 / Shift+左键自定义数量应用到垃圾分解机。",
                    () => Config.EnableGarbageShredder,
                    v => Config.EnableGarbageShredder = v);
                menu.AddBoolOption(helper.ModManifest,
                    () => "Shift+右键取半 / 放半",
                    () => "设备格按半数取出，背包格按半数投入。",
                    () => Config.EnableHalfOnShiftRightClick,
                    v => Config.EnableHalfOnShiftRightClick = v);
                menu.AddBoolOption(helper.ModManifest,
                    () => "背包侧 Shift+右键放半",
                    () => "关闭时背包侧 Shift+右键不处理。",
                    () => Config.EnableHalfOnBackpack,
                    v => Config.EnableHalfOnBackpack = v);
                menu.AddBoolOption(helper.ModManifest,
                    () => "调试日志",
                    () => "输出每次半份/全量操作的日志。",
                    () => Config.DebugLog,
                    v => Config.DebugLog = v);
            }
            catch (Exception ex)
            {
                Monitor?.LogException(ex, "[Local.ProcessingBatchTuner] 配置页注册失败");
            }
        }

        // ---------------- 公共判定与反射访问 ----------------

        private static void EnsureDshBridge()
        {
            if (s_dshSlotHandle == null || s_dshReturnMaterial == null || s_dshStashMaterial == null)
            {
                ResolveDsh();
                if (s_dshSlotHandle != null && !s_slotShortCircuitPatched)
                {
                    try
                    {
                        Harmony harmony = new Harmony(HarmonyId);
                        MethodInfo prefix = typeof(SlotHandlerShortCircuit).GetMethod("Prefix", BindingFlags.Static | BindingFlags.NonPublic);
                        harmony.Patch(s_dshSlotHandle, prefix: new HarmonyMethod(prefix));
                        s_slotShortCircuitPatched = true;
                    }
                    catch { }
                }
            }
        }

        internal static bool IsDshUi(ContainerBaseUiState ui)
        {
            string id = GetProtoId(ui);
            return !string.IsNullOrEmpty(id) && TargetIds.Contains(id);
        }

        /// <summary>覆盖转换模式合成器，以及（可选）垃圾分解机。</summary>
        internal static bool IsTargetUi(ContainerBaseUiState ui)
        {
            if (!Config.Enabled || ui == null) return false;
            if (ui is ConversionRecipeUiState)
            {
                EnsureDshBridge();
                try
                {
                    object obj = s_container?.GetValue(ui);
                    if (!(obj is Synthesizer)) return false;
                    return Config.ApplyToAllConversionDevices || IsDshUi(ui);
                }
                catch (Exception ex)
                {
                    TraceTargetMiss("ERR", ex.Message);
                    return false;
                }
            }
            if (ui is GarbageShredderUiState)
            {
                return Config.EnableGarbageShredder;
            }
            return false;
        }

        private static string GetProtoId(ContainerBaseUiState ui)
        {
            try
            {
                Synthesizer synth = s_container?.GetValue(ui) as Synthesizer;
                if (synth == null) return null;
                object proto = typeof(Equipment)
                    .GetField("proto", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    ?.GetValue(synth);
                if (proto == null) return null;
                string id = proto.GetType().GetProperty("Id")?.GetValue(proto)?.ToString();
                if (string.IsNullOrEmpty(id))
                {
                    foreach (FieldInfo f in proto.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        if (f.Name.IndexOf("Id", StringComparison.Ordinal) >= 0)
                        {
                            id = f.GetValue(proto)?.ToString();
                            if (!string.IsNullOrEmpty(id)) break;
                        }
                    }
                }
                return id;
            }
            catch { return null; }
        }

        private static void TraceTargetMiss(string containerType, string id)
        {
            long now = DateTime.UtcNow.Ticks;
            if (now - s_lastTargetTraceTicks < TimeSpan.TicksPerSecond * 3) return;
            s_lastTargetTraceTicks = now;
            Trace(string.Format("目标判定未命中：container={0} protoId={1} s_container={2} s_inBackpack={3}",
                containerType, id, s_container != null, s_inBackpack != null));
        }

        /// <summary>DSH 扩展设备关闭了原生加工，始终可编辑；原版转换设备工作时禁止改缓冲。</summary>
        internal static bool CanEditBuffer(ContainerBaseUiState ui)
        {
            if (ui is GarbageShredderUiState || IsDshUi(ui)) return true;
            try
            {
                FieldInfo f = FindField(typeof(ConversionRecipeUiState), "canEditBuffer",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                return f == null || (bool)f.GetValue(ui);
            }
            catch { return true; }
        }

        internal static bool InBackpack(ContainerBaseUiState ui)
        {
            try { return s_inBackpack != null && (bool)s_inBackpack.GetValue(ui); }
            catch { return false; }
        }

        internal static LinearInventory ContainerInv(ContainerBaseUiState ui)
        {
            try { return s_containerInventory?.GetValue(ui) as LinearInventory; }
            catch { return null; }
        }

        internal static LinearInventory BackpackInv(ContainerBaseUiState ui)
        {
            try { return s_backpackInventory?.GetValue(ui) as LinearInventory; }
            catch { return null; }
        }

        internal static LinearInventory CurrentInv(ContainerBaseUiState ui)
        {
            try { return s_currentInventory?.GetValue(ui) as LinearInventory; }
            catch { return null; }
        }

        internal static int CurrentIndex(ContainerBaseUiState ui)
        {
            try
            {
                if (s_currentIndex != null) return (int)s_currentIndex.GetValue(ui);
                PropertyInfo p = FindProperty(typeof(ContainerBaseUiState), "currentIndex",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (p != null) return (int)p.GetValue(ui);
            }
            catch { }
            return -1;
        }

        internal static Item SelectedItem(ContainerBaseUiState ui)
        {
            try { return s_selectedItem?.GetValue(ui) as Item; }
            catch { return null; }
        }

        internal static IContainer Container(ContainerBaseUiState ui)
        {
            try { return s_container?.GetValue(ui) as IContainer; }
            catch { return null; }
        }

        internal static int MaxCraftCount(ContainerBaseUiState ui)
        {
            try
            {
                if (ui is GarbageShredderUiState)
                {
                    FieldInfo f = FindField(typeof(GarbageShredderUiState), "maxCraftCount",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (f != null)
                    {
                        int v = (int)f.GetValue(ui);
                        if (v > 0) return v;
                    }
                    return 999;
                }
                if (s_maxCraftCount != null)
                {
                    int v = (int)s_maxCraftCount.GetValue(ui);
                    if (v > 0) return v;
                }
            }
            catch { }
            return 999;
        }

        /// <summary>
        /// 读取 DSH 的每格上限。先触发 maxCraftCount 以让 DSH 的 MaxCraftCountPatch 刷新 PerSlotLimit。
        /// </summary>
        internal static int PerSlotLimit(ConversionRecipeUiState ui)
        {
            int max = MaxCraftCount(ui);
            try
            {
                if (s_dshPerSlotLimit != null)
                {
                    int v = (int)s_dshPerSlotLimit.GetValue(null);
                    if (v > 0) return Math.Min(v, Math.Max(1, max));
                }
            }
            catch { }
            return Math.Max(1, max / 10);
        }

        internal static bool DshReturnMaterial(ContainerBaseUiState ui, int index)
        {
            try
            {
                if (s_dshReturnMaterial == null) return false;
                return (bool)s_dshReturnMaterial.Invoke(null, new object[] { ui, index });
            }
            catch { return false; }
        }

        internal static bool DshStashMaterial(LinearInventory inv, Item item)
        {
            try
            {
                if (s_dshStashMaterial == null) return false;
                return (bool)s_dshStashMaterial.Invoke(null, new object[] { inv, item });
            }
            catch { return false; }
        }

        private static int Count(Item item)
        {
            return item == null ? 0 : ((ItemBase)item).count;
        }

        private static bool Same(Item a, Item b)
        {
            if (a == null || b == null) return false;
            if (!string.Equals(((ItemBase)a).name, ((ItemBase)b).name, StringComparison.OrdinalIgnoreCase)) return false;
            try { return a.IsSame(b); } catch { return true; }
        }

        private static void Log(string msg)
        {
            if (Config.DebugLog) Monitor?.Log("[Local.ProcessingBatchTuner] " + msg);
        }

        /// <summary>关键交互诊断：始终输出，便于核查补丁是否命中。</summary>
        private static void Trace(string msg)
        {
            Monitor?.Log("[Local.ProcessingBatchTuner] " + msg);
        }

        private static void TryReturnToBox(Item item)
        {
            if (item == null || Count(item) <= 0) return;
            try
            {
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type t = SafeGetType(asm, "DolocSharedStorage.FarmContainers");
                    MethodInfo m = t?.GetMethod("PlaceToAny", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                        null, new Type[] { typeof(Item) }, null);
                    if (m != null)
                    {
                        bool ok = (bool)m.Invoke(null, new object[] { item });
                        if (ok) return;
                    }
                }
            }
            catch { }
            Trace("警告：无法退回的物品 " + ((ItemBase)item).name + " ×" + Count(item));
        }

        // ---------------- 批量投放核心 ----------------

        /// <summary>
        /// 按 DSH 的列容量精确拆分并投放，保证 RouteMaterial 不会因超出列上限而退回材料。
        /// </summary>
        internal static int DepositStack(LinearInventory inv, Item stack, int perSlotLimit, int maxToDeposit, bool dsh, ConversionRecipeUiState ui)
        {
            if (inv == null || stack == null) return 0;
            int remaining = Math.Min(Count(stack), maxToDeposit);
            int overlay = stack.overlay;
            if (overlay <= 0) overlay = 9999;
            int guard = 0;
            while (remaining > 0 && guard++ < 256)
            {
                int cap = NextChunkCapacity(inv, stack, perSlotLimit, dsh, ui);
                if (cap <= 0) break;
                int chunk = Math.Min(Math.Min(remaining, cap), overlay);
                if (chunk <= 0) break;
                Item put = stack.Clone(chunk);
                Item leftover = inv.PlaceItem(put);
                int accepted = chunk - Count(leftover);
                if (accepted <= 0) break;
                remaining -= accepted;
                if (Count(leftover) > 0)
                {
                    // 极端情况：放回背包，避免丢失
                    LinearInventory bp = DolocAPI.archiveHandle?.InventorySystem?.inventory;
                    bp?.PlaceItem(leftover);
                    break;
                }
            }
            inv.InvokeAll();
            return maxToDeposit - remaining;
        }

        private static int NextChunkCapacity(LinearInventory inv, Item item, int perSlotLimit, bool dsh, ConversionRecipeUiState ui)
        {
            if (!dsh)
            {
                // 原版转换设备：缓冲无三行布局，按配方组 maxCraftCount 与当前总量计算剩余空间
                int space = (ui != null ? MaxCraftCount(ui) : 999) - Count(inv.FirstItem);
                return Math.Max(0, space);
            }
            // 1) 同名列优先（与 DSH RouteMaterial 一致）
            for (int i = 0; i < 10 && i < inv.capacity; i++)
            {
                Item existing = inv.Read(i);
                if (existing != null && Same(existing, item))
                {
                    int free = perSlotLimit - Count(existing);
                    if (free > 0) return free;
                }
            }
            // 2) 空列且产物格为空或同类
            for (int i = 0; i < 10 && i < inv.capacity; i++)
            {
                if (inv.Read(i) != null) continue;
                int prodIdx = 20 + i;
                Item prod = prodIdx < inv.capacity ? inv.Read(prodIdx) : null;
                if (prod == null || Same(prod, item)) return perSlotLimit;
            }
            // 3) 其余空列
            for (int i = 0; i < 10 && i < inv.capacity; i++)
            {
                if (inv.Read(i) == null) return perSlotLimit;
            }
            return 0;
        }

        /// <summary>从指定背包格安全投放，杜绝原版 Take 后放置失败导致的物品消失。</summary>
        internal static void DepositFromBackpackSlot(ContainerBaseUiState ui, int index, int limit)
        {
            LinearInventory inv = ContainerInv(ui);
            LinearInventory bp = BackpackInv(ui);
            IContainer container = Container(ui);
            ConversionRecipeUiState recipeUi = ui as ConversionRecipeUiState;
            if (inv == null || bp == null || container == null || recipeUi == null) return;
            Item item = index >= 0 ? bp.Read(index) : SelectedItem(ui);
            if (item == null || !container.ContentFilter(item)) return;

            int space = MaxCraftCount(recipeUi) - Count(inv.FirstItem);
            int take = Math.Min(Math.Min(limit, space), Count(item));
            if (take <= 0) return;

            // 垃圾分解机原版会清理装备脏数据，放入前保持同等处理
            Item part = (ui is GarbageShredderUiState && item is ItemEquipment)
                ? DolocAPI.GenerateItem(((ItemBase)item).name, take)
                : item.Clone(take);
            if (!bp.TryCostAtIndex(index, take)) return;
            int placed = DepositStack(inv, part, PerSlotLimit(recipeUi), take, IsDshUi(ui), recipeUi);
            int remain = take - placed;
            if (remain > 0)
            {
                ((ItemBase)part).count = remain;
                Item back = bp.PlaceItem(part);
                if (Count(back) > 0) TryReturnToBox(back);
            }
            bp.InvokeAll();
            Trace(string.Format("跨侧投放 {0} 计划={1} 实际={2}", ((ItemBase)item).name, take, placed));
        }

        // ---------------- 半份 / 单件移动 ----------------

        /// <summary>从设备格移出指定数量（材料格退回共享储物/背包，产物格进背包）。</summary>
        internal static void MoveFromDevice(ContainerBaseUiState ui, int index, int amount, bool halfMode, bool whole = false, int exactCount = 0)
        {
            LinearInventory inv = ContainerInv(ui);
            LinearInventory bp = BackpackInv(ui);
            if (inv == null || bp == null || index < 0 || index >= inv.capacity) return;
            Item item = inv.Read(index);
            int have = Count(item);
            if (have <= 0) return;

            bool dsh = IsDshUi(ui);
            bool isMaterialSlot = dsh && index < 10;
            int take = exactCount > 0 ? Math.Min(exactCount, have)
                : (whole ? have : (halfMode ? Math.Max(1, have / 2) : Math.Min(1, have)));
            if (take >= have)
            {
                // DSH 材料格整格退回走原生路径（保留共享储物来源账本）
                if (isMaterialSlot && s_dshReturnMaterial != null)
                {
                    DshReturnMaterial(ui, index);
                    return;
                }
                take = have;
            }

            Item part = item.Clone(take);
            if (!inv.TryCostAtIndex(index, take)) return;

            if (isMaterialSlot)
            {
                // DSH 材料格：走 StashMaterial，按原路退回当前页面板或背包
                if (!DshStashMaterial(inv, part))
                {
                    Item left = bp.PlaceItem(part);
                    if (Count(left) > 0) inv.PlaceItemAt(index, left);
                }
            }
            else
            {
                Item left = bp.PlaceItem(part);
                if (Count(left) > 0) inv.PlaceItemAt(index, left);
            }
            inv.InvokeAll();
            string label = exactCount > 0 ? "自定义数量" : (whole ? "整格" : (halfMode ? "取半" : "逐件"));
            Trace(string.Format("设备→{0} {1} ×{2}（原格余 {3}）",
                isMaterialSlot ? "面板/背包" : "背包", ((ItemBase)item).name, take, Math.Max(0, have - take)));
            Log(string.Format("{0} {1} ×{2}（原格余 {3}）", label,
                ((ItemBase)item).name, take, Math.Max(0, have - take)));
        }

        /// <summary>从背包格移入指定数量到设备。</summary>
        internal static void MoveFromBackpack(ContainerBaseUiState ui, int index, int amount, bool halfMode)
        {
            LinearInventory inv = ContainerInv(ui);
            LinearInventory bp = BackpackInv(ui);
            IContainer container = Container(ui);
            if (inv == null || bp == null || container == null || index < 0 || index >= bp.capacity) return;
            Item item = bp.Read(index);
            int have = Count(item);
            if (have <= 0 || !container.ContentFilter(item)) return;

            int take = halfMode ? Math.Max(1, have / 2) : Math.Min(1, have);
            ConversionRecipeUiState recipeUi = ui as ConversionRecipeUiState;
            int perSlot = recipeUi != null ? PerSlotLimit(recipeUi) : 99;
            int maxCount = recipeUi != null ? MaxCraftCount(recipeUi) : 999;
            int space = maxCount - Count(inv.FirstItem);
            if (space <= 0) return;
            take = Math.Min(take, space);
            if (take <= 0) return;

            Item part = item.Clone(take);
            if (!bp.TryCostAtIndex(index, take)) return;
            int placed = DepositStack(inv, part, perSlot, take, IsDshUi(ui), recipeUi);
            int remain = Count(part) - placed;
            if (remain > 0)
            {
                part.count = remain;
                Item left = bp.PlaceItem(part);
                if (Count(left) > 0) inv.PlaceItem(left);
            }
            bp.InvokeAll();
            Log(string.Format("{0} 投放 {1} ×{2}", halfMode ? "放半" : "逐件", ((ItemBase)item).name, placed));
        }

        private static void MarkHandled()
        {
            s_handled = true;
        }

        // ---------------- Harmony 补丁 ----------------

        /// <summary>短路 DSH 的 SlotHandler.Handle，防止与半份/逐件操作重复执行。</summary>
        internal static class SlotHandlerShortCircuit
        {
            private static bool Prefix(ContainerBaseUiState __instance, int index, ref bool __result)
            {
                if (!s_handled) return true;
                s_handled = false;
                __result = true;
                return false;
            }
        }

        /// <summary>
        /// 屏蔽加工界面的 Q / E / F 快捷键。原版 F 走 PutAll/QuickPut 会在材料被拒时丢失物品，
        /// 且用户已改用纯鼠标四档操作，故在输入层直接吞掉这些按键。
        /// </summary>
        [HarmonyPatch(typeof(ContainerBaseUiState), "HandleInput")]
        [HarmonyPriority(Priority.VeryHigh)]
        internal static class BlockQefKeysPatch
        {
            private static bool Prefix(ContainerBaseUiState __instance)
            {
                if (!IsTargetUi(__instance)) return true;
                try
                {
                    DolocUserInput input = DolocAPI.UserInput;
                    if (input.BaseIsSplitPressed || input.BaseIsSplitInProgress ||
                        input.BasePutMaxItem || input.BasePutAllItem)
                    {
                        return false;
                    }
                }
                catch { }
                return true;
            }
        }

        private static bool RunHalfSwap(ContainerBaseUiState ui, int index)
        {
            s_handled = false;
            if (!Config.EnableHalfOnShiftRightClick || !IsTargetUi(ui) || !CanEditBuffer(ui))
            {
                Trace("取半未命中：target=" + IsTargetUi(ui) + " enabled=" + Config.EnableHalfOnShiftRightClick);
                return true;
            }
            try
            {
                bool bp = InBackpack(ui);
                Trace("取半触发：" + (bp ? "背包" : "设备") + " index=" + index);
                if (bp)
                {
                    if (!Config.EnableHalfOnBackpack) return true;
                    int idx = index >= 0 ? index : CurrentIndex(ui);
                    MoveFromBackpack(ui, idx, 0, true);
                }
                else
                {
                    MoveFromDevice(ui, index, 0, true);
                }
                MarkHandled();
                return false;
            }
            catch (Exception ex)
            {
                s_handled = false;
                Monitor?.LogException(ex, "[Local.ProcessingBatchTuner] 半份移动异常，回退原版");
                return true;
            }
        }

        /// <summary>关键：ConversionRecipeUiState 重写了空实现的 HandleSwapHalfItems，必须直接 patch 派生类。</summary>
        [HarmonyPatch(typeof(ConversionRecipeUiState), "HandleSwapHalfItems")]
        [HarmonyPriority(Priority.VeryHigh)]
        internal static class HalfSwapDerivedPatch
        {
            private static bool Prefix(ConversionRecipeUiState __instance, int index)
            {
                return RunHalfSwap(__instance, index);
            }
        }

        [HarmonyPatch(typeof(ContainerBaseUiState), "HandleSwapHalfItems")]
        [HarmonyPriority(Priority.VeryHigh)]
        internal static class HalfSwapBasePatch
        {
            private static bool Prefix(ContainerBaseUiState __instance, int index)
            {
                if (__instance is ConversionRecipeUiState || __instance is GarbageShredderUiState) return true;
                return RunHalfSwap(__instance, index);
            }
        }

        private static bool RunOneItem(ContainerBaseUiState ui, int index)
        {
            s_handled = false;
            if (!IsTargetUi(ui) || !CanEditBuffer(ui)) return true;
            try
            {
                bool bp = InBackpack(ui);
                Trace("右键逐件：" + (bp ? "背包" : "设备") + " index=" + index);
                if (bp)
                {
                    int idx = index >= 0 ? index : CurrentIndex(ui);
                    MoveFromBackpack(ui, idx, 1, false);
                }
                else
                {
                    MoveFromDevice(ui, index, 1, false);
                }
                MarkHandled();
                return false;
            }
            catch (Exception ex)
            {
                s_handled = false;
                Monitor?.LogException(ex, "[Local.ProcessingBatchTuner] 逐件移动异常，回退原版");
                return true;
            }
        }

        [HarmonyPatch(typeof(ContainerBaseUiState), "HandleSwapOneItem")]
        [HarmonyPriority(Priority.VeryHigh)]
        internal static class OneItemPatch
        {
            private static bool Prefix(ContainerBaseUiState __instance, int index)
            {
                return RunOneItem(__instance, index);
            }
        }

        private static bool RunCrossSide(ContainerBaseUiState ui, int index)
        {
            s_handled = false;
            if (!IsTargetUi(ui) || !CanEditBuffer(ui)) return true;
            try
            {
                bool bp = InBackpack(ui);
                bool assist = DolocAPI.UserInput.BaseAssistSplitInProgress;
                Trace((assist ? "Shift+左键" : "左键单击") + "：" + (bp ? "背包" : "设备") + " index=" + index);
                if (assist)
                {
                    int n = Math.Max(1, Config.BatchPutCount);
                    if (bp) DepositFromBackpackSlot(ui, index, n);
                    else MoveFromDevice(ui, index, 0, false, false, n);
                }
                else if (bp)
                {
                    DepositFromBackpackSlot(ui, index, 9999);
                }
                else
                {
                    MoveFromDevice(ui, index, 0, false, true);
                }
                MarkHandled();
                return false;
            }
            catch (Exception ex)
            {
                s_handled = false;
                Monitor?.LogException(ex, "[Local.ProcessingBatchTuner] 跨侧操作异常，回退原版");
                return true;
            }
        }

        /// <summary>
        /// ConversionRecipeUiState 重写了 HandlePlaceToOtherSide，DSH 的基类补丁无法拦截。
        /// 原版该路径会先 Take 再 PlaceItem，若被 ContentFilter 拒绝会导致物品消失，故在此安全接管。
        /// </summary>
        [HarmonyPatch(typeof(ConversionRecipeUiState), "HandlePlaceToOtherSide")]
        [HarmonyPriority(Priority.VeryHigh)]
        internal static class PlaceOtherSideDerivedPatch
        {
            private static bool Prefix(ConversionRecipeUiState __instance, int index)
            {
                return RunCrossSide(__instance, index);
            }
        }

        private static void ApplyTips(ContainerBaseUiState ui, bool backpack, ref string[] __result)
        {
            if (!IsTargetUi(ui)) return;
            __result = backpack
                ? new string[]
                {
                    "左键 整格放入",
                    "右键 放入1个",
                    "Shift+右键 放一半",
                    "Shift+左键 放入" + Math.Max(1, Config.BatchPutCount) + "个"
                }
                : new string[]
                {
                    "左键 整格取出",
                    "右键 取出1个",
                    "Shift+右键 取一半",
                    "Shift+左键 取出" + Math.Max(1, Config.BatchPutCount) + "个"
                };
        }

        [HarmonyPatch(typeof(ConversionRecipeUiState), "GetTipInBackpack")]
        internal static class BackpackTipPatch
        {
            private static void Postfix(ConversionRecipeUiState __instance, ref string[] __result)
            {
                ApplyTips(__instance, true, ref __result);
            }
        }

        [HarmonyPatch(typeof(ConversionRecipeUiState), "GetTipInContainer")]
        internal static class ContainerTipPatch
        {
            private static void Postfix(ConversionRecipeUiState __instance, ref string[] __result)
            {
                ApplyTips(__instance, false, ref __result);
            }
        }

        // ---------------- 垃圾分解机（GarbageShredderUiState）派生类补丁 ----------------

        [HarmonyPatch(typeof(GarbageShredderUiState), "HandleSwapHalfItems")]
        [HarmonyPriority(Priority.VeryHigh)]
        internal static class ShredderHalfSwapPatch
        {
            private static bool Prefix(GarbageShredderUiState __instance, int index)
            {
                return RunHalfSwap(__instance, index);
            }
        }

        [HarmonyPatch(typeof(GarbageShredderUiState), "HandleSwapOneItem")]
        [HarmonyPriority(Priority.VeryHigh)]
        internal static class ShredderOneItemPatch
        {
            private static bool Prefix(GarbageShredderUiState __instance, int index)
            {
                return RunOneItem(__instance, index);
            }
        }

        [HarmonyPatch(typeof(GarbageShredderUiState), "HandlePlaceToOtherSide")]
        [HarmonyPriority(Priority.VeryHigh)]
        internal static class ShredderPlaceOtherSidePatch
        {
            private static bool Prefix(GarbageShredderUiState __instance, int index)
            {
                return RunCrossSide(__instance, index);
            }
        }

        [HarmonyPatch(typeof(GarbageShredderUiState), "OnBackpackItemClick")]
        [HarmonyPriority(Priority.VeryHigh)]
        internal static class ShredderBackpackClickPatch
        {
            private static bool Prefix(GarbageShredderUiState __instance, int index)
            {
                return RunCrossSide(__instance, index);
            }
        }

        [HarmonyPatch(typeof(GarbageShredderUiState), "OnContainerItemClick")]
        [HarmonyPriority(Priority.VeryHigh)]
        internal static class ShredderContainerClickPatch
        {
            private static bool Prefix(GarbageShredderUiState __instance, int index)
            {
                return RunCrossSide(__instance, index);
            }
        }

        [HarmonyPatch(typeof(GarbageShredderUiState), "GetTipInBackpack")]
        internal static class ShredderBackpackTipPatch
        {
            private static void Postfix(GarbageShredderUiState __instance, ref string[] __result)
            {
                ApplyTips(__instance, true, ref __result);
            }
        }

        [HarmonyPatch(typeof(GarbageShredderUiState), "GetTipInContainer")]
        internal static class ShredderContainerTipPatch
        {
            private static void Postfix(GarbageShredderUiState __instance, ref string[] __result)
            {
                ApplyTips(__instance, false, ref __result);
            }
        }
    }
}
