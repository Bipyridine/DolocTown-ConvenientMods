# 敌人掉落调节器 / Monster Drop Tuner

官方 ID：`Local.MonsterDropTuner`　|　版本：1.0.1　|　框架：DTMAPI 0.7.7+

## 中文

以独立 DLL + Harmony 增量补丁实现：

- 敌人掉落全局倍率（默认 10）与按物品 ID 单独倍率、按权重调整（相对概率）；
- 在敌人掉落作用域内临时屏蔽「多洛可优化」的工具上下文，切断采集工具倍率对敌人掉落的串扰，退出后立即恢复；
- 作用域隔离，采集掉落完全不受影响。

编译：`dotnet build -c Release`，产物为 `bin/Release/Local.MonsterDropTuner.dll`。完整说明见 [中文文档](../../docs/MonsterDropTuner-zh.md)、[English](../../docs/MonsterDropTuner-en.md) 与 [根目录 README](../../README.md)。

## English

Standalone DLL + Harmony incremental patches:

- Independent monster loot multiplier (default 10) with per-item overrides and relative drop-weight tuning;
- Temporarily suppresses Doloc Town QoL's tool context during monster drops to block the gathering-tool multiplier bleed, restoring it immediately afterwards;
- Thread-local scope keeps gathering drops untouched.

Build with `dotnet build -c Release`. See [English Guide](../../docs/MonsterDropTuner-en.md), [中文文档](../../docs/MonsterDropTuner-zh.md) and [root README](../../README.md).
