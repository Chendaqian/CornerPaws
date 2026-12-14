using CornerPaws.Core.Helpers;
using CornerPaws.Properties;
using CornerPaws.Views;
using System;
using System.Drawing;
using Xunit;

namespace CornerPaws.Tests;

/// <summary>
/// 验证显示器布局、边界判断和全屏检测
/// </summary>
public sealed class DisplayLayoutTests
{
    /// <summary>
    /// 创建一个不依赖真实硬件的显示器描述
    /// </summary>
    /// <param name="id">显示器标识</param>
    /// <param name="bounds">显示器边界</param>
    /// <param name="primary">是否为主显示器</param>
    /// <returns>显示器描述</returns>
    private static PetDisplay Display(string id, Rectangle bounds, bool primary = false)
    {
        return new PetDisplay(id, id, bounds, bounds, primary, IntPtr.Zero);
    }

    private static readonly PetDisplay _left = Display("left", new Rectangle(-3072, -462, 3072, 1920));
    private static readonly PetDisplay _main = Display("main", new Rectangle(0, 0, 1920, 1080), true);
    private static readonly PetDisplay _top = Display("top", new Rectangle(-3072, -742, 1424, 280));

    /// <summary>
    /// 默认只启用主显示器，禁用项失效时回退到主显示器
    /// </summary>
    [Fact]
    public void DefaultAndDisconnectedChoicesFallBackToPrimary()
    {
        Settings settings = new Settings();
        Assert.Same(_main, Assert.Single(DisplayLayout.Enabled([_left, _main, _top], settings)));
        settings.DisplayMode = "Selected";
        settings.DisabledDisplays.Add("main");
        settings.DisabledDisplays.Add("left");
        Assert.Same(_top, Assert.Single(DisplayLayout.Enabled([_left, _main, _top], settings)));
        Assert.Same(_main, Assert.Single(DisplayLayout.Enabled([_left, _main], settings)));
        Assert.Contains("main", settings.DisabledDisplays);
    }

    /// <summary>
    /// 固定分配在显示器重排或断开后仍能正确回退
    /// </summary>
    [Fact]
    public void PinsSurviveMonitorReorderingAndDisconnection()
    {
        Settings settings = new Settings { DisplayMode = "Roam" };
        settings.PetDisplays[2] = "top";
        Assert.Same(_top, DisplayLayout.Assign([_left, _top, _main], settings, 2, 0));
        Assert.Same(_main, DisplayLayout.Assign([_left, _main], settings, 2, 0));
        Assert.Same(_top, DisplayLayout.Assign([_main, _left, _top], settings, 2, 0));
        Assert.Same(_left, DisplayLayout.Assign([_main, _left, _top], settings, 3, 4));
    }

    /// <summary>
    /// 漫游只跨越共享边缘，并换算为各自窗口的本地坐标
    /// </summary>
    [Fact]
    public void RoamingCrossesOnlySharedEdgesAndUsesLocalCoordinates()
    {
        Assert.True(_left.Touches(_top));
        Assert.True(_left.Touches(_main));
        Assert.False(_main.Touches(_top));
        Assert.False(_main.Touches(Display("corner", new Rectangle(1920, 1080, 400, 800))));
        Assert.Equal((3072, 0), PetDesktop.Crossing(_left.Bounds, _main.Bounds));
        Assert.Equal((0, 3072), PetDesktop.Crossing(_main.Bounds, _left.Bounds));
        Assert.Equal((712, 712), PetDesktop.Crossing(_top.Bounds, _left.Bounds));
    }

    /// <summary>
    /// 全屏判定要求窗口覆盖整个显示器，包括任务栏区域
    /// </summary>
    [Fact]
    public void FullscreenRequiresTheWholeDisplayIncludingTheTaskbar()
    {
        Rectangle maximized = new Rectangle(0, 0, 1920, 1032);
        Assert.False(Desktop.Covers(maximized, _main.Bounds));
        Assert.True(Desktop.Covers(_main.Bounds, _main.Bounds));
        Assert.False(Desktop.Covers(_main.Bounds, _left.Bounds));
        Assert.True(Desktop.Covers(new Rectangle(-3071, -461, 3070, 1918), _left.Bounds));
        Assert.False(Desktop.Covers(_left.Bounds, _top.Bounds));
    }

    /// <summary>
    /// 副屏任务栏按所属显示器对齐，而不是套用主屏区域
    /// </summary>
    [Fact]
    public void SecondaryTaskbarAlignsWithItsOwnDisplay()
    {
        Rectangle work = new Rectangle(-3072, -742, 1424, 232);
        Rectangle taskbar = new Rectangle(-3072, -510, 1424, 48);

        Assert.Equal(_top.Bounds, Desktop.AlignToTaskbar(_top.Bounds, work, taskbar));
    }
}