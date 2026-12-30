namespace FlyStandupReminder;

public enum ReminderPhase
{
    /// <summary>计时中（距下次提醒倒计时）。</summary>
    Timing,
    /// <summary>提醒已弹、待确认（点「我知道了」后才进入站立期，v1.1）。</summary>
    Reminded,
    /// <summary>站立中（弹窗展示站立倒计时）。</summary>
    Standing,
    /// <summary>已暂停（托盘菜单触发）。</summary>
    Paused,
}

/// <summary>
/// 提醒节奏状态机（纯逻辑，时钟注入可单测）：
/// 计时 50 分钟 → 弹窗待确认 → 确认后站立 15 分钟 → 重新计时；午休窗口停摆；唤醒错过立即补弹。
/// </summary>
public sealed class ReminderEngineCore
{
    private readonly Func<DateTime> _clock;
    private readonly Func<ReminderConfig> _configProvider;
    private readonly Func<bool>? _configFellBackProbe;

    private ReminderConfig _cfg = ReminderConfig.Default;
    private DateTime _remindAt;
    private ReminderPhase _pausedFrom;
    private TimeSpan _pauseRemaining;

    public ReminderEngineCore(Func<DateTime> clock, Func<ReminderConfig> configProvider,
        Func<bool>? configFellBackProbe = null)
    {
        _clock = clock;
        _configProvider = configProvider;
        _configFellBackProbe = configFellBackProbe;
    }

    public ReminderPhase Phase { get; private set; } = ReminderPhase.Timing;
    public DateTime? NextReminderAt { get; private set; }
    public DateTime? StandEndAt { get; private set; }

    /// <summary>进入站立期（UI 应弹出置顶弹窗）。</summary>
    public event Action? RemindDue;

    /// <summary>站立期结束：(站立时长, 是否自动关闭)。</summary>
    public event Action<TimeSpan, bool>? StandupClosed;

    /// <summary>配置异常回退默认值（UI 气泡提示，调用方自行去重）。</summary>
    public event Action<ReminderConfig>? ConfigFellBack;

    /// <summary>开机起算：首次提醒 = 开机时刻 + 间隔（午休顺延）。</summary>
    public void Start()
    {
        RereadConfig();
        Phase = ReminderPhase.Timing;
        NextReminderAt = ScheduleCalculator.FirstReminder(_clock(), _cfg);
    }

    /// <summary>每秒调用：按墙钟推进状态流转。</summary>
    public void Tick()
    {
        var now = _clock();
        if (Phase == ReminderPhase.Timing && NextReminderAt is { } next && now >= next)
        {
            if (ScheduleCalculator.IsInLunch(now, _cfg))
            {
                // 午休内错过（唤醒）：不弹窗，顺延到午休结束后再计时
                NextReminderAt = ScheduleCalculator.NextReminder(now, _cfg);
            }
            else
            {
                RereadConfig(); // 每轮触发前重读配置
                _remindAt = now;
                StandEndAt = null;      // v1.1：确认后才开始站立倒计时
                NextReminderAt = null;
                Phase = ReminderPhase.Reminded;
                RemindDue?.Invoke();
            }
        }
        else if (Phase == ReminderPhase.Reminded && ScheduleCalculator.IsInLunch(now, _cfg))
        {
            // 午休到达仍未确认：强制关闭弹窗，顺延到午休结束后再计时
            CloseStandup(auto: true);
        }
        else if (Phase == ReminderPhase.Standing && StandEndAt is { } end && now >= end)
        {
            CloseStandup(auto: true);
        }
        else if (Phase == ReminderPhase.Standing && ScheduleCalculator.IsInLunch(now, _cfg))
        {
            // 午休到达：强制关闭残留弹窗，顺延到午休结束后再计时
            CloseStandup(auto: true);
        }
    }

    /// <summary>用户点「我知道了」：开始站立倒计时（v1.1）。</summary>
    public void AcknowledgeStandup()
    {
        if (Phase != ReminderPhase.Reminded) return;
        StandEndAt = _clock().AddMinutes(_cfg.StandMinutes);
        Phase = ReminderPhase.Standing;
    }

    /// <summary>用户点「重新开始计时」：视为坐下，跳过站立期立即进入下轮计时（v1.1）。</summary>
    public void RestartTiming()
    {
        if (Phase is ReminderPhase.Reminded or ReminderPhase.Standing)
        {
            CloseStandup(auto: false);
        }
    }

    public void Pause()
    {
        if (Phase == ReminderPhase.Timing && NextReminderAt is { } next)
        {
            _pausedFrom = ReminderPhase.Timing;
            _pauseRemaining = next - _clock();
        }
        else if (Phase == ReminderPhase.Standing && StandEndAt is { } end)
        {
            _pausedFrom = ReminderPhase.Standing;
            _pauseRemaining = end - _clock();
        }
        else if (Phase == ReminderPhase.Reminded)
        {
            _pausedFrom = ReminderPhase.Reminded; // 待确认期无剩余时长需保留
        }
        else
        {
            return;
        }
        Phase = ReminderPhase.Paused;
    }

    public void Resume()
    {
        if (Phase != ReminderPhase.Paused) return;
        var now = _clock();
        if (_pausedFrom == ReminderPhase.Timing)
        {
            Phase = ReminderPhase.Timing;
            NextReminderAt = ScheduleCalculator.DeferIfInLunch(now.Add(_pauseRemaining), _cfg);
        }
        else if (_pausedFrom == ReminderPhase.Reminded)
        {
            Phase = ReminderPhase.Reminded;
        }
        else
        {
            Phase = ReminderPhase.Standing;
            StandEndAt = now.Add(_pauseRemaining);
        }
    }

    private void CloseStandup(bool auto)
    {
        var standDuration = (StandEndAt is { } end ? end : _clock()) - _remindAt;
        StandEndAt = null;
        RereadConfig();
        Phase = ReminderPhase.Timing;
        NextReminderAt = ScheduleCalculator.NextReminder(_clock(), _cfg);
        StandupClosed?.Invoke(standDuration, auto);
    }

    private void RereadConfig()
    {
        _cfg = _configProvider();
        if (_configFellBackProbe?.Invoke() == true)
        {
            ConfigFellBack?.Invoke(_cfg);
        }
    }
}
