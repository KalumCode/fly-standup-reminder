using FlyStandupReminder;

namespace FlyStandupReminder.Tests;

public class RunLoggerTests
{
    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"fsr-log-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void Log_写入当天日志并带时间戳前缀()
    {
        var dir = TempDir();
        try
        {
            var now = new DateTime(2026, 12, 23, 10, 30, 0);
            var logger = new RunLogger(dir, () => now);
            logger.Log("程序启动");
            var file = Path.Combine(dir, "logs", "2026-12-23.log");
            Assert.True(File.Exists(file));
            Assert.Contains("10:30:00 程序启动", File.ReadAllText(file));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Log_跨天产生新文件()
    {
        var dir = TempDir();
        try
        {
            var now = new DateTime(2026, 12, 23, 23, 59, 0);
            var logger = new RunLogger(dir, () => now);
            logger.Log("第一天");
            now = now.AddDays(1);
            logger.Log("第二天");
            var d1 = Path.Combine(dir, "logs", "2026-12-23.log");
            var d2 = Path.Combine(dir, "logs", "2026-12-24.log");
            Assert.True(File.Exists(d1) && File.Exists(d2));
            Assert.Contains("第一天", File.ReadAllText(d1));
            Assert.Contains("第二天", File.ReadAllText(d2));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Cleanup_删除超期日志保留期限内()
    {
        var dir = TempDir();
        try
        {
            var logsDir = Path.Combine(dir, "logs");
            Directory.CreateDirectory(logsDir);
            File.WriteAllText(Path.Combine(logsDir, "2026-11-20.log"), "33天前");  // < 截止日
            File.WriteAllText(Path.Combine(logsDir, "2026-11-23.log"), "恰好30天"); // = 截止日，保留
            File.WriteAllText(Path.Combine(logsDir, "2026-12-23.log"), "今天");
            var now = new DateTime(2026, 12, 23, 12, 0, 0);
            var logger = new RunLogger(dir, () => now);
            logger.Cleanup(30);
            Assert.False(File.Exists(Path.Combine(logsDir, "2026-11-20.log")));
            Assert.True(File.Exists(Path.Combine(logsDir, "2026-11-23.log")));
            Assert.True(File.Exists(Path.Combine(logsDir, "2026-12-23.log")));
        }
        finally { Directory.Delete(dir, true); }
    }
}
