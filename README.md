# DolocTown-ConvenientMods · 多洛可小镇便利化补丁集

面向《多洛可小镇》（Doloc Town）的 DTMAPI 本地补丁合集，以独立 DLL + Harmony 增量补丁方式扩展原版与创意工坊 Mod 功能，**不修改任何工坊 Mod 的 DLL**，订阅的原 Mod 更新时不会被覆盖。

> 仓库内 Mod 的官方 ID 带 `Local.` 前缀，这是 DTMAPI 对本地 Mod 目录的强制命名规则（`Local.<目录名>`），并非"仅适用于某台电脑"的命名；Mod 面向公开发布，功能名称见下表。

## 一、包含的功能 Mod

| 功能名称 | 目录 / 官方 ID | 版本 | 核心功能 |
|---|---|---|---|
| **加工批量操作** | `mods/ProcessingBatchTuner/` · `Local.ProcessingBatchTuner` | 1.2.1 | 加工设备四档鼠标批量操作、DSH 并行加工加速、共享储物全页参与批量制作 |
| **敌人掉落调节器** | `mods/MonsterDropTuner/` · `Local.MonsterDropTuner` | 1.0.0 | 敌人掉落独立倍率与掉率权重、屏蔽采集工具倍率对敌人掉落的串扰 |

### 1.1 加工批量操作（ProcessingBatchTuner）

**适用范围**：全部 11 台 `use_conversion_mode=true` 转换模式加工设备（植物分析仪、基因提取器、种子压缩机、研磨机、酿酒桶、腌制罐、烘干箱、大酿酒桶、大腌制罐、电力烘干箱、窖藏架）+ 垃圾分解机。

**四档鼠标操作**（界面左下角原生操作提示栏同步显示当前语义与自定义数量）：

| 操作 | 背包侧（材料） | 设备侧 |
|---|---|---|
| 左键单击 | 整格放入 | 整格取出 |
| 右键 | 放入 1 个 | 取出 1 个 |
| Shift + 右键 | 放入一半（`max(1, 数量/2)`） | 取出一半 |
| Shift + 左键 | 放入 F8 自定义数量（默认 10，1~999） | 取出同一自定义数量 |
| Q / E / F | 已屏蔽，避免原版 `QuickPut` 丢料 | 已屏蔽 |

**DSH 加工时间倍率**（默认 10，F8 可调 1~100）：「多洛可储物」对大腌制罐 / 大酿酒桶 / 电力烘干箱 / 窖藏架使用自研并行计时（直接把 `recipe.CostTime` 当秒倒计时），绕过了「多洛可优化」与「Doloc QoL Tweaks」的加速。本补丁对其 `UnitTime` 返回值除以倍率，使这些设备恢复正常速度。例如大酿酒桶 1440 TU 由 24 分钟降至 2.4 分钟，窖藏架最慢配方 8064 TU 由 134 分钟降至约 13.4 分钟。

**共享储物全页参与批量制作**：「多洛可储物」默认把箱子材料搬入最多 `40 × 3 = 120` 组假背包，烹饪面板只把「当前页」计入批量制作统计，导致靠后箱子的原料无法批量使用。本补丁把共享储物假背包的所有页并入 `RecipePanelUiState.inventoriesAround`（统计与扣料共用该数组），配套将「最多页数」调大后即可完整使用全局共享箱子。

**安全机制**：所有投放先扣料再核对实际放入量，剩余一律退回背包或箱子；材料格退回沿用 DSH 共享储物账本；垃圾分解机保留原版装备脏数据清理；原版设备加工中（`canEditBuffer=false`）放行原版禁止编辑。

### 1.2 敌人掉落调节器（MonsterDropTuner）

