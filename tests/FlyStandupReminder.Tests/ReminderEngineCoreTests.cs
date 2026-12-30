using FlyStandupReminder;

namespace FlyStandupReminder.Tests;

public class ReminderEngineCoreTests
{
    private DateTime _now = new(2026, 12, 23, 8, 0, 0);
    private bool _fellBack;
    private Func<ReminderConfig> _provider = () => ReminderConfig.Default;

    private ReminderEngineCore NewEngine() =>
        new(() => _now, () => _provider(), () => _fellBack);

    [Fact]
    public void Start_首次提醒为开机加间隔()
    {
        var engine = NewEngine();
        engine.Start();
        Assert.Equal(ReminderPhase.Timing, engine.Phase);
        Assert.Equal(new DateTime(2026, 12, 23, 8, 50, 0), engine.NextReminderAt);
    }

    [Fact]
    public void 完整周期_下轮从站立结束时刻起算()
    {
        _provider = () => ReminderConfig.Default with { IntervalMinutes = 15, StandMinutes = 15 };
        var engine = NewEngine();
        engine.Start();               // 09:05 开始计时 → 09:20 提醒
        _now = new DateTime(2026, 12, 23, 9, 20, 0);
        engine.Tick();
        Assert.Equal(ReminderPhase.Reminded, engine.Phase);
        engine.AcknowledgeStandup();  // 确认，站立至 09:35
        Assert.Equal(new DateTime(2026, 12, 23, 9, 35, 0), engine.StandEndAt);
        _now = new DateTime(2026, 12, 23, 9, 35, 0);
        engine.Tick();                // 站立结束自动关闭
        Assert.Equal(ReminderPhase.Timing, engine.Phase);
        Assert.Equal(new DateTime(2026, 12, 23, 9, 50, 0), engine.NextReminderAt); // 09:35+15
    }

    [Fact]
    public void Tick_到点触发提醒进入待确认期()
    {
        var engine = NewEngine();
        var reminded = false;
        engine.RemindDue += () => reminded = true;
        engine.Start();
        _now = new DateTime(2026, 12, 23, 8, 50, 0);
        engine.Tick();
        Assert.True(reminded);
        Assert.Equal(ReminderPhase.Reminded, engine.Phase);
        Assert.Null(engine.StandEndAt); // v1.1：确认前站立倒计时不启动
    }

    [Fact]
    public void AcknowledgeStandup_确认后开始站立倒计时()
    {
        var engine = NewEngine();
        engine.Start();
        _now = new DateTime(2026, 12, 23, 8, 50, 0);
        engine.Tick();               // 弹窗，待确认
        _now = new DateTime(2026, 12, 23, 8, 52, 0);  // 2 分钟后才点「我知道了」
        engine.AcknowledgeStandup();
        Assert.Equal(ReminderPhase.Standing, engine.Phase);
        Assert.Equal(new DateTime(2026, 12, 23, 9, 7, 0), engine.StandEndAt); // 确认时刻+15
    }

    [Fact]
    public void 待确认期长时间不确认_不自动关闭()
    {
        var engine = NewEngine();
        var closed = false;
        engine.StandupClosed += (_, _) => closed = true;
        engine.Start();
        _now = new DateTime(2026, 12, 23, 8, 50, 0);
        engine.Tick();
        _now = new DateTime(2026, 12, 23, 9, 30, 0);  // 40 分钟未确认
        engine.Tick();
        engine.Tick();
        Assert.False(closed, "未确认则倒计时未启动，不应自动关闭");
        Assert.Equal(ReminderPhase.Reminded, engine.Phase);
    }

    [Fact]
    public void Tick_站立期到点自动关闭进入下轮()
    {
        var engine = NewEngine();
        TimeSpan closedDuration = default;
        var autoClosed = false;
        engine.StandupClosed += (d, auto) => { closedDuration = d; autoClosed = auto; };
        engine.Start();
        _now = new DateTime(2026, 12, 23, 8, 50, 0);
        engine.Tick();               // 弹窗
        engine.AcknowledgeStandup(); // 确认，站立至 09:05
        _now = new DateTime(2026, 12, 23, 9, 5, 0);
        engine.Tick();
        Assert.True(autoClosed);
        Assert.Equal(TimeSpan.FromMinutes(15), closedDuration);
        Assert.Equal(ReminderPhase.Timing, engine.Phase);
        Assert.Null(engine.StandEndAt);
        Assert.Equal(new DateTime(2026, 12, 23, 9, 55, 0), engine.NextReminderAt);
    }

