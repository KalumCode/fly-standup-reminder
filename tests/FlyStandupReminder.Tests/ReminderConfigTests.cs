using FlyStandupReminder;

namespace FlyStandupReminder.Tests;

public class ReminderConfigTests
{
    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"fsr-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void Default_默认值逐字正确()
    {
        var cfg = ReminderConfig.Default;
        Assert.Equal(new TimeOnly(12, 0), cfg.LunchStart);
        Assert.Equal(new TimeOnly(14, 0), cfg.LunchEnd);
        Assert.Equal(50, cfg.IntervalMinutes);
        Assert.Equal(15, cfg.StandMinutes);
        Assert.True(cfg.SoundEnabled);
        Assert.Equal("该站起来活动 15 分钟啦", cfg.Message);
    }

    [Fact]
    public void Load_文件缺失_返回默认值并生成模板()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "config.json");
            var cfg = ConfigStore.Load(path);
            Assert.Equal(ReminderConfig.Default, cfg);
            Assert.True(File.Exists(path), "模板文件未生成");
            Assert.Equal(ReminderConfig.Default, ConfigStore.Load(path));
            Assert.False(ConfigStore.LastLoadFellBack, "首次生成模板不算异常回退");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Load_JSON损坏_回退默认值不抛异常()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "config.json");
            File.WriteAllText(path, "{not valid json");
            var cfg = ConfigStore.Load(path);
            Assert.Equal(ReminderConfig.Default, cfg);
            Assert.True(ConfigStore.LastLoadFellBack);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Load_字段非法_该字段回退默认()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "config.json");
            File.WriteAllText(path,
                """{"lunchStart":"abc","intervalMinutes":-5,"message":""}""");
            var cfg = ConfigStore.Load(path);
            Assert.Equal(new TimeOnly(12, 0), cfg.LunchStart);
            Assert.Equal(50, cfg.IntervalMinutes);
            Assert.Equal("该站起来活动 15 分钟啦", cfg.Message);
            // 其余字段保持默认
            Assert.Equal(new TimeOnly(14, 0), cfg.LunchEnd);
            Assert.Equal(15, cfg.StandMinutes);
            Assert.True(cfg.SoundEnabled);
            Assert.True(ConfigStore.LastLoadFellBack);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Load_合法自定义值_正确解析()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "config.json");
            File.WriteAllText(path,
                """{"lunchStart":"11:30","lunchEnd":"13:00","intervalMinutes":45,"standMinutes":10,"soundEnabled":false,"message":"起来走走"}""");
            var cfg = ConfigStore.Load(path);
            Assert.Equal(new TimeOnly(11, 30), cfg.LunchStart);
            Assert.Equal(new TimeOnly(13, 0), cfg.LunchEnd);
            Assert.Equal(45, cfg.IntervalMinutes);
            Assert.Equal(10, cfg.StandMinutes);
            Assert.False(cfg.SoundEnabled);
            Assert.Equal("起来走走", cfg.Message);
            Assert.False(ConfigStore.LastLoadFellBack);
        }
        finally { Directory.Delete(dir, true); }
    }
}
