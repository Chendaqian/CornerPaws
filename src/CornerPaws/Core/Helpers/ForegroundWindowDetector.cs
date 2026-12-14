using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

namespace CornerPaws.Core.Helpers;

/// <summary>
/// 封装桌面窗口、任务栏和全屏检测所需的 Win32 调用
/// </summary>
internal static partial class Desktop
{
    private static IntPtr _foreground;
    private static IntPtr _startMenu;

    // 窗口、指针和 DWM 查询所需的 Win32 函数
    [LibraryImport("user32.dll")]
    private static partial IntPtr GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr window, out int processId);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool WindowCallback(IntPtr window, IntPtr data);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumWindows(WindowCallback callback, IntPtr data);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(IntPtr window);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetClassNameW(IntPtr window, Span<char> name, int size);

    [LibraryImport("user32.dll")]
    private static partial int GetWindowLongW(IntPtr window, int index);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetClientRect(IntPtr window, out Bounds bounds);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ClientToScreen(IntPtr window, ref NativePoint point);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(IntPtr handle, out Bounds bounds);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out NativePoint point);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetWindow(IntPtr window, uint command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    /// <summary>
    /// 对应 RECT 结构
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds
    {
        public int Left, Top, Right, Bottom;
    }

    /// <summary>
    /// 对应 POINT 结构
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X, Y;
    }

    /// <summary>
    /// 主显示器宽度，单位像素
    /// </summary>
    internal static int Width => GetSystemMetrics(0);

    /// <summary>
    /// 主显示器高度，单位像素
    /// </summary>
    internal static int Height => GetSystemMetrics(1);

    /// <summary>
    /// 读取窗口的屏幕矩形
    /// </summary>
    /// <param name="window">窗口句柄</param>
    /// <param name="area">窗口矩形</param>
    /// <returns>读取成功时返回 true</returns>
    internal static bool TryBounds(IntPtr window, out Rectangle area)
    {
        area = Rectangle.Empty;
        if (window == IntPtr.Zero || !GetWindowRect(window, out Bounds rect))
            return false;

        area = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);

        return true;
    }

    /// <summary>
    /// 移动并调整窗口，同时保持不激活和不改变层级
    /// </summary>
    /// <param name="window">窗口句柄</param>
    /// <param name="bounds">目标矩形</param>
    internal static void Position(IntPtr window, Rectangle bounds)
    {
        const uint noZOrderOrActivation = 0x0014;
        SetWindowPos(window, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height, noZOrderOrActivation);
    }

    /// <summary>
    /// 任务栏横跨屏幕底部时，把宠物区域延伸到屏幕底部
    /// </summary>
    /// <param name="screen">显示器完整边界</param>
    /// <param name="area">工作区</param>
    /// <param name="bar">任务栏矩形</param>
    /// <returns>对齐后的宠物区域</returns>
    internal static Rectangle AlignToTaskbar(Rectangle screen, Rectangle area, Rectangle bar)
    {
        if (bar.Width >= screen.Width && bar.Bottom >= screen.Bottom && bar.Top > screen.Top)
            return Rectangle.FromLTRB(area.Left, area.Top, area.Right, screen.Bottom);

        return area;
    }

    /// <summary>
    /// 从任务视图的窗口预览中排除指定窗口
    /// </summary>
    /// <param name="window">窗口句柄</param>
    internal static void ExcludeFromPeek(IntPtr window)
    {
        const int excludedFromPeek = 12;
        int enabled = 1;
        DwmSetWindowAttribute(window, excludedFromPeek, ref enabled, sizeof(int));
    }

    /// <summary>
    /// 返回当前前台窗口中的开始菜单或搜索面板
    /// </summary>
    /// <returns>系统外壳窗口句柄，不是此类窗口时为零</returns>
    internal static IntPtr StartMenuWindow()
    {
        IntPtr foreground = GetForegroundWindow();
        if (foreground == _foreground)
            return _startMenu;

        _foreground = foreground;
        _startMenu = IntPtr.Zero;
        Span<char> name = stackalloc char[256];
        int length = GetClassNameW(foreground, name, name.Length);
        if (length != 0 && IsShellMenu(foreground, new string(name[..length])))
            _startMenu = foreground;

        return _startMenu;
    }

    /// <summary>
    /// 判断窗口是否为开始菜单、搜索面板等系统外壳菜单
    /// </summary>
    /// <param name="window">窗口句柄</param>
    /// <param name="className">窗口类名</param>
    /// <returns>属于系统外壳菜单时返回 true</returns>
    private static bool IsShellMenu(IntPtr window, string className)
    {
        if (className is not ("Windows.UI.Core.CoreWindow" or "Windows.UI.Composition.DesktopWindowContentBridge" or "XamlExplorerHostIslandWindow"))
            return false;
        if (GetWindowThreadProcessId(window, out int processId) == 0)
            return false;

        try
        {
            using Process process = Process.GetProcessById(processId);

            return process.ProcessName is "StartMenuExperienceHost" or "SearchHost" or "SearchApp" or "ShellExperienceHost";
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// 仅在任务栏遮挡宠物时，把覆盖窗口重新提到任务栏上方
    /// </summary>
    /// <param name="overlay">宠物覆盖窗口</param>
    /// <param name="taskbar">任务栏窗口</param>
    internal static void KeepAboveTaskbar(IntPtr overlay, IntPtr taskbar)
    {
        const uint previousWindow = 3;
        const uint noSize = 0x0001;
        const uint noMove = 0x0002;
        const uint noActivate = 0x0010;
        if (taskbar == IntPtr.Zero)
            return;

        // 只在任务栏盖住宠物时调整层级，避免持续抢占其他置顶窗口
        IntPtr current = overlay;
        for (int index = 0; index < 128; index++)
        {
            current = GetWindow(current, previousWindow);
            if (current == IntPtr.Zero)
                break;
            if (current != taskbar)
                continue;

            SetWindowPos(overlay, new IntPtr(-1), 0, 0, 0, 0, noSize | noMove | noActivate);
            break;
        }
    }

    /// <summary>
    /// 读取指针的屏幕坐标
    /// </summary>
    /// <returns>指针位置</returns>
    internal static Point GetPointer()
    {
        GetCursorPos(out NativePoint point);

        return new Point(point.X, point.Y);
    }

    /// <summary>
    /// 找出被全屏窗口完全覆盖的显示器
    /// </summary>
    /// <param name="displays">要检查的显示器</param>
    /// <returns>处于全屏状态的显示器集合</returns>
    internal static HashSet<PetDisplay> FullscreenDisplays(PetDisplay[] displays)
    {
        List<PetDisplay> pending = new List<PetDisplay>(displays);
        HashSet<PetDisplay> fullscreen = new HashSet<PetDisplay>();
        char[] name = new char[256];
        EnumWindows((window, data) =>
        {
            if (!IsWindowVisible(window) || IsIconic(window) || !TryBounds(window, out Rectangle bounds))
                return true;

            for (int index = pending.Count - 1; index >= 0; index--)
            {
                PetDisplay display = pending[index];
                if (!Covers(bounds, display.Work))
                    continue;
                if (!TryVisibleClient(window, name, out Rectangle client))
                    break;

                // 只检查每块屏幕上最靠前且覆盖工作区的窗口，忽略被最大化窗口挡住的视频
                pending.RemoveAt(index);
                if (Covers(client, display.Bounds))
                    fullscreen.Add(display);
            }

            return pending.Count > 0;
        }, IntPtr.Zero);

        return fullscreen;
    }

    /// <summary>
    /// 判断窗口是否完整覆盖目标区域
    /// </summary>
    /// <param name="window">窗口矩形</param>
    /// <param name="area">目标区域</param>
    /// <returns>完整覆盖时返回 true</returns>
    internal static bool Covers(Rectangle window, Rectangle area)
    {
        // 混合缩放时允许边缘有一个物理像素的舍入误差
        area.Inflate(-1, -1);

        return window.Contains(area);
    }

    /// <summary>
    /// 判断窗口是否为可见的普通应用窗口，并读取客户区矩形
    /// </summary>
    /// <param name="window">窗口句柄</param>
    /// <param name="name">用于读取类名的缓冲区</param>
    /// <param name="client">窗口客户区矩形</param>
    /// <returns>窗口可用于全屏判断时返回 true</returns>
    private static bool TryVisibleClient(IntPtr window, Span<char> name, out Rectangle client)
    {
        const int extendedStyle = -20;
        const int transparent = 0x20;
        const int cloaked = 14;
        client = Rectangle.Empty;
        if ((GetWindowLongW(window, extendedStyle) & transparent) != 0 ||
            (DwmGetWindowAttribute(window, cloaked, out int hidden, sizeof(int)) == 0 && hidden != 0))
        {
            return false;
        }

        int length = GetClassNameW(window, name, name.Length);
        if (length == 0)
            return false;

        GetWindowThreadProcessId(window, out int processId);
        string className = new string(name[..length]);
        if (processId == Environment.ProcessId || className is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" ||
            IsShellMenu(window, className) || !GetClientRect(window, out Bounds rect))
        {
            return false;
        }

        NativePoint origin = default;
        if (!ClientToScreen(window, ref origin))
            return false;

        client = new Rectangle(origin.X, origin.Y, rect.Right, rect.Bottom);

        return true;
    }
}