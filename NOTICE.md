# 第三方作品署名与补丁位置说明 / Third-Party Credits & Patch Locations

## 中文说明

本仓库仅包含原创的 DTMAPI 本地补丁源码与文档，**不分发、不复制、不重新打包**任何游戏本体、DTMAPI 框架或 Steam 创意工坊 Mod 的源代码与二进制文件。所有 Harmony 补丁均在游戏运行时以增量方式注入，不修改原始 DLL。

### 一、引用的创意工坊 Mod 与作者

| Mod 名称 | 作者 | 创意工坊链接 | 本仓库涉及版本 | 关系 |
|---|---|---|---|---|
| 多洛可储物（DSH.DolocTownStorage） | DSH | https://steamcommunity.com/sharedfiles/filedetails/?id=3853435699 | 1.0.2 ~ 1.0.3 | 运行时 Harmony 补丁 + 运行时调用其公开桥接方法 |
| 多洛可优化（DSH.DolocTownQoL） | DSH | https://steamcommunity.com/sharedfiles/filedetails/?id=3853435785 | 1.0.6 / 1.0.11 | 运行时临时屏蔽其工具上下文静态字段（仅敌人掉落期间） |
| Doloc QoL Tweaks（Local.DolocInstantCraft） | looking for egirl | https://steamcommunity.com/sharedfiles/filedetails/?id=3808503458 | 0.5.3 | 无直接补丁，仅作共存验证 |
| Better Recipes / 更好菜谱（DshAllRecipes） | 塞尔达高手 | https://steamcommunity.com/sharedfiles/filedetails/?id=3852434279 | 0.3.3 | 无直接补丁，仅作共存验证 |
| DTMAPI | Yuuka | https://steamcommunity.com/sharedfiles/filedetails/?id=3743016467 | 0.7.7+ | 框架依赖（`DtmMod`、`IDtmHelper`、`IDtmConfigMenuApi`、`IManifest`） |

游戏本体：《多洛可小镇》（RedSawGames），Steam App ID 2285550，https://store.steampowered.com/app/2285550/ 。仅在本地编译时引用其 `Assembly-CSharp.dll` 作为类型参考，未随仓库分发。

### 二、具体补丁位置与修改内容

#### 2.1 加工批量操作（ProcessingBatchTuner）

针对 **多洛可储物**（作者 DSH，工坊 3853435699）：

| 目标类型与方法 | 补丁类型 | 修改内容 |
|---|---|---|
| `DolocProcessing.SlotHandler.Handle(ContainerBaseUiState, int)` | Prefix（短路） | 本 Mod 已处理半份/单件交互时返回 `true` 并跳过原方法，避免 DSH 再执行一次整格 `Take` |
| `DolocProcessing.Machines.UnitTime(IRecipe)` | Postfix | 将返回的 `recipe.CostTime` 除以可配置倍率（默认 10），加速 DSH 扩展的 4 台设备并行加工；设为 1 即恢复原版 |
| `DolocSharedStorage.RecipeOpenPatch.Prefix(RecipePanelUiState)` | Postfix | 把 `Holding.Contexts[ui].Pages` 的全部假背包页并入 `RecipePanelUiState.inventoriesAround`，修复烹饪面板批量制作只统计当前页导致靠后箱子原料不可用的问题 |

运行时调用（非补丁，仅借用 DSH 既有能力以保持行为一致）：
- `DolocSharedStorage.ProcessingBridge.ReturnMaterial` / `StashMaterial`：材料退回时保持共享储物账本与来源一致；
- `DolocSharedStorage.FarmContainers.PlaceToAny`：投放失败时退回箱子，避免物品丢失。

针对游戏本体 `Assembly-CSharp.dll`：

| 目标类型与方法 | 补丁类型 | 修改内容 |
|---|---|---|
| `ConversionRecipeUiState.HandleSwapHalfItems` / `HandlePlaceToOtherSide` / `GetTipInBackpack` / `GetTipInContainer` | Prefix / Postfix | 将 11 台转换模式加工设备统一为四档鼠标操作，并同步更新原生操作提示栏 |
| `GarbageShredderUiState.HandleSwapHalfItems` / `HandleSwapOneItem` / `HandlePlaceToOtherSide` / `OnBackpackItemClick` / `OnContainerItemClick` / `GetTipInBackpack` / `GetTipInContainer` | Prefix / Postfix | 将同一四档操作拓展到垃圾分解机，保留装备脏数据清理 |
| `ContainerBaseUiState.HandleSwapHalfItems` / `HandleSwapOneItem` / `HandlePlaceToOtherSide` / `HandleInput` | Prefix（高优先级） | 处理非重写路径、屏蔽 Q/E/F 快捷键以避免原版 `QuickPut` 丢料 |

#### 2.2 敌人掉落调节器（MonsterDropTuner）

针对 **多洛可优化**（作者 DSH，工坊 3853435785）：

| 目标类型与字段 | 操作 | 修改内容 |
|---|---|---|
| `DolocTools.Patches.ToolContext.LastToolAt` / `LastToolId` | 运行时临时改写并恢复 | 仅在敌人掉落作用域内将工具上下文置为过期，切断采集工具倍率对敌人掉落的串扰；退出作用域即恢复原值，不修改任何 DLL |

