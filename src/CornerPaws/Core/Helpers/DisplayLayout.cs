using CornerPaws.Properties;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;

namespace CornerPaws.Core.Helpers;

/// <summary>
/// 描述一个显示器的标识、边界、工作区和任务栏窗口
/// </summary>
/// <param name="Id">显示器稳定标识</param>
/// <param name="Device">设备名</param>
/// <param name="Bounds">显示器完整边界</param>
/// <param name="Work">扣除任务栏后的工作区</param>
/// <param name="Primary">是否为主显示器</param>
/// <param name="Taskbar">任务栏窗口句柄</param>
internal sealed record PetDisplay(string Id, string Device, Rectangle Bounds, Rectangle Work, bool Primary, IntPtr Taskbar)
{
    /// <summary>
    /// 返回宠物在该显示器上的可用区域，置顶时对齐任务栏
    /// </summary>
    /// <param name="topMost">是否处于置顶模式</param>
    /// <returns>宠物可占用的区域</returns>
    internal Rectangle Area(bool topMost)
    {
        if (topMost && Desktop.TryBounds(Taskbar, out Rectangle bar))
            return Desktop.AlignToTaskbar(Bounds, Work, bar);

        return Work;
    }

    /// <summary>
    /// 判断两个显示器是否共享一条边
    /// </summary>
    /// <param name="other">另一个显示器</param>
    /// <returns>共享边时返回 true</returns>
    internal bool Touches(PetDisplay other)
    {
        Rectangle a = Bounds;
        Rectangle b = other.Bounds;
        bool horizontal = (a.Right == b.Left || a.Left == b.Right) && a.Top < b.Bottom && b.Top < a.Bottom;
        bool vertical = (a.Bottom == b.Top || a.Top == b.Bottom) && a.Left < b.Right && b.Left < a.Right;

        return horizontal || vertical;
    }
}

/// <summary>
/// 枚举显示器、筛选启用项，并为宠物分配所在显示器
/// </summary>
internal static partial class DisplayLayout
{
    // 显示器枚举和任务栏查询所需的 Win32 函数
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool MonitorCallback(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);

    /// <summary>
    /// 对应 MONITORINFOEX 结构
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private unsafe struct MonitorInfo
    {
        public int Size;
        public int Left, Top, Right, Bottom;
        public int WorkLeft, WorkTop, WorkRight, WorkBottom;
        public uint Flags;
        public fixed char DeviceName[32];
    }

    /// <summary>
    /// 对应 DISPLAY_DEVICE 结构
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private unsafe struct DeviceInfo
    {
        public int Size;
        public fixed char Name[32];
        public fixed char Description[128];
        public uint Flags;
        public fixed char Id[128];
        public fixed char Key[128];
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorCallback callback, IntPtr data);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumDisplayDevicesW(string device, uint index, ref DeviceInfo info, uint flags);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowExW(IntPtr parent, IntPtr after, string className, string title);

    [LibraryImport("user32.dll")]
    private static partial IntPtr MonitorFromWindow(IntPtr window, uint flags);

    /// <summary>
    /// 判断两个窗口是否位于同一显示器
    /// </summary>
    /// <param name="first">第一个窗口</param>
    /// <param name="second">第二个窗口</param>
    /// <returns>位于同一显示器时返回 true</returns>
    internal static bool SameMonitor(IntPtr first, IntPtr second)
    {
        return second != IntPtr.Zero && MonitorFromWindow(first, 2) == MonitorFromWindow(second, 2);
    }

    /// <summary>
    /// 查找指定显示器对应的任务栏窗口
    /// </summary>
    /// <param name="monitor">显示器句柄</param>
    /// <param name="primary">是否为主显示器</param>
    /// <returns>任务栏窗口句柄，找不到时为零</returns>
    private static IntPtr FindTaskbar(IntPtr monitor, bool primary)
    {
        string name = primary ? "Shell_TrayWnd" : "Shell_SecondaryTrayWnd";
        IntPtr handle = IntPtr.Zero;
        while ((handle = FindWindowExW(IntPtr.Zero, handle, name, null)) != IntPtr.Zero)
        {
            if (primary || MonitorFromWindow(handle, 2) == monitor)
                return handle;
        }

        return IntPtr.Zero;
    }

