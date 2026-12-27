# 加工批量操作 / Processing Batch Tuner

官方 ID：`Local.ProcessingBatchTuner`　|　版本：1.2.1　|　框架：DTMAPI 0.7.7+

## 中文

为全部 11 台转换模式加工设备与垃圾分解机提供四档鼠标操作：左键整格、右键 1 个、Shift+右键一半、Shift+左键自定义数量（默认 10，F8 可调）。左下角原生操作提示栏同步显示当前语义；Q/E/F 已屏蔽以防原版 `QuickPut` 丢料。

另提供「多洛可储物」并行加工耗时倍率（默认 10）与「共享储物全部页参与批量制作」修复，不修改原工坊 DLL。

编译：`dotnet build -c Release`，产物为 `bin/Release/Local.ProcessingBatchTuner.dll`。完整说明见 [中文文档](../../docs/ProcessingBatchTuner-zh.md)、[English](../../docs/ProcessingBatchTuner-en.md) 与 [根目录 README](../../README.md)。

## English

Four-tier mouse controls for all 11 conversion-mode machines plus the garbage shredder: left click = whole slot, right click = 1 item, Shift+Right Click = half, Shift+Left Click = configurable amount (default 10, F8 adjustable). Native operation tip bar stays in sync; Q/E/F are blocked to prevent vanilla `QuickPut` item loss. Also adds a configurable DSH parallel processing speed multiplier (default 10) and merges all shared-storage pages into batch crafting. No original workshop DLL is modified.

Build with `dotnet build -c Release`. See [English Guide](../../docs/ProcessingBatchTuner-en.md), [中文文档](../../docs/ProcessingBatchTuner-zh.md) and [root README](../../README.md).
