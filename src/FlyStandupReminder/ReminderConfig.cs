namespace FlyStandupReminder;

/// <summary>提醒配置实体；Default 为内置默认值（配置异常时的回退来源）。</summary>
public sealed record ReminderConfig(
    TimeOnly LunchStart,
    TimeOnly LunchEnd,
    int IntervalMinutes,
    int StandMinutes,
    bool SoundEnabled,
    string Message)
{
    public static readonly ReminderConfig Default = new(
        LunchStart: new TimeOnly(12, 0),
        LunchEnd: new TimeOnly(14, 0),
        IntervalMinutes: 50,
        StandMinutes: 15,
        SoundEnabled: true,
        Message: "该站起来活动 15 分钟啦");
}
