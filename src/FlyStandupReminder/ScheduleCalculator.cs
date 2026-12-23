namespace FlyStandupReminder;

/// <summary>
/// 时刻计算（纯函数）：首次提醒=开机+间隔；下轮提醒=站立结束+间隔；
/// 候选时刻落午休窗口 [LunchStart, LunchEnd) 时顺延到午休结束再加间隔。
/// </summary>
public static class ScheduleCalculator
{
    public static bool IsInLunch(DateTime t, ReminderConfig cfg)
    {
        var tod = t.TimeOfDay;
        return tod >= cfg.LunchStart.ToTimeSpan() && tod < cfg.LunchEnd.ToTimeSpan();
    }

    private static DateTime DeferIfInLunch(DateTime candidate, ReminderConfig cfg) =>
        IsInLunch(candidate, cfg)
            ? candidate.Date.Add(cfg.LunchEnd.ToTimeSpan()).AddMinutes(cfg.IntervalMinutes)
            : candidate;

    public static DateTime FirstReminder(DateTime bootTime, ReminderConfig cfg) =>
        DeferIfInLunch(bootTime.AddMinutes(cfg.IntervalMinutes), cfg);

    public static DateTime NextReminder(DateTime standEnd, ReminderConfig cfg) =>
        DeferIfInLunch(standEnd.AddMinutes(cfg.IntervalMinutes), cfg);
}
