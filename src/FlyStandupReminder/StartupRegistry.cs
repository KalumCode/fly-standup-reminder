using Microsoft.Win32;

namespace FlyStandupReminder;

/// <summary>
/// 开机自启：HKCU Run 键读写（用户级免管理员）。读写失败向上抛出，
/// 由调用方（托盘）转为气泡提示。
/// </summary>
public static class StartupRegistry
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ValueName = "FlyStandupReminder";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(ValueName) is string path &&
               path.Trim().Trim('"').Length > 0;
    }

    public static void Enable(string exePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
        // 路径加引号：安装目录含空格时防止 Windows 错误解析（经典未加引号路径问题）
        var quoted = $"\"{exePath}\"";
        // 写入前查询避免重复（重复写同键值本身幂等，此调用语义上为“确保存在”）
        if (!Equals(key.GetValue(ValueName), quoted))
        {
            key.SetValue(ValueName, quoted);
        }
    }

    public static void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
