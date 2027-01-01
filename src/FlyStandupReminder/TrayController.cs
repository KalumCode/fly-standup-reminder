namespace FlyStandupReminder;

/// <summary>
/// 应用宿主：托盘常驻 + 引擎/弹窗/日志接线。
/// 右键菜单：暂停/恢复、开机自启开关、立即退出。
/// </summary>
public sealed class TrayController : ApplicationContext
{
    private readonly RunLogger _logger = new(Program.BaseDir);
    private readonly ReminderEngineCore _engine;
    private readonly NotifyIcon _tray;
    private readonly Icon _appIcon;
    private readonly System.Windows.Forms.Timer _tick;
    private readonly ToolStripMenuItem _pauseItem = new("暂停");
    private readonly ToolStripMenuItem _startupItem = new("开机自启") { Checked = false };
    private StandupForm? _form;
    private DateTime _lastFallbackToastDate = DateTime.MinValue;

    public TrayController()
    {
        _engine = new ReminderEngineCore(
            clock: () => DateTime.Now,
            configProvider: () => ConfigStore.Load(Program.ConfigPath),
            configFellBackProbe: () => ConfigStore.LastLoadFellBack);
        _engine.RemindDue += OnRemindDue;
        _engine.StandupClosed += OnStandupClosed;
        _engine.ConfigFellBack += OnConfigFellBack;

        _startupItem.ImageScaling = ToolStripItemImageScaling.None;
        _startupItem.Click += (_, _) => ToggleStartup();
        RefreshStartupItem();
        EnsureStartupOnLaunch();

        _pauseItem.Click += (_, _) => TogglePause();

        var exitItem = new ToolStripMenuItem("立即退出");
        exitItem.Click += (_, _) => ExitApplication();

        _appIcon = LoadAppIcon();

        _tray = new NotifyIcon
        {
            Icon = _appIcon,
            Visible = true,
            Text = "桌面站立提醒",
            ContextMenuStrip = new ContextMenuStrip(),
        };
        _tray.ContextMenuStrip.Items.AddRange(
            [_pauseItem, _startupItem, exitItem]);

        _engine.Start();
        _logger.Log($"程序启动，首次提醒 {_engine.NextReminderAt:HH:mm}");
        RefreshTooltip();

        _tick = new System.Windows.Forms.Timer { Interval = 1000 };
        _tick.Tick += (_, _) =>
        {
            try
            {
                _engine.Tick();
                RefreshTooltip();
            }
            catch (Exception ex)
            {
                // 常驻工具：单次异常不得终止进程
                _logger.Log($"Tick 异常：{ex.Message}");
            }
        };
        _tick.Start();

        _logger.Cleanup();
    }

    /// <summary>
    /// 加载内嵌的应用图标（assets/icons/app.ico，随程序集嵌入）；
    /// 加载失败回退系统默认图标，保证常驻工具不因图标问题中断启动。
    /// </summary>
    private static Icon LoadAppIcon()
    {
        try
        {
            var asm = typeof(TrayController).Assembly;
            using var stream = asm.GetManifestResourceStream($"{asm.GetName().Name}.app.ico");
            return stream is null ? SystemIcons.Application : new Icon(stream);
        }
        catch
        {
            return SystemIcons.Application;
        }
    }

    private void OnRemindDue()
    {
        var cfg = ConfigStore.Current;
        var form = new StandupForm(cfg, TimeSpan.FromMinutes(cfg.StandMinutes));
        form.Acknowledged += () =>
        {
            _engine.AcknowledgeStandup(); // 引擎进入站立期，站立结束后自动排下轮提醒
            _logger.Log("已确认，开始站立倒计时");
        };
        form.StandupEnded += restart =>
        {
            _form = null;
            if (restart)
            {
                _engine.RestartTiming(); // 「重新开始计时」：视为坐下，跳过站立期
            }
        };
        _form = form;
        form.Show();
        _logger.Log($"提醒弹出，待确认（确认后站立 {cfg.StandMinutes} 分钟）");
    }