    [Fact]
    public void RestartTiming_站立期视为坐下立即重新计时()
    {
        var engine = NewEngine();
        var autoClosed = true;
        engine.StandupClosed += (_, auto) => autoClosed = auto;
        engine.Start();
        _now = new DateTime(2026, 12, 23, 8, 50, 0);
        engine.Tick();               // 触发提醒
        _now = new DateTime(2026, 12, 23, 8, 52, 0);
        engine.AcknowledgeStandup();
        _now = new DateTime(2026, 12, 23, 8, 54, 0);  // 站立 2 分钟后点「重新开始计时」
        engine.RestartTiming();
        Assert.False(autoClosed);
        Assert.Equal(ReminderPhase.Timing, engine.Phase);
        Assert.Null(engine.StandEndAt);
        Assert.Equal(new DateTime(2026, 12, 23, 9, 44, 0), engine.NextReminderAt); // 08:54+50
    }

    [Fact]
    public void RestartTiming_待确认期也可直接重新计时()
    {
        var engine = NewEngine();
        engine.Start();
        _now = new DateTime(2026, 12, 23, 8, 50, 0);
        engine.Tick();               // 弹窗，未确认
        _now = new DateTime(2026, 12, 23, 8, 53, 0);
        engine.RestartTiming();
        Assert.Equal(ReminderPhase.Timing, engine.Phase);
        Assert.Equal(new DateTime(2026, 12, 23, 9, 43, 0), engine.NextReminderAt); // 08:53+50
    }

    [Fact]
    public void 下轮候选落午休窗口_顺延到午休结束加间隔()
    {
        var engine = NewEngine();
        engine.Start();              // 08:00 开机 → 08:50
        _now = new DateTime(2026, 12, 23, 8, 50, 0);
        engine.Tick();
        engine.AcknowledgeStandup();
        _now = new DateTime(2026, 12, 23, 12, 5, 0);  // 站立期被睡眠拖到 12:05
        engine.Tick();               // 自动关闭，下轮候选 12:55 落午休
        Assert.Equal(new DateTime(2026, 12, 23, 14, 50, 0), engine.NextReminderAt);
    }

    [Fact]
    public void 唤醒错过提醒时刻_下次Tick立即补弹()
    {
        var engine = NewEngine();
        var reminded = false;
        engine.RemindDue += () => reminded = true;
        engine.Start();              // 下次提醒 08:50
        _now = new DateTime(2026, 12, 23, 9, 30, 0);  // 睡眠唤醒，已错过
        engine.Tick();
        Assert.True(reminded, "错过应立即补弹而非顺延50分钟");
        Assert.Equal(ReminderPhase.Reminded, engine.Phase);
        Assert.Null(engine.StandEndAt);
    }

    [Fact]
    public void 午休内错过提醒_顺延到午休结束加间隔()
    {
        var engine = NewEngine();
        var reminded = false;
        engine.RemindDue += () => reminded = true;
        engine.Start();              // 下次提醒 08:50（08:00 开机）
        // 直接把时钟拨到午休内且已越过提醒时刻（模拟唤醒）
        _now = new DateTime(2026, 12, 23, 13, 0, 0);
        engine.Tick();
        Assert.False(reminded, "午休内不弹窗");
        Assert.Equal(new DateTime(2026, 12, 23, 14, 50, 0), engine.NextReminderAt);
    }

    [Fact]
    public void PauseResume_保留剩余时长()
    {
        var engine = NewEngine();
        engine.Start();              // 下次提醒 08:50
        _now = new DateTime(2026, 12, 23, 8, 20, 0);
        engine.Pause();
        Assert.Equal(ReminderPhase.Paused, engine.Phase);
        _now = new DateTime(2026, 12, 23, 8, 40, 0);  // 暂停 20 分钟
        engine.Resume();
        Assert.Equal(ReminderPhase.Timing, engine.Phase);
        Assert.Equal(new DateTime(2026, 12, 23, 9, 10, 0), engine.NextReminderAt); // 剩余30分钟
    }

