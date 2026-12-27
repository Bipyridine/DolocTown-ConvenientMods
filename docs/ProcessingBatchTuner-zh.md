# 加工批量操作（Local.ProcessingBatchTuner）使用说明

> English version: [ProcessingBatchTuner-en.md](ProcessingBatchTuner-en.md)

独立本地补丁，不修改「多洛可储物」工坊 DLL，更新该 Mod 后不会被覆盖。v1.2.1 覆盖游戏内**全部 11 台 `use_conversion_mode=true` 的转换模式加工设备**（均共用 `ConversionRecipeUiState`）以及**垃圾分解机**（`GarbageShredderUiState`），提供 DSH 并行加工耗时倍率加速，并修复烹饪面板批量制作看不到靠后共享储物原料的问题：

| 设备 ID | 中文名 | 配方组上限 | DSH 扩展 |
|---|---|---|---|
| `plant_data_analyzer` | 植物分析仪（产出植物研究报告） | 20 | 否 |
| `gene_extractor` | 基因提取器 | 20 | 否 |
| `seed_compacting_machine` | 种子压缩机 | 10 | 否 |
| `grinder` | 研磨机 | 10 | 否 |
| `brewing_barrel` | 酿酒桶 | 1 | 否 |
| `pickled_jar` | 腌制罐 | 1 | 否 |
| `air_drying_box` | 烘干箱 | 1 | 否 |
| `large_brewing_barrel` | 大酿酒桶 | 10 / 30 格 | 是 |
| `pickled_jar_big` | 大腌制罐 | 5 / 30 格 | 是 |
| `air_drying_box_big` | 电力烘干箱 | 5 / 30 格 | 是 |
| `brewing_rack` | 窖藏架 | 6 / 30 格 | 是 |

垃圾分解机（`GarbageShredder`，独立 `GarbageShredderUiState`）同样套用四档操作，并在放入装备时保持原版的 `ClearItemEquipmentDirtyData` 脏数据清理；已装 Mod 对 `GarbageShredder.GetTimeInfo` / `DropAsync` / `Update` 的加速补丁与 DSH.storage 的 `SubmitSingleItemsUiStateBase` 补丁均不受影响。

其余界面（箱子、鱼缸、停机坪、烹饪锅、工作台等）完全不受影响；F8 中可分别关闭「应用到所有转换模式设备」和「启用垃圾分解机四档操作」。

## 操作映射（v1.1.0，界面左下角原生操作提示栏同步显示）

| 操作 | 背包侧（材料） | 设备侧（DSH 设备 30 格 / 原版设备缓冲格） |
|---|---|---|
| **左键单击** | 整格放入（点击的这一格全部投入） | 整格取出（这一格全部退回/入包） |
| **右键** | 放入 **1 个** | 取出 **1 个** |
| **Shift+右键** | 放入 **一半**（`max(1, 数量/2)`） | 取出 **一半**（材料格走共享储物账本，产物格进背包） |
| **Shift+左键** | 放入 **自定义数量 N**（F8 菜单设置，默认 10，1~999） | 取出 **自定义数量 N**（同一设置） |
| **Q / E / F** | 已屏蔽，不产生任何操作 | 已屏蔽，不产生任何操作 |
| **中间箭头格 10–19** | — | 吞掉，无副作用 |

自定义数量只作用于当前点击的那一格：格内不足 N 时取该格全部，不跨格、不自动从箱子补料。

提示栏使用原版 `OperationTipInUI` 渲染，固定显示 4 条明确语义，第 4 条随 F8 设置实时更新：

- 背包侧：`左键 整格放入`｜`右键 放入1个`｜`Shift+右键 放一半`｜`Shift+左键 放入{N}个`
- 设备侧：`左键 整格取出`｜`右键 取出1个`｜`Shift+右键 取一半`｜`Shift+左键 取出{N}个`

## 配置

- 配置文件：`E:\SteamLibrary\steamapps\common\Doloc Town\DTMAPI\config\Local.ProcessingBatchTuner.json`

