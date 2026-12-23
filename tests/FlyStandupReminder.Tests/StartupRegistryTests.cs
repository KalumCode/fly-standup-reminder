using FlyStandupReminder;
using Microsoft.Win32;

namespace FlyStandupReminder.Tests;

public class StartupRegistryTests : IDisposable
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public void Dispose()
    {
        // 每个用例后清理真实注册表痕迹
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            key?.DeleteValue("FlyStandupReminder", throwOnMissingValue: false);
        }
        catch { /* 忽略清理失败 */ }
    }

    [Fact]
    public void Enable_写入Run键且IsEnabled为真()
    {
        StartupRegistry.Enable(@"C:\Apps\FlyStandupReminder.exe");
        Assert.True(StartupRegistry.IsEnabled());
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        Assert.Equal("\"C:\\Apps\\FlyStandupReminder.exe\"", key?.GetValue("FlyStandupReminder"));
    }

    [Fact]
    public void Enable_路径含空格_写入带引号值()
    {
        StartupRegistry.Enable(@"C:\My Tools\FlyStandupReminder.exe");
        Assert.True(StartupRegistry.IsEnabled());
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        Assert.Equal("\"C:\\My Tools\\FlyStandupReminder.exe\"", key?.GetValue("FlyStandupReminder"));
    }

    [Fact]
    public void Enable_重复写入不产生重复值()
    {
        StartupRegistry.Enable(@"C:\A.exe");
        StartupRegistry.Enable(@"C:\B.exe");
        Assert.True(StartupRegistry.IsEnabled());
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        Assert.Equal("\"C:\\B.exe\"", key?.GetValue("FlyStandupReminder"));
    }

    [Fact]
    public void Disable_删除后IsEnabled为假()
    {
        StartupRegistry.Enable(@"C:\A.exe");
        StartupRegistry.Disable();
        Assert.False(StartupRegistry.IsEnabled());
    }

    [Fact]
    public void Disable_未启用时不抛异常()
    {
        StartupRegistry.Disable();
        Assert.False(StartupRegistry.IsEnabled());
    }
}
