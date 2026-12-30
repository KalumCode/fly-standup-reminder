using System.Drawing;

namespace FlyStandupReminder;

/// <summary>
/// 弹窗落屏规划（纯逻辑，不依赖 WinForms，便于测试）：
/// 有扩展屏时弹在第一个非主屏工作区右下角，否则主屏；并计算右下角定位坐标。
/// 屏幕数据由 UI 层从 Screen.AllScreens 映射为 ScreenInfo 后传入。
/// </summary>
public static class PopupScreenPlanner
{
    /// <summary>屏幕信息：是否主屏 + 工作区（剔除任务栏后的区域）。</summary>
    public sealed record ScreenInfo(bool IsPrimary, Rectangle WorkArea);

    /// <summary>选弹窗目标工作区：第一个非主屏；全为主屏（单屏）时取第一个。</summary>
    public static Rectangle TargetWorkArea(IReadOnlyList<ScreenInfo> screens)
    {
        if (screens.Count == 0)
        {
            throw new ArgumentException("屏幕列表不能为空", nameof(screens));
        }
        return screens.FirstOrDefault(s => !s.IsPrimary)?.WorkArea ?? screens[0].WorkArea;
    }

    /// <summary>右下角定位：工作区右下角减去窗口尺寸与边距。</summary>
    public static Point BottomRightLocation(Rectangle workArea, Size size, int marginX, int marginY) =>
        new(workArea.Right - size.Width - marginX, workArea.Bottom - size.Height - marginY);
}
