using System.Text.Encodings.Web;
using System.Text.Json;

namespace FlyStandupReminder;

/// <summary>
/// config.json 加载：文件缺失→生成模板并返回默认值；JSON 损坏→整体回退默认；
/// 字段非法→该字段回退默认。每轮触发前调用 Load 即可实现热读。
/// </summary>
public static class ConfigStore
{
    /// <summary>最近一次成功加载的配置（无加载发生时为默认值）。</summary>
    public static ReminderConfig Current { get; private set; } = ReminderConfig.Default;

    /// <summary>最近一次 Load 是否发生了异常回退（损坏或字段非法；文件缺失不算）。</summary>
    public static bool LastLoadFellBack { get; private set; }

    private sealed record Dto(
        string? LunchStart, string? LunchEnd,
        int? IntervalMinutes, int? StandMinutes,
        bool? SoundEnabled, string? Message);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static ReminderConfig Load(string path)
    {
        ReminderConfig cfg;
        LastLoadFellBack = false;
        try
        {
            if (!File.Exists(path))
            {
                WriteTemplate(path);
                cfg = ReminderConfig.Default;
            }
            else
            {
                var dto = JsonSerializer.Deserialize<Dto>(File.ReadAllText(path), JsonOptions)
                          ?? throw new JsonException("配置为空");

                var lunchStartOk = TimeOnly.TryParse(dto.LunchStart, out var lunchStart);
                var lunchEndOk = TimeOnly.TryParse(dto.LunchEnd, out var lunchEnd);
                var intervalOk = dto.IntervalMinutes is > 0;
                var standOk = dto.StandMinutes is > 0;
                var messageOk = !string.IsNullOrWhiteSpace(dto.Message);

                cfg = new ReminderConfig(
                    lunchStartOk ? lunchStart : ReminderConfig.Default.LunchStart,
                    lunchEndOk ? lunchEnd : ReminderConfig.Default.LunchEnd,
                    intervalOk ? dto.IntervalMinutes!.Value : ReminderConfig.Default.IntervalMinutes,
                    standOk ? dto.StandMinutes!.Value : ReminderConfig.Default.StandMinutes,
                    dto.SoundEnabled ?? ReminderConfig.Default.SoundEnabled,
                    messageOk ? dto.Message! : ReminderConfig.Default.Message);
                LastLoadFellBack =
                    !(lunchStartOk && lunchEndOk && intervalOk && standOk && messageOk);
            }
        }
        catch
        {
            cfg = ReminderConfig.Default;
            LastLoadFellBack = true;
        }
        Current = cfg;
        return cfg;
    }

    private static void WriteTemplate(string path)
    {
        var dto = new Dto(
            ReminderConfig.Default.LunchStart.ToString("HH:mm"),
            ReminderConfig.Default.LunchEnd.ToString("HH:mm"),
            ReminderConfig.Default.IntervalMinutes,
            ReminderConfig.Default.StandMinutes,
            ReminderConfig.Default.SoundEnabled,
            ReminderConfig.Default.Message);
        File.WriteAllText(path, JsonSerializer.Serialize(dto, JsonOptions));
    }
}
