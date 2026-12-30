using System.Drawing;
using FlyStandupReminder;

namespace FlyStandupReminder.Tests;

/// <summary>弹窗落屏规划：纯逻辑，用简单数据模拟屏幕，不依赖真实显示器。</summary>
public class PopupScreenPlannerTests
{
    private static PopupScreenPlanner.ScreenInfo Screen(bool primary, int x, int y, int w, int h) =>
        new(primary, new Rectangle(x, y, w, h));

    [Fact]
    public void 目标工作区_仅有主屏_返回主屏工作区()
    {
        var screens = new[] { Screen(true, 0, 0, 1920, 1040) };
        var wa = PopupScreenPlanner.TargetWorkArea(screens);
        Assert.Equal(new Rectangle(0, 0, 1920, 1040), wa);
    }

    [Fact]
    public void 目标工作区_有扩展屏_返回第一个非主屏工作区()
    {
        var screens = new[]
        {
            Screen(true, 0, 0, 1920, 1040),
            Screen(false, 1920, 0, 2560, 1400),
        };
        var wa = PopupScreenPlanner.TargetWorkArea(screens);
        Assert.Equal(new Rectangle(1920, 0, 2560, 1400), wa);
    }

    [Fact]
    public void 目标工作区_多个扩展屏_返回第一个扩展屏()
    {
        var screens = new[]
        {
            Screen(true, 0, 0, 1920, 1040),
            Screen(false, 1920, 0, 2560, 1400),
            Screen(false, -1920, 0, 1920, 1040),
        };
        var wa = PopupScreenPlanner.TargetWorkArea(screens);
        Assert.Equal(new Rectangle(1920, 0, 2560, 1400), wa);
    }

    [Fact]
    public void 目标工作区_空列表_抛出参数异常()
    {
        Assert.Throws<ArgumentException>(() => PopupScreenPlanner.TargetWorkArea([]));
    }

    [Fact]
    public void 右下角定位_按工作区右下角减去窗口尺寸与边距()
    {
        var wa = new Rectangle(1920, 0, 2560, 1400);
        var loc = PopupScreenPlanner.BottomRightLocation(wa, new Size(360, 190), 24, 24);
        Assert.Equal(new Point(1920 + 2560 - 360 - 24, 1400 - 190 - 24), loc);
    }
}
