# fly-standup-reminder 桌面站立提醒

长时间伏案工作缺乏起身活动。本工具常驻系统托盘，按固定节奏提醒用户站起来活动 15 分钟，循环往复。

## 节奏规则

**计时 50 分钟 → 置顶弹窗提醒 → 站立 15 分钟 → 重新计时**，全天循环至关机。

- 首次提醒 = 开机时刻 + 50 分钟（结果落午休窗口则顺延到午休结束后）
- 午休窗口（默认 12:00–14:00）不提醒、不计时
- 弹窗弹出后点「我知道了」才开始 15 分钟站立倒计时，倒计时结束自动关闭；点「重新开始计时」视为已坐下，跳过站立期直接重新计时；带系统提示音（可关）
- 睡眠/休眠唤醒不算重新开机，唤醒后已错过立即补弹

## 使用

1. 目标机器需安装 [.NET 8 桌面运行时](https://dotnet.microsoft.com/download/dotnet/8.0)（.NET Desktop Runtime 8，含 WinForms）
2. 运行 `FlyStandupReminder.exe`（首次运行自动生成 `config.json`）
3. 托盘右键菜单：暂停/恢复、开机自启开关、立即退出

## 配置（config.json，改完无需重启）

```json
{
  "lunchStart": "12:00",
  "lunchEnd": "14:00",
  "intervalMinutes": 50,
  "standMinutes": 15,
  "soundEnabled": true,
  "message": "该站起来活动 15 分钟啦"
}
```

## 开发

```bash
dotnet build
dotnet test          # xUnit 单元测试（配置/时刻计算/日志/注册表/状态机）
dotnet publish src/FlyStandupReminder -c Release -o publish
```

技术方案与需求文档见本仓库 `docs/` 目录（`技术方案.md`、`需求文档.md`）。
