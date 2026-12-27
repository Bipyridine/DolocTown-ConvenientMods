# 多洛可小镇 · 敌人掉落调节器 使用说明

> English version: [MonsterDropTuner-en.md](MonsterDropTuner-en.md)

- 版本：1.0.1（默认敌人 10 倍掉落）　|　UniqueID：`Local.MonsterDropTuner`
- 编译：.NET SDK 6.0.428 / netstandard2.1，`dotnet build -c Release`，0 警告 0 错误
- 依据：2026-12-23 20:50 最新启动日志 + `DSH.DolocTownQoL` 1.0.6 反编译 + 游戏本体 `Assembly-CSharp.dll` 反编译

---

## 一、串扰根因（已由代码证实）

`多洛可优化`（3853435785）的采集工具倍率实现位于 `DolocTools.DropSpawnInstaller`：

- 它对 `ItemSpawnInfo.SpawnItems` 的**全部重载**打 Postfix；
- 判定条件只是 `ToolContext.IsActive`（`Time.time - LastToolAt < 0.4f`）+ 工具名前缀（铜/铁/钢/金/钛）；
- 只要 0.4 秒内挥过工具，这期间**任何**经由 `ItemSpawnInfo.SpawnItems` 生成的掉落都会被 `itemCount *= 工具倍率`。

而游戏本体的敌人掉落路径是：

```
Monster.Kill()
  → Monster.InvokeDropLib()
    → DolocAPI.SpawnMonsterDropItems(this)
      → GuaranteedManager.SpawnMonsterDropItems(monster)
        → dropSpawnEntry.SpawnLut_Ref.SpawnItems(min, max, filter)   ← 命中 DSH 补丁
        → dropItemHost.CreateDropItemAnimated(array, ...)
```

敌人掉落与采集掉落共用 `ItemSpawnInfo.SpawnItems`，因此"一边采集一边击败敌人"时，敌人掉落被误乘工具倍率。这与你的观察完全一致。

---

## 二、Mod 实现方案

挂钩三个点，全部不修改游戏或工坊 Mod 文件：

| 补丁 | 目标方法 | 作用 |
|---|---|---|
| Prefix / Postfix | `GuaranteedManager.SpawnMonsterDropItems(Monster)` | 进入敌人掉落作用域；临时屏蔽 DSH 的 `ToolContext`（反射 `LastToolAt/LastToolId` 并恢复）；临时调整掉落表权重并恢复；退出作用域 |
| Postfix | `ItemSpawnInfo.SpawnItems(int, Func<ItemSpawnData,bool>, string)` | 仅在敌人掉落作用域内应用独立倍率 |
| Postfix | `ItemSpawnInfo.SpawnItems(int, int, Func<ItemSpawnData,bool>, string)` | 同上（敌人掉落实际走此重载） |

关键设计：

- **F8 配置页**：已注册 `IDtmConfigMenuApi`，可在游戏内 F8「Mod 配置 → 敌人掉落调节器」直接调整敌人掉落倍率、屏蔽开关与调试日志，改动即时写入配置；
- **作用域隔离**：`[ThreadStatic]` 计数器标记"当前处于敌人掉落"，采集掉落完全不受影响；
- **串扰屏蔽**：敌人掉落期间临时将 DSH 的 `LastToolAt=-999f`、`LastToolId=null`，使 `ToolContext.IsActive=false`，DSH 直接跳过；退出后立即恢复原值；
- **权重调整可还原**：只在该次敌人掉落期间修改 `SpawnData.SpawnWeight`，结束后恢复，不污染全局配置表，也不影响采集掉落表；
- **保底掉落不受倍率影响**：游戏保底机制（`GetGuaranteedIds`）单独发放 1 个物品，不经过 `SpawnItems`，保持原版逻辑。

---

## 三、配置文件

路径：`E:\SteamLibrary\steamapps\common\Doloc Town\DTMAPI\config\Local.MonsterDropTuner.json`