针对游戏本体 `Assembly-CSharp.dll`：

| 目标类型与方法 | 补丁类型 | 修改内容 |
|---|---|---|
| `GuaranteedManager.SpawnMonsterDropItems(Monster)` | Prefix / Postfix | 标记敌人掉落作用域、屏蔽工具串扰、临时调整并恢复敌人掉落表权重 |
| `ItemSpawnInfo.SpawnItems(int, int, Func<ItemSpawnData,bool>, string)` | Postfix | 仅在敌人掉落作用域内应用独立的全局/单物品掉率倍率 |

### 三、许可声明

本仓库原创代码与文档采用 **MIT License**（见 `LICENSE`）。上述第三方 Mod 与游戏本体的版权、商标与许可归各自权利人所有；本仓库不主张其权利，也不改变其许可条款。使用前请自行订阅并遵守各原 Mod 的发布页说明。本仓库不含任何旨在绕过付费、在线验证或反作弊机制的代码。

---

## English

This repository contains only original DTMAPI patch source code and documentation. It **does not distribute, copy, or repackage** the game, DTMAPI, or any Steam Workshop mod's source or binaries. All Harmony patches are applied incrementally at runtime; original DLLs are never modified.

### Referenced Workshop mods and authors

| Mod | Author | Workshop URL | Versions referenced | Relationship |
|---|---|---|---|---|
| Doloc Town Shared Storage (DSH.DolocTownStorage) | DSH | https://steamcommunity.com/sharedfiles/filedetails/?id=3853435699 | 1.0.2 ~ 1.0.3 | Runtime Harmony patches + calls to its public bridge methods |
| Doloc Town QoL (DSH.DolocTownQoL) | DSH | https://steamcommunity.com/sharedfiles/filedetails/?id=3853435785 | 1.0.6 / 1.0.11 | Temporary suppression of tool-context static fields, only during monster drops |
| Doloc QoL Tweaks (Local.DolocInstantCraft) | looking for egirl | https://steamcommunity.com/sharedfiles/filedetails/?id=3808503458 | 0.5.3 | No direct patch; coexistence only |
| Better Recipes (DshAllRecipes) | 塞尔达高手 | https://steamcommunity.com/sharedfiles/filedetails/?id=3852434279 | 0.3.3 | No direct patch; coexistence only |
| DTMAPI | Yuuka | https://steamcommunity.com/sharedfiles/filedetails/?id=3743016467 | 0.7.7+ | Framework dependency |

The base game is *Doloc Town* by RedSawGames (Steam App ID 2285550, https://store.steampowered.com/app/2285550/ ). `Assembly-CSharp.dll` is referenced locally at compile time only and is not distributed.

### Exact patch targets

**ProcessingBatchTuner** → *Doloc Town Shared Storage* (DSH, id 3853435699):
- `DolocProcessing.SlotHandler.Handle(ContainerBaseUiState, int)` — Prefix short-circuit so already-handled half/one-item actions are not repeated as whole-stack `Take`.
- `DolocProcessing.Machines.UnitTime(IRecipe)` — Postfix dividing `recipe.CostTime` by a configurable speed multiplier (default 10; 1 = vanilla).
- `DolocSharedStorage.RecipeOpenPatch.Prefix(RecipePanelUiState)` — Postfix merging all `Holding.Contexts[ui].Pages` pages into `RecipePanelUiState.inventoriesAround`, fixing batch crafting ignoring materials in later boxes.
- Runtime calls (not patches): `ProcessingBridge.ReturnMaterial` / `StashMaterial` to preserve the shared-storage origin ledger, and `FarmContainers.PlaceToAny` to avoid item loss.

**ProcessingBatchTuner** → game assembly: `ConversionRecipeUiState` (HandleSwapHalfItems, HandlePlaceToOtherSide, GetTipInBackpack, GetTipInContainer), `GarbageShredderUiState` (HandleSwapHalfItems, HandleSwapOneItem, HandlePlaceToOtherSide, OnBackpackItemClick, OnContainerItemClick, GetTipInBackpack, GetTipInContainer), and `ContainerBaseUiState` (HandleSwapHalfItems, HandleSwapOneItem, HandlePlaceToOtherSide, HandleInput).

**MonsterDropTuner** → *Doloc Town QoL* (DSH, id 3853435785): temporarily expires `DolocTools.Patches.ToolContext.LastToolAt` / `LastToolId` during monster drops and restores them immediately afterwards.

**MonsterDropTuner** → game assembly: `GuaranteedManager.SpawnMonsterDropItems(Monster)` (Prefix/Postfix scope, tool-context suppression, temporary weight overrides) and `ItemSpawnInfo.SpawnItems(int, int, Func<ItemSpawnData,bool>, string)` (Postfix applying independent monster drop multipliers).

### License

Original code and docs are licensed under [MIT](LICENSE). All third-party copyrights and trademarks remain with their respective owners. No paywall, online-check or anti-cheat bypass code is included.