```json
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

- `BatchPutCount`：Shift+左键单次放入/取出数量（1~999，默认 10），F8 菜单中的「Shift+左键 自定义数量」。
- `ApplyToAllConversionDevices`：是否覆盖全部 11 台转换模式设备（默认 true）；关闭时仅覆盖 DSH 扩展的 4 台。
- `EnableGarbageShredder`：是否把四档操作应用到垃圾分解机（默认 true）。
- `DshProcessingSpeed`：**DSH 并行加工耗时倍率**（1~100，默认 10）。patch `DolocProcessing.Machines.UnitTime` 使返回的 `recipe.CostTime ÷ 倍率`，让大腌制罐 / 大酿酒桶 / 电力烘干箱 / 窖藏架也受加速控制；1 = 原版。酿酒桶 1440 TU 由 24 分钟降至 2.4 分钟，窖藏架最慢配方 8064 TU 由 134 分钟降至约 13.4 分钟。
- `IncludeAllSharedPages`：**共享储物全部页参与批量制作**（默认 true）。patch `DolocSharedStorage.RecipeOpenPatch.Prefix` 的 Postfix，把 `Holding.Contexts[ui].Pages` 的所有页并入 `RecipePanelUiState.inventoriesAround`；由于原版批量数量统计（`MaxAffordScale`）与扣料（`TryCostInputItemsInInventory`）共用该数组，统计与扣料同时覆盖全部页。需配套把 `DSH.DolocTownStorage.cfg` 的 `最多页数` 从 3 调大（已设为 20，备份 `DSH.DolocTownStorage.cfg.bak_20261226`）。
- `EnableHalfOnShiftRightClick`：Shift+右键取半/放半总开关。
- `EnableHalfOnBackpack`：背包侧 Shift+右键放半开关。
- `DebugLog`：打开后输出详细数量日志；关键交互诊断日志始终输出。

## 实现要点

1. **独立补丁**：14 个静态 Harmony 补丁 + 3 个动态补丁（`SlotHandler` 短路、`Machines.UnitTime` 加速、`RecipeOpenPatch` 全页并入），全部位于本地 DLL，不触碰工坊文件。
2. **派生类重写拦截**：`ConversionRecipeUiState` 重写了 `HandleSwapHalfItems`（空实现）与 `HandlePlaceToOtherSide`，直接 patch 派生类方法；基类补丁仅作其它界面兜底。
3. **四档鼠标操作区分**：
   - `DolocButtonComponent.OnPointerDown` 中 `BaseAssistSplitInProgress` 为真时触发 `onAssistLeftClick` / `onAssistRightClick`；
   - `HandlePlaceToOtherSide` 被左键单击与 Shift+左键共用，通过 `DolocAPI.UserInput.BaseAssistSplitInProgress` 区分：假 → 整格，真 → 自定义数量 `BatchPutCount`；
   - 右键走 `HandleSwapOneItem`（1 个），Shift+右键走 `HandleSwapHalfItems`（一半）。
4. **Q/E/F 屏蔽**：`ContainerBaseUiState.HandleInput` 的 Prefix 吞掉 `BaseIsSplitPressed/InProgress`、`BasePutMaxItem`、`BasePutAllItem`，彻底阻断原版 F 键 `PutAll`/`QuickPut` 的丢料路径。
5. **双布局适配、不丢料**：DSH 扩展设备走 10 列 `PerSlotLimit` 分列投放与 `StashMaterial`/`ReturnMaterial` 账本；原版转换设备按配方组 `maxCraftCount` 与 `item.overlay` 分块投放、直接退回背包，并在 `canEditBuffer=false`（设备工作中）时放行原版禁止编辑。所有投放先扣料再核对实际放入量，剩余一律退回背包或箱子（`FarmContainers.PlaceToAny`）。
6. **加载顺序**：官方 `mod_infos.json` 中 `priority = 40`（高于「多洛可储物」的 30），DSH 桥接采用可重试反射。

## 部署与验证

| 项目 | 路径 / 状态 |
|---|---|
| 本地 Mod 目录 | `%LOCALAPPDATA%\RedSawGames\DolocTown\MODS\ProcessingBatchTuner\` |
| 文件 | `Local.ProcessingBatchTuner.dll`、`manifest.json`、`info.json`、`icon.png` |
| 官方启用状态 | `SAVE\mod_infos.json` → `Local.ProcessingBatchTuner`（enabled=true, priority=40），已备份 `mod_infos.json.bak_20261224` |
| 编译 | `.NET SDK 6.0.428 / netstandard2.1`，0 警告 0 错误（v1.2.1，DLL 32768 字节） |

启动游戏后 `DTMAPI/logs/latest.log` 应出现：

```
[Local.ProcessingBatchTuner] 已加载 v1.2.1：补丁 17 成功 / 0 失败；Shift+左键数量=10，DSH 加工速度=×10，垃圾分解机=True，共享储物全页并入=True，取半=True，DSH 桥接=True，Q/E/F 已屏蔽。
```

进入植物分析仪、大腌制罐或垃圾分解机界面，左下角提示栏第 4 条应显示「Shift+左键 放入/取出 10 个」；在 F8 修改数量或 DSH 加工时间倍率后即时生效。

## 回退

在官方 Mod 列表关闭「加工批量操作」，或删除 `MODS\ProcessingBatchTuner` 目录即可完全恢复「多洛可储物」原行为；`mod_infos.json` 备份为 `mod_infos.json.bak_20261224`。
