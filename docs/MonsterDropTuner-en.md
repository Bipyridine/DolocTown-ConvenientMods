# Monster Drop Tuner · English Guide

Official ID: `Local.MonsterDropTuner` · Version 1.0.1 · Framework: DTMAPI 0.7.7+

## Features

- Independent monster loot multiplier (default 10) with optional per-item overrides (`ItemMultipliers`) and drop-weight tuning (`WeightMultipliers` / `WeightOverrides`, relative probability).
- **Tool-multiplier bleed fix**: Doloc Town QoL patches every `ItemSpawnInfo.SpawnItems` overload using a 0.4-second tool-context window, without distinguishing drop source. Monster drops share that entry point (`Monster.InvokeDropLib → DolocAPI.SpawnMonsterDropItems → GuaranteedManager.SpawnMonsterDropItems → SpawnItems`), so defeating an enemy while gathering accidentally doubled its loot. This mod temporarily expires `DolocTools.Patches.ToolContext.LastToolAt / LastToolId` during monster drops and restores them immediately afterwards.
- Scope is thread-local (`[ThreadStatic]`); gathering drops are completely unaffected.

## Patch targets

| Target | Type | Purpose |
|---|---|---|
| `GuaranteedManager.SpawnMonsterDropItems(Monster)` | Prefix / Postfix | Enter monster-drop scope, suppress tool context, apply/restore temporary weight overrides |
| `ItemSpawnInfo.SpawnItems(int, int, Func<ItemSpawnData,bool>, string)` | Postfix | Apply independent global / per-item multipliers only within monster-drop scope |

Note: only the `(int, int, ...)` overload is patched because it internally calls the `(int, ...)` overload; patching both would square the multiplier.

## Configuration (`DTMAPI/config/Local.MonsterDropTuner.json`)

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

| Key | Description |
|---|---|
| `GlobalMultiplier` | Monster loot multiplier (1.0 = vanilla, default 10.0) |
| `SuppressToolMultiplierOnMonsterDrop` | Block gathering-tool multiplier bleed |
| `ItemMultipliers` | Per-item ID multiplier overrides |
| `StackGlobalWithItem` | If true, multiply `GlobalMultiplier × ItemMultipliers`; otherwise per-item overrides global |
| `WeightMultipliers` / `WeightOverrides` | Relative drop probability using the vanilla `SpawnData.SpawnWeight` field; `MinCount` guarantees and `Ceiling` caps still apply |
| `DebugLog` | Log exact `itemName` for each monster drop to help build item ID lists |

## Installation & notes

- Place `Local.MonsterDropTuner.dll`, `manifest.json`, `info.json` in `%LOCALAPPDATA%\RedSawGames\DolocTown\MODS\MonsterDropTuner\` and enable `Local.MonsterDropTuner` in `SAVE\mod_infos.json` while the game is closed (recommended priority 99).
- Set `DebugLog: true` and defeat any enemy to see `[Local.MonsterDropTuner] 敌人掉落 <itemName>: ...` in `DTMAPI/logs/latest.log`.
- The tool-context suppression uses reflection into Doloc Town QoL internals; if that mod is refactored, multipliers and weights still work and a notice is logged.
- See [NOTICE.md](../NOTICE.md) for third-party credits and exact patch locations.