    [Fact]
    public void Resume_候选落午休窗口_再次顺延()
    {
        var engine = NewEngine();
        engine.Start();              // 下次提醒 08:50
        _now = new DateTime(2026, 12, 23, 8, 20, 0);
        engine.Pause();              // 剩余 30 分钟
        _now = new DateTime(2026, 12, 23, 13, 10, 0);  // 恢复时已进午休
        engine.Resume();                                // 候选 13:40 落午休窗口
        Assert.Equal(new DateTime(2026, 12, 23, 14, 50, 0), engine.NextReminderAt); // 14:00+50
    }

    [Fact]
    public void 触发前重读配置_新配置生效()
    {
        _provider = () => ReminderConfig.Default with { IntervalMinutes = 45, StandMinutes = 10 };
        var engine = NewEngine();
        engine.Start();              // Start 用默认 50：08:00+50=08:50
        _now = new DateTime(2026, 12, 23, 8, 50, 0);
        engine.Tick();               // 触发前重读
        engine.AcknowledgeStandup(); // 确认 → 站立 10 分钟
        Assert.Equal(new DateTime(2026, 12, 23, 9, 0, 0), engine.StandEndAt);
    }

    [Fact]
    public void 站立期跨入午休_强制关闭并顺延()
    {
        var engine = NewEngine();
        var closed = false;
        engine.StandupClosed += (_, auto) => closed = auto;
        engine.Start();              // 08:00 开机 → 08:50 提醒
        _now = new DateTime(2026, 12, 23, 11, 50, 0);
        engine.Tick();               // 触发提醒
        engine.AcknowledgeStandup(); // 站立至 12:05
        _now = new DateTime(2026, 12, 23, 12, 1, 0);  // 站立未结束但已进午休
        engine.Tick();
        Assert.True(closed, "午休到达应强制关闭站立期弹窗");
        Assert.Equal(ReminderPhase.Timing, engine.Phase);
        Assert.Equal(new DateTime(2026, 12, 23, 14, 50, 0), engine.NextReminderAt);
    }

    [Fact]
    public void 待确认期跨入午休_强制关闭并顺延()
    {
        var engine = NewEngine();
        var closed = false;
        engine.StandupClosed += (_, auto) => closed = auto;
        engine.Start();              // 08:00 开机 → 08:50 提醒
        _now = new DateTime(2026, 12, 23, 11, 58, 0);
        engine.Tick();               // 弹窗，用户一直未确认
        _now = new DateTime(2026, 12, 23, 12, 1, 0);  // 已进午休仍未确认
        engine.Tick();
        Assert.True(closed, "午休到达应强制关闭待确认弹窗");
        Assert.Equal(ReminderPhase.Timing, engine.Phase);
        Assert.Equal(new DateTime(2026, 12, 23, 14, 50, 0), engine.NextReminderAt);
    }

    [Fact]
    public void PauseResume_待确认期无剩余时长需保留()
    {
        var engine = NewEngine();
        engine.Start();
        _now = new DateTime(2026, 12, 23, 8, 50, 0);
        engine.Tick();               // 弹窗，待确认
        engine.Pause();
        Assert.Equal(ReminderPhase.Paused, engine.Phase);
        _now = new DateTime(2026, 12, 23, 8, 55, 0);
        engine.Resume();
        Assert.Equal(ReminderPhase.Reminded, engine.Phase);
        Assert.Null(engine.StandEndAt);
        Assert.Null(engine.NextReminderAt); // 恢复后仍等待确认，无下轮时刻
    }

    [Fact]
    public void 配置回退_触发ConfigFellBack事件()
    {
        var engine = NewEngine();
        ReminderConfig? fellBackCfg = null;
        engine.ConfigFellBack += cfg => fellBackCfg = cfg;
        _fellBack = true;
        _now = new DateTime(2026, 12, 23, 8, 50, 0);
        engine.Start();
        engine.Tick();
        Assert.NotNull(fellBackCfg);
    }
}
