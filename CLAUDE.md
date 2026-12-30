# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

Windows 托盘常驻站立提醒工具（.NET 8 WinForms，`net8.0-windows`，无主窗口）。核心循环：计时 50 分钟 → 置顶弹窗 → 站立 15 分钟 → 重新计时；午休窗口（默认 12:00–14:00）停摆。需求与技术方案见 `docs/需求文档.md`、`docs/技术方案.md`，代码注释、日志、文档均为中文，保持一致。

## Commands

```bash
dotnet build                                                      # 构建整个解决方案
dotnet test                                                       # 运行全部 xUnit 测试
dotnet test --filter "FullyQualifiedName~ScheduleCalculatorTests" # 运行单个测试类
dotnet publish src/FlyStandupReminder -c Release -o publish       # 发布（框架依赖，publish/ 已 gitignore）
```

目标框架为 `net8.0-windows`，只能在 Windows 上构建/运行。

## Architecture

分层刻意简单：**纯逻辑核心 + 薄 UI 壳**，可测性靠依赖注入而非 mock 框架。

- `ReminderEngineCore` — 提醒节奏状态机（`Timing / Standing / Paused`），是全项目核心。构造时注入 `Func<DateTime>` 时钟与 `Func<ReminderConfig>` 配置提供者，每秒由外部调用 `Tick()` 推进状态；通过事件 `RemindDue` / `StandupClosed` / `ConfigFellBack` 通知 UI。不含任何 WinForms 依赖。
- `ScheduleCalculator` — 纯函数时刻计算：首次提醒 = 开机 + 间隔；候选时刻落入午休窗口 `[LunchStart, LunchEnd)` 则顺延到午休结束再加间隔（`DeferIfInLunch`）。所有时刻规则的边界行为都在这里。
- `ReminderConfig` — 不可变 record，`Default` 既是默认配置也是异常回退来源。
- `ConfigStore` — 静态加载器，三档回退语义：文件缺失 → 写模板返回默认（不算异常）；JSON 损坏 → 整体回退；单字段非法 → 仅该字段回退并置 `LastLoadFellBack`。`Current` / `LastLoadFellBack` 是静态属性，UI 借此做气泡提示去重。
- `TrayController`（`ApplicationContext`）— 应用宿主：NotifyIcon 托盘 + 1 秒 WinForms Timer 驱动 `_engine.Tick()`。接线引擎事件：弹窗、关窗、配置回退气泡、暂停/恢复联动弹窗倒计时、开机自启开关；启动时默认注册开机自启（`StartupRegistry.EnsureEnabled`，手动关闭过则豁免，新版本换目录自动指向新 exe）。Tick 与日志均有 try/catch——常驻工具单次异常不得终止进程。
- `StandupForm` — 无边框 TopMost 弹窗，右下角（有扩展屏时弹在第一个扩展屏工作区右下角，选屏规则在 `PopupScreenPlanner`），倒计时归零自动关闭，「知道了」手动关闭。
- `StartupRegistry` — HKCU Run 键读写（路径带引号防空格解析问题），失败上抛由托盘转气泡。
- `RunLogger` — `logs/yyyy-MM-dd.log` 按天滚动，保留 30 天，写日志失败静默。
- `Program` — 命名互斥体单实例；`BaseDir`/`ConfigPath` 以 exe 目录为根（config.json 与程序同目录，**每轮触发前重读**实现热更新）。

暂停语义：`Pause()` 记录剩余时间，`Resume()` 从剩余时间接续（计时期与站立期都支持）。

## Tests

`tests/FlyStandupReminder.Tests`（xUnit）只覆盖纯逻辑层：配置回退（`ReminderConfigTests`/`ConfigStore`）、时刻计算（`ScheduleCalculatorTests`）、引擎状态机（`ReminderEngineCoreTests`，注入假时钟）、日志（`RunLoggerTests`）、注册表（`StartupRegistryTests`）。UI 层（TrayController/StandupForm）无测试——改时刻规则、状态流转时先改/加核心层测试。
