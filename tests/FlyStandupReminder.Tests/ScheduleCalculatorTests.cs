using FlyStandupReminder;

namespace FlyStandupReminder.Tests;

public class ScheduleCalculatorTests
{
    private static readonly ReminderConfig Cfg = ReminderConfig.Default; // 午休 12:00–14:00，间隔 50

    private static DateTime At(int day, int hour, int minute) => new(2026, 12, 23, hour, minute, 0);

    [Fact]
    public void FirstReminder_早间开机_开机加间隔()
    {
        Assert.Equal(At(0, 8, 50), ScheduleCalculator.FirstReminder(At(0, 8, 0), Cfg));
    }

    [Fact]
    public void FirstReminder_上午开机_开机加间隔()
    {
        Assert.Equal(At(0, 10, 50), ScheduleCalculator.FirstReminder(At(0, 10, 0), Cfg));
    }

    [Fact]
    public void FirstReminder_午休窗口内开机_顺延到午休结束加间隔()
    {
        Assert.Equal(At(0, 14, 50), ScheduleCalculator.FirstReminder(At(0, 13, 0), Cfg));
    }

    [Fact]
    public void FirstReminder_晚间开机_开机加间隔()
    {
        Assert.Equal(At(0, 18, 50), ScheduleCalculator.FirstReminder(At(0, 18, 0), Cfg));
    }

    [Fact]
    public void FirstReminder_候选恰为午休开始_顺延()
    {
        // 11:10 开机 → 12:00 落窗口起点 → 顺延到 14:50
        Assert.Equal(At(0, 14, 50), ScheduleCalculator.FirstReminder(At(0, 11, 10), Cfg));
    }

    [Fact]
    public void FirstReminder_候选恰为午休结束_不顺延()
    {
        // 13:10 开机 → 14:00 恰为窗口终点 → 可提醒
        Assert.Equal(At(0, 14, 0), ScheduleCalculator.FirstReminder(At(0, 13, 10), Cfg));
    }

    [Fact]
    public void FirstReminder_跨午夜_次日继续()
    {
        // 23:50 开机 → 次日 00:40
        Assert.Equal(At(0, 23, 50).AddMinutes(50), ScheduleCalculator.FirstReminder(At(0, 23, 50), Cfg));
    }

    [Fact]
    public void NextReminder_站立结束加间隔()
    {
        Assert.Equal(At(0, 11, 50), ScheduleCalculator.NextReminder(At(0, 11, 0), Cfg));
    }

    [Fact]
    public void NextReminder_落入午休窗口_顺延到午休结束加间隔()
    {
        // 站立结束 12:10 → 下轮原定 13:00 → 顺延 14:50
        Assert.Equal(At(0, 14, 50), ScheduleCalculator.NextReminder(At(0, 12, 10), Cfg));
    }

    [Fact]
    public void IsInLunch_边界与内部()
    {
        Assert.True(ScheduleCalculator.IsInLunch(At(0, 12, 0), Cfg));   // 起点=窗口内
        Assert.True(ScheduleCalculator.IsInLunch(At(0, 13, 59), Cfg));  // 终点前一分钟=窗口内
        Assert.False(ScheduleCalculator.IsInLunch(At(0, 14, 0), Cfg));  // 终点=窗口外
        Assert.False(ScheduleCalculator.IsInLunch(At(0, 11, 59), Cfg)); // 起点前一分钟=窗口外
    }
}