```json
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

字段说明：

| 字段 | 说明 |
|---|---|
| `Enabled` | 总开关 |
| `SuppressToolMultiplierOnMonsterDrop` | 屏蔽"多洛可优化"采集工具倍率对敌人掉落的串扰。**默认开启**，即使倍率设为 1.0 也能消除串扰 |
| `GlobalMultiplier` | 敌人掉落全局倍率，**默认 10.0（10 倍）**；1.0 = 原版，0 = 不掉随机物 |
| `StackGlobalWithItem` | `false`（默认）：单物品倍率覆盖全局；`true`：全局 × 单物品 |
| `ItemMultipliers` | 按物品 ID 设置敌人掉落倍率，如 `{"item_scrap": 3.0}` |
| `WeightMultipliers` | 按物品 ID 调整掉落表权重，如 `{"item_rare": 2.5}` 表示相对权重 ×2.5；`0` 表示不再随机掉出 |
| `WeightOverrides` | 直接覆盖权重绝对值，优先级高于 `WeightMultipliers` |
| `DebugLog` | 开启后在 DTMAPI 日志打印每次敌人掉物的 `itemName` 与倍率，便于确定物品 ID |

### 概率调整的说明

游戏用**累积权重加权随机**（`ISpawnLut.SpawnInternal`）分配掉落：每个条目先发 `MinCount`，剩余次数按 `SpawnWeight` 加权抽取。因此：

- 修改 `SpawnWeight` 即直接改变该物品在掉落池中的相对概率，属于**原版机制的原生参数**，实现可靠；
- 由于存在 `MinCount` 保底与 `Ceiling` 上限，权重不是"独立百分比概率"，但在原版模型下这是唯一且正确的概率控制方式；
- 想精确定位物品 ID：把 `DebugLog` 设为 `true`，打一次敌人，从 `DTMAPI/logs/latest.log` 中读取 `[Local.MonsterDropTuner] 敌人掉落 <itemName>: ...`。

### 配置示例

```json
{
  "Enabled": true,
  "SuppressToolMultiplierOnMonsterDrop": true,
  "GlobalMultiplier": 2.0,
  "StackGlobalWithItem": false,
  "ItemMultipliers": { "rare_core": 5.0 },
  "WeightMultipliers": { "rare_core": 2.0, "common_scrap": 0.5 },
  "WeightOverrides": {},
  "DebugLog": true
}
```

效果：敌人随机掉落整体 ×2，`rare_core` 单独 ×5（不叠加全局），权重 ×2（相对概率提高），`common_scrap` 权重减半；采集资源倍率不受任何影响。

---

## 四、部署位置与验证

| 项目 | 路径 |
|---|---|
| 源码与工程 | `<源码目录>\MonsterDropTuner\` |
| 编译产物 | `...\Local.MonsterDropTuner\bin\Release\Local.MonsterDropTuner.dll` |
| 已部署 Mod | `%LOCALAPPDATA%\RedSawGames\DolocTown\MODS\MonsterDropTuner\`（含 `info.json` + `manifest.json` + `icon.png` + DLL） |
| 启用状态 | `...\DolocTown\SAVE\mod_infos.json` 已登记 `Local.MonsterDropTuner`（enabled=true, priority=99） |
| 配置备份 | `...\DolocTown\SAVE\mod_infos.json.bak_20261223`、`mod_infos.json.bak_20261223_2151` |

### 官方模组管理器支持（第二版修正）

游戏官方 `ModManager.ReloadMods()` 只扫描 `MODS` 下每个子目录的 `info.json`（`ModManifest` 格式：`name/author/version/description/tags/localized_name/localized_description`），并自动把本地 Mod 的官方 ID 定为 `Local.<目录名>`。首版仅放了 DTMAPI 的 `manifest.json`，导致官方不识别该目录，进而在游戏运行时把 `mod_infos.json` 中的启用条目清除，DTMAPI 列表便显示"重启后停用"。

补齐 `info.json`（并配 `icon.png`）后：

- 官方「Mod 列表」中会显示「敌人掉落调节器 1.0.0」，可直接在官方界面启用/停用与调整优先级；
- 官方 ID `Local.MonsterDropTuner` 与 DTMAPI `ModScanner` 的 `Local.<目录名>` 规则一致，DTMAPI 列表同步显示"运行中"；
- `mod_infos.json` 已重新登记 `enabled: true`（游戏未运行时修改，避免退出覆盖）。

验证步骤：

1. 启动游戏，打开 `DTMAPI/logs/latest.log`，确认出现 `[Local.MonsterDropTuner] 已加载 v1.0.1：补丁 2 成功 / 0 失败；敌人全局倍率=10`；
2. 在 Mod 页面（`F8`）确认「敌人掉落调节器」已启用；
3. 设置 `GlobalMultiplier` 与 `DebugLog=true` 后，一边用工具采集、一边击败敌人，观察日志中敌人掉物的倍率是否等于你设定值而非工具倍率；
4. 确认普通采集掉落仍按"多洛可优化"的铜/铁/钢/金/钛倍率正常翻倍。

---

## 五、约束与风险

- 本 Mod 通过反射访问 `DolocTools.ToolContext`；若"多洛可优化"后续大版本重构该内部字段，串扰屏蔽会失效，但敌人独立倍率与权重功能仍可用（日志会给出提示）。
- `mod_infos.json` 已备份；如需回退，关闭游戏后将备份覆盖回去并删除 `MODS\MonsterDropTuner` 目录即可。
- 本次未改动任何工坊 Mod 文件或游戏本体文件，仅新增本地 Mod 与一条启用登记。
