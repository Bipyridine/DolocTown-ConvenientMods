# Processing Batch Tuner · English Guide

Official ID: `Local.ProcessingBatchTuner` · Version 1.2.1 · Framework: DTMAPI 0.7.7+

## Features

Covers all 11 `use_conversion_mode=true` conversion machines (Plant Data Analyzer, Gene Extractor, Seed Compactor, Grinder, Brewing Barrel, Pickling Jar, Drying Box, Large Brewing Barrel, Large Pickling Jar, Electric Drying Box, Aging Rack) plus the Garbage Shredder.

| Input | Backpack side | Machine side |
|---|---|---|
| Left click | Deposit whole slot | Withdraw whole slot |
| Right click | Deposit 1 item | Withdraw 1 item |
| Shift + Right click | Deposit half (`max(1, count/2)`) | Withdraw half |
| Shift + Left click | Deposit `BatchPutCount` items | Withdraw `BatchPutCount` items |
| Q / E / F | Blocked (prevents vanilla `QuickPut` item loss) | Blocked |

The native operation tip bar displays all four actions. The 4th line updates immediately when `BatchPutCount` changes in the F8 menu.

**DSH processing speed**: Doloc Town Shared Storage runs its own parallel timer for 4 expanded machines using `recipe.CostTime` directly as seconds, bypassing all speed mods. `DshProcessingSpeed` divides that value (default 10; 1 = vanilla). Example: a 1440 TU brewing recipe drops from 24 min to 2.4 min; the slowest 8064 TU aging recipe drops from 134 min to ~13.4 min.

**All shared-storage pages in batch crafting**: Shared Storage moves up to `PageSize × MaxPages` (default `40 × 3 = 120`) item groups into a virtual backpack, and the cooking panel only added the *current page* to `inventoriesAround`. This patch merges all pages (`Holding.Contexts[ui].Pages`) into `inventoriesAround`, which both `MaxAffordScale` and `TryCostInputItemsInInventory` use, so statistics and deduction stay consistent. Raise `最多页数` in `DSH.DolocTownStorage.cfg` (recommended 20) to benefit fully.

## Configuration (`DTMAPI/config/Local.ProcessingBatchTuner.json`)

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

| Key | Description |
|---|---|
| `BatchPutCount` | Shift+Left Click amount (1~999, default 10) |
| `ApplyToAllConversionDevices` | Apply to all 11 conversion machines; if false, only the 4 DSH-expanded ones |
| `EnableGarbageShredder` | Enable the four-tier controls on the garbage shredder |
| `DshProcessingSpeed` | Divisor for DSH parallel processing time (1~100, default 10) |
| `IncludeAllSharedPages` | Merge all shared-storage virtual pages into batch crafting |
| `EnableHalfOnShiftRightClick` / `EnableHalfOnBackpack` | Half-stack controls |
| `DebugLog` | Verbose logging; key interaction traces are always logged |

## Notes

- Place `Local.ProcessingBatchTuner.dll`, `manifest.json`, `info.json` in `%LOCALAPPDATA%\RedSawGames\DolocTown\MODS\ProcessingBatchTuner\` and enable `Local.ProcessingBatchTuner` in `SAVE\mod_infos.json` while the game is closed.
- Keep priority above Doloc Town Shared Storage (e.g. 40 > 30).
- Shared Storage's F8 "Max Pages" slider caps at 6; edit `DSH.DolocTownStorage.cfg` directly for higher values.
- Materials are deducted before placement and any remainder is returned to backpack or box; material-slot withdrawals go through DSH's origin ledger.
- See [NOTICE.md](../NOTICE.md) for third-party credits and exact patch locations.
