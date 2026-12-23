using System.Globalization;

namespace FlyStandupReminder;

/// <summary>按天滚动日志：logs/yyyy-MM-dd.log，保留最近 keepDays 天。</summary>
public sealed class RunLogger
{
    private readonly string _baseDir;
    private readonly Func<DateTime> _clock;

    public RunLogger(string baseDir, Func<DateTime>? clock = null)
    {
        _baseDir = baseDir;
        _clock = clock ?? (() => DateTime.Now);
    }

    public string LogsDir => Path.Combine(_baseDir, "logs");

    public void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(LogsDir);
            var now = _clock();
            File.AppendAllText(
                Path.Combine(LogsDir, $"{now:yyyy-MM-dd}.log"),
                $"{now:HH:mm:ss} {message}{Environment.NewLine}");
        }
        catch
        {
            // 日志失败不干扰程序运行
        }
    }

    public void Cleanup(int keepDays = 30)
    {
        try
        {
            if (!Directory.Exists(LogsDir)) return;
            var cutoff = _clock().Date.AddDays(-keepDays);
            foreach (var file in Directory.GetFiles(LogsDir, "*.log"))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                if (DateTime.TryParseExact(name, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var day) && day < cutoff)
                {
                    File.Delete(file);
                }
            }
        }
        catch
        {
            // 清理失败不干扰程序运行
        }
    }
}
