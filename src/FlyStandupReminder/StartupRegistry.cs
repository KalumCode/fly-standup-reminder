using Microsoft.Win32;

namespace FlyStandupReminder;

/// <summary>
/// 开机自启：HKCU Run 键读写（用户级免管理员）。读写失败向上抛出，
/// 由调用方（托盘）转为气泡提示。
/// </summary>
public static class StartupRegistry
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    // 豁免标记：用户手动关闭自启后不再于启动时自动开启，保证菜单开关语义有效
    private const string AppKeyPath = @"Software\FlyStandupReminder";
    private const string OptOutValueName = "AutoStartOptOut";
    public const string ValueName = "FlyStandupReminder";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(ValueName) is string path &&
               path.Trim().Trim('"').Length > 0;
    }

    /// <summary>
    /// 启动时确保自启开启：无豁免标记且 Run 键缺失或指向旧路径时，
    /// 写入当前 exe 路径（新版本换目录后自指新版）。返回是否实际写入。
    /// </summary>
    public static bool EnsureEnabled(string exePath)
    {
        if (IsOptedOut())
        {
            return false;
        }
        var quoted = $"\"{exePath}\"";
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        if (Equals(key?.GetValue(ValueName), quoted))
        {
            return false;
        }
        Enable(exePath);
        return true;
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
        // 手动开启视为撤销豁免
        ClearOptOut();
    }

    public static void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
        SetOptOut();
    }

    private static bool IsOptedOut()
    {
        using var key = Registry.CurrentUser.OpenSubKey(AppKeyPath);
        return key?.GetValue(OptOutValueName) is int value && value == 1;
    }

    private static void SetOptOut()
    {
        using var key = Registry.CurrentUser.CreateSubKey(AppKeyPath, writable: true);
        key.SetValue(OptOutValueName, 1, RegistryValueKind.DWord);
    }

    private static void ClearOptOut()
    {
        using var key = Registry.CurrentUser.OpenSubKey(AppKeyPath, writable: true);
        key?.DeleteValue(OptOutValueName, throwOnMissingValue: false);
    }
}