    private void OnStandupClosed(TimeSpan duration, bool auto)
    {
        var action = auto ? "站立结束(自动)" : "重新计时(坐下)";
        _logger.Log(
            $"{action}，弹窗历时 {duration:mm\\:ss}，下轮提醒 {_engine.NextReminderAt:HH:mm}");
        if (_form is { IsDisposed: false })
        {
            _form.Close();
        }
        _form = null;
    }

    private void OnConfigFellBack(ReminderConfig cfg)
    {
        _logger.Log("配置异常已回退默认值");
        var today = DateTime.Today;
        if (_lastFallbackToastDate == today) return; // 当天去重
        _lastFallbackToastDate = today;
        _tray.BalloonTipTitle = "桌面站立提醒";
        _tray.BalloonTipText = "配置异常，已回退默认值（config.json）";
        _tray.ShowBalloonTip(3000);
    }

    private void TogglePause()
    {
        if (_engine.Phase == ReminderPhase.Paused)
        {
            _engine.Resume();
            _form?.ResumeCountdown();
            _logger.Log("恢复计时");
        }
        else
        {
            var wasStanding = _engine.Phase == ReminderPhase.Standing;
            _engine.Pause();
            if (wasStanding)
            {
                _form?.PauseCountdown();
            }
            _logger.Log("暂停计时");
        }
        _pauseItem.Text = _engine.Phase == ReminderPhase.Paused ? "恢复" : "暂停";
    }

    private void ToggleStartup()
    {
        try
        {
            if (StartupRegistry.IsEnabled())
            {
                StartupRegistry.Disable();
                _logger.Log("关闭开机自启");
            }
            else
            {
                StartupRegistry.Enable(Application.ExecutablePath);
                _logger.Log("开启开机自启");
            }
        }
        catch (Exception ex)
        {
            _logger.Log($"自启开关操作失败：{ex.Message}");
            _tray.BalloonTipTitle = "桌面站立提醒";
            _tray.BalloonTipText = $"开机自启设置失败：{ex.Message}";
            _tray.ShowBalloonTip(3000);
        }
        RefreshStartupItem();
    }

    private void RefreshStartupItem() =>
        _startupItem.Checked = SafeIsStartupEnabled();

    /// <summary>
    /// 启动时默认开启开机自启（新版本换目录后自动指向新 exe）；
    /// 用户手动关闭过（豁免标记）则保持关闭。失败仅记日志，不中断启动。
    /// </summary>
    private void EnsureStartupOnLaunch()
    {
        try
        {
            if (StartupRegistry.EnsureEnabled(Application.ExecutablePath))
            {
                _logger.Log("已自动注册开机自启");
            }
        }
        catch (Exception ex)
        {
            _logger.Log($"自动注册开机自启失败：{ex.Message}");
        }
    }

    private static bool SafeIsStartupEnabled()
    {
        try { return StartupRegistry.IsEnabled(); }
        catch { return false; }
    }

    private string StandingText()
    {
        if (_engine.StandEndAt is not { } end) return "桌面站立提醒：站立中";
        var remain = end - DateTime.Now;
        return $"桌面站立提醒：站立中，剩余 {(int)remain.TotalMinutes:D1} 分 {remain.Seconds:D2} 秒";
    }

    private void RefreshTooltip()
    {
        _tray.Text = _engine.Phase switch
        {
            ReminderPhase.Paused => "桌面站立提醒：已暂停",
            ReminderPhase.Reminded => "桌面站立提醒：提醒中，待确认",
            ReminderPhase.Standing => StandingText(),
            _ => $"桌面站立提醒：计时中，下次提醒 {_engine.NextReminderAt:HH:mm}",
        };
    }

    private void ExitApplication()
    {
        _logger.Log("退出程序");
        _tick.Stop();
        _tray.Visible = false;
        _tray.Dispose();
        _appIcon.Dispose();
        _form?.Close();
        Application.Exit();
    }
}