    /// <summary>
    /// 枚举所有显示器，读取标识、边界、工作区和任务栏
    /// </summary>
    /// <returns>按设备名排序的显示器列表</returns>
    internal static unsafe PetDisplay[] Read()
    {
        List<PetDisplay> displays = new List<PetDisplay>(4);
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, dc, rect, data) =>
        {
            MonitorInfo info = new MonitorInfo { Size = sizeof(MonitorInfo) };
            if (!GetMonitorInfoW(monitor, ref info))
                return true;

            string name = ReadDeviceString(info.DeviceName, 32);
            DeviceInfo device = new DeviceInfo { Size = sizeof(DeviceInfo) };
            string id = EnumDisplayDevicesW(name, 0, ref device, 1) && device.Id[0] != '\0'
                ? ReadDeviceString(device.Id, 128)
                : name;
            bool primary = (info.Flags & 1) != 0;
            Rectangle bounds = Rectangle.FromLTRB(info.Left, info.Top, info.Right, info.Bottom);
            Rectangle work = Rectangle.FromLTRB(info.WorkLeft, info.WorkTop, info.WorkRight, info.WorkBottom);
            displays.Add(new PetDisplay(id, name, bounds, work, primary, FindTaskbar(monitor, primary)));

            return true;
        }, IntPtr.Zero);
        if (displays.Count == 0)
        {
            Rectangle bounds = new Rectangle(0, 0, Desktop.Width, Desktop.Height);
            displays.Add(new PetDisplay("Primary", "Primary", bounds, bounds, true, IntPtr.Zero));
        }

        return displays.OrderBy(display => display.Device, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// <summary>
    /// 读取固定长度字符缓冲区中的字符串
    /// </summary>
    /// <param name="buffer">字符缓冲区</param>
    /// <param name="capacity">缓冲区容量</param>
    /// <returns>截断到第一个空字符的字符串</returns>
    private static unsafe string ReadDeviceString(char* buffer, int capacity)
    {
        ReadOnlySpan<char> text = new ReadOnlySpan<char>(buffer, capacity);
        int end = text.IndexOf('\0');

        return new string(end < 0 ? text : text[..end]);
    }

    /// <summary>
    /// 根据设置筛选要显示宠物的显示器
    /// </summary>
    /// <param name="displays">全部显示器</param>
    /// <param name="settings">当前设置</param>
    /// <returns>启用的显示器，至少包含主显示器</returns>
    internal static PetDisplay[] Enabled(PetDisplay[] displays, Settings settings)
    {
        PetDisplay primary = displays.FirstOrDefault(display => display.Primary) ?? displays[0];
        if (settings.DisplayMode == "Primary")
            return [primary];

        PetDisplay[] enabled = displays.Where(display => !settings.DisabledDisplays.Contains(display.Id)).ToArray();

        return enabled.Length != 0 ? enabled : [primary];
    }

    /// <summary>
    /// 为宠物选择所在显示器，优先使用固定分配，否则按序号轮换
    /// </summary>
    /// <param name="enabled">启用的显示器</param>
    /// <param name="settings">当前设置</param>
    /// <param name="petId">宠物标识</param>
    /// <param name="index">宠物在启用列表中的序号</param>
    /// <returns>分配给该宠物的显示器</returns>
    internal static PetDisplay Assign(PetDisplay[] enabled, Settings settings, long petId, int index)
    {
        if (settings.PetDisplays.TryGetValue(petId, out string id))
            return enabled.FirstOrDefault(display => display.Id == id) ?? enabled.FirstOrDefault(display => display.Primary) ?? enabled[0];

        return enabled[index % enabled.Length];
    }
}