- **敌人掉落全局倍率**：默认 10 倍，F8 可调；支持按物品 ID 单独设置倍率、按权重调整部分掉落物的相对概率。
- **串扰隔离**：「多洛可优化」的采集工具倍率对 `ItemSpawnInfo.SpawnItems` 全重载打补丁，仅凭 0.4 秒工具窗口判定，导致采集时击败敌人连带使敌人掉落翻倍。本补丁在敌人掉落作用域内临时屏蔽其 `ToolContext.LastToolAt/LastToolId`，退出后立即恢复，不影响采集倍率。
- 作用域隔离，采集掉落完全不受影响；敌人掉落与采集掉落使用两套独立倍率。

## 二、安装教程

### 2.1 前置依赖

1. 《多洛可小镇》1.00.09（Steam App ID 2285550），本体已安装且至少启动过一次；
2. [DTMAPI 0.7.7+](https://steamcommunity.com/sharedfiles/filedetails/?id=3743016467)（作者 Yuuka），按工坊页说明完成 `1_install_dtmapi.bat` 安装；
3. 相关创意工坊 Mod：多洛可储物、多洛可优化（详见 [NOTICE.md](NOTICE.md)）；
4. 若从源码构建，需要 .NET SDK 6.0+（目标框架 `netstandard2.1`）。

### 2.2 获取 DLL（二选一）

- **Release 通道（推荐）**：在本仓库 [Releases](../../releases) 页面下载对应版本的压缩包，内含两个 Mod 的 DLL 与清单文件。仓库的 `.github/workflows/release.yml` 会在推送 `v*` 标签时自动编译并发布附件；
- **自行编译**：克隆仓库后执行：

```bash
cd mods/ProcessingBatchTuner
dotnet build -c Release
cd ../MonsterDropTuner
dotnet build -c Release
```

若游戏不在默认路径，追加 `-p:GameDir="<SteamLibrary>\steamapps\common\Doloc Town"`。产物位于各自 `bin/Release/`。

### 2.3 部署到游戏

1. **完全退出游戏**（运行时修改启用状态会被官方管理器覆盖）。
2. 按下表复制文件到 DTMAPI 本地 Mod 根目录：

| 功能 | 目标目录 | 需放置的文件 |
|---|---|---|
| 加工批量操作 | `%LOCALAPPDATA%\RedSawGames\DolocTown\MODS\ProcessingBatchTuner\` | `Local.ProcessingBatchTuner.dll`、`manifest.json`、`info.json` |
| 敌人掉落调节器 | `%LOCALAPPDATA%\RedSawGames\DolocTown\MODS\MonsterDropTuner\` | `Local.MonsterDropTuner.dll`、`manifest.json`、`info.json` |

3. 在 `%LOCALAPPDATA%\RedSawGames\DolocTown\SAVE\mod_infos.json` 中登记启用项（**先备份该文件**）：

```json
{
  "modInfos": {
    "Local.ProcessingBatchTuner": { "id": "Local.ProcessingBatchTuner", "enabled": true, "priority": 40, "source": "Local", "title": "加工批量操作" },
    "Local.MonsterDropTuner":   { "id": "Local.MonsterDropTuner",   "enabled": true, "priority": 99, "source": "Local", "title": "敌人掉落调节器" }
  }
}
```

> `mod_infos.json` 中已存在其它条目时，请只追加上述两个键，不要覆盖整个文件。目录名必须与 `manifest.json` 的 `UniqueID` 去掉 `Local.` 前缀后对应，否则官方模组管理器不会识别。

4. 启动游戏，在官方 Mod 列表确认显示「加工批量操作」「敌人掉落调节器」并处于启用状态；F8「Mod 配置」中可实时调整全部参数。
5. 验证：查看 `<游戏目录>\DTMAPI\logs\latest.log`，应出现：
   - `[Local.ProcessingBatchTuner] 已加载 v1.2.1：补丁 17 成功 / 0 失败 ...`
   - `[Local.MonsterDropTuner] 已加载 v1.0.0：补丁 2 成功 / 0 失败 ...`

## 三、配置说明

配置文件位于 `<游戏目录>\DTMAPI\config\`：

```json
// Local.ProcessingBatchTuner.json
{
  "Enabled": true,
  "BatchPutCount": 10,
  "ApplyToAllConversionDevices": true,
  "EnableGarbageShredder": true,
  "DshProcessingSpeed": 10,
  "IncludeAllSharedPages": true,
  "EnableHalfOnShiftRightClick": true,
  "EnableHalfOnBackpack": true,
  "DebugLog": false
}
```

```json
// Local.MonsterDropTuner.json
{
  "Enabled": true,
  "SuppressToolMultiplierOnMonsterDrop": true,
  "GlobalMultiplier": 10.0,
  "StackGlobalWithItem": false,
  "ItemMultipliers": {},
  "WeightMultipliers": {},
  "WeightOverrides": {},
  "DebugLog": false
}
```

详细字段说明见：
- [docs/ProcessingBatchTuner-zh.md](docs/ProcessingBatchTuner-zh.md)
- [docs/MonsterDropTuner-zh.md](docs/MonsterDropTuner-zh.md)

## 四、注意事项

1. **备份**：修改 `mod_infos.json` 与 `DSH.DolocTownStorage.cfg` 前请备份；游戏运行中不要修改 `mod_infos.json`，否则会被运行时覆盖。
2. **最多页数**：「多洛可储物」F8 菜单自带的「最多页数」滑块上限为 6；若要让共享储物全页参与批量制作覆盖更多箱子，请直接在其 cfg 中把 `最多页数` 设为 20（上限 800 组），并与本 Mod 的 `IncludeAllSharedPages: true` 配合使用。搬运量增大时打开设备会有轻微性能开销。
3. **加载顺序**：建议 `Local.ProcessingBatchTuner` 优先级高于「多洛可储物」（如 40 > 30），`Local.MonsterDropTuner` 优先级高于「多洛可优化」。补丁另有 `HarmonyPriority.VeryHigh` 与可重试反射兜底。
4. **兼容性**：补丁通过反射访问第三方 Mod 的内部类型与方法，若原 Mod 大版本重构导致名称变化，对应补丁会安全跳过并在日志提示，其余功能仍可用。Q/E/F 屏蔽仅作用于本补丁覆盖的加工界面，不影响其它 UI。
5. **冲突说明**：本补丁与「多洛可优化」的 `RecipeGroupSpeedPatch`（改 `BaseTimeRatio`）作用路径互补；`DshProcessingSpeed` 专用于「多洛可储物」扩展的 4 台设备，二者不会互相覆盖。
6. **卸载**：在官方 Mod 列表关闭对应条目，或删除 `MODS\` 下相应目录，即可完全恢复原行为；`mod_infos.json` 可恢复备份。
7. **适用范围**：本补丁面向已通关的单机效率提升，不含任何绕过付费、在线验证或反作弊机制的代码。

## 五、许可与致谢

本仓库原创代码与文档采用 [MIT License](LICENSE)（Copyright © 2026 ARichBegger）。所引用游戏本体、DTMAPI 与创意工坊 Mod 的版权归各自权利人所有，完整的作者署名、创意工坊链接与逐项补丁位置见 [NOTICE.md](NOTICE.md)。

---

# English

## DolocTown-ConvenientMods

A collection of DTMAPI local patches for **Doloc Town**. Each mod is a standalone DLL using Harmony incremental patches to extend the vanilla game and Steam Workshop mods **without modifying any original workshop DLL**, so workshop updates will not overwrite them.

> The `Local.` prefix in the official mod IDs is mandatory for DTMAPI local mods (`Local.<folder-name>`). It is a framework rule, not a machine-specific label; these mods are intended for public distribution.

### Included mods

| Display name | Folder / Official ID | Version | Highlights |
|---|---|---|---|
| **Processing Batch Tuner** | `mods/ProcessingBatchTuner/` · `Local.ProcessingBatchTuner` | 1.2.1 | Four-tier mouse batch controls for crafting machines, DSH parallel processing speed multiplier, all shared-storage pages participating in batch crafting |
| **Monster Drop Tuner** | `mods/MonsterDropTuner/` · `Local.MonsterDropTuner` | 1.0.0 | Independent monster loot multiplier & weight tuning, suppress gathering-tool multiplier bleed onto monster drops |

**Processing Batch Tuner** covers all 11 `use_conversion_mode=true` machines (plant data analyzer, gene extractor, seed compactor, grinder, brewing barrel, pickling jar, drying box and their large variants, aging rack) plus the garbage shredder. Left click = whole slot, right click = 1 item, Shift+Right Click = half, Shift+Left Click = configurable amount (default 10, 1~999); Q/E/F are blocked in these UIs to prevent vanilla `QuickPut` item loss. The native operation tip bar shows the exact active semantics. `DshProcessingSpeed` (default 10) divides the `UnitTime` of the 4 DSH-expanded machines, which otherwise bypass all speed mods. `IncludeAllSharedPages` merges every shared-storage virtual page into `RecipePanelUiState.inventoriesAround`, fixing batch crafting ignoring materials in later boxes.

**Monster Drop Tuner** applies an independent monster drop multiplier (default 10) with per-item overrides and weight tuning, while temporarily suppressing the `DolocTools.Patches.ToolContext` fields during monster drops so the gathering-tool multiplier from Doloc Town QoL no longer doubles monster loot. Gathering drops remain untouched.

### Installation

1. Install Doloc Town 1.00.09, [DTMAPI 0.7.7+](https://steamcommunity.com/sharedfiles/filedetails/?id=3743016467) (run `1_install_dtmapi.bat` as described on its workshop page), and the required workshop mods listed in [NOTICE.md](NOTICE.md).
2. Download prebuilt DLLs from [Releases](../../releases), or build from source with `dotnet build -c Release` (optionally `-p:GameDir="<SteamLibrary>\steamapps\common\Doloc Town"`).
3. **Exit the game completely**. Copy each DLL together with its `manifest.json` and `info.json` into `%LOCALAPPDATA%\RedSawGames\DolocTown\MODS\ProcessingBatchTuner\` and `...\MODS\MonsterDropTuner\` respectively.
4. Back up `%LOCALAPPDATA%\RedSawGames\DolocTown\SAVE\mod_infos.json`, then add the entries shown in the Chinese section above (`enabled: true`, priority 40 / 99).
5. Start the game, enable both mods in the official Mods menu, and adjust all options from the F8 config menu. Verify in `<GameDir>\DTMAPI\logs\latest.log` that both mods loaded with 0 failed patches.

### Notes

- Back up `mod_infos.json` and `DSH.DolocTownStorage.cfg` before editing; never edit `mod_infos.json` while the game is running.
- The shared-storage "Max Pages" slider in the DSH F8 menu caps at 6. For larger storage, set `最多页数 = 20` directly in `DSH.DolocTownStorage.cfg` and keep `IncludeAllSharedPages: true`.
- Keep `Local.ProcessingBatchTuner` priority above Doloc Town Shared Storage (e.g. 40 > 30) and `Local.MonsterDropTuner` above Doloc Town QoL.
- Reflection-based patches degrade gracefully if an upstream mod renames its internals; check `latest.log` for skipped patches.
- To uninstall, disable the entries in the official Mods menu or remove the corresponding folders under `MODS\`.

### License & credits

Original code and docs are licensed under [MIT](LICENSE) (Copyright © 2026 ARichBegger). All third-party trademarks and copyrights belong to their respective owners; see [NOTICE.md](NOTICE.md) for full credits, workshop links and exact patch locations. No paywall, online-check or anti-cheat bypass code is included.
