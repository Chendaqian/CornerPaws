using CornerPaws.Properties;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Threading;

namespace CornerPaws.Views;

/// <summary>
/// 管理每块显示器上的宠物覆盖窗口，并驱动移动、拖拽和全屏隐藏
/// </summary>
internal sealed class PetDesktop : IDisposable
{
    private readonly DispatcherTimer _render = new DispatcherTimer();
    private readonly DispatcherTimer _check = new DispatcherTimer();
    private readonly List<PetOverlayWindow> _windows = new List<PetOverlayWindow>(4);
    private readonly Dictionary<Pet, (PetOverlayWindow Destination, int Exit, int Entry)> _routes = new Dictionary<Pet, (PetOverlayWindow, int, int)>(Settings.PetLimit);
    private readonly Func<Pet, int?> _chooseExit;
    private Pet _held;
    private bool _disposed;
    private long _nextTaskbarCheck;
    private PetDisplay[] _enabled = [];
    private HashSet<PetDisplay> _fullscreen;
    private Settings _liveBehavior;

    /// <summary>
    /// 当前用于预览的行为设置，没有预览时使用正式设置
    /// </summary>
    internal Settings Behavior => _liveBehavior ?? Settings.Default;

    /// <summary>
    /// 当前显示器列表
    /// </summary>
    internal PetDisplay[] Displays { get; private set; } = DisplayLayout.Read();

    /// <summary>
    /// 显示器布局发生变化时触发
    /// </summary>
    internal event Action DisplaysChanged;

    /// <summary>
    /// 创建渲染和可见性检查计时器，并开始监听显示器变化
    /// </summary>
    internal PetDesktop()
    {
        _chooseExit = ChooseExit;
        _render.Interval = TimeSpan.FromMilliseconds(1000.0 / Settings.FramesPerSecond);
        _render.Tick += (sender, args) => Render();
        _check.Interval = TimeSpan.FromMilliseconds(350);
        _check.Tick += (sender, args) => RefreshVisibility();
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        SystemEvents.UserPreferenceChanged += OnDisplayChanged;
        Reposition();
        _check.Start();
    }

    /// <summary>
    /// 显示器设置或系统缩放变化时，重新读取布局并重建窗口
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">事件参数</param>
    private void OnDisplayChanged(object sender, EventArgs args)
    {
        _check.Dispatcher.InvokeAsync(() =>
        {
            if (_disposed)
                return;

            PetDisplay[] displays = DisplayLayout.Read();
            if (Displays.SequenceEqual(displays))
                return;

            Displays = displays;
            PetManager.SetBounds(PetManager.MinX, PetManager.MaxX);
            Reposition();
            DisplaysChanged?.Invoke();
        });
    }

    /// <summary>
    /// 按当前显示器布局重新创建覆盖窗口并放置宠物
    /// </summary>
    internal void Reposition()
    {
        if (_disposed)
            return;

        CloseWindows();
        Settings settings = Settings.Default;
        _enabled = DisplayLayout.Enabled(Displays, settings);
        _nextTaskbarCheck = 0;
        int index = 0;
        foreach (Pet pet in PetManager.GetActivePets())
        {
            PetDisplay display = DisplayLayout.Assign(_enabled, settings, pet.id, index++);
            if (pet.DisplayId != display.Id)
            {
                pet.Position.X = pet.DisplayId == null
                    ? (int)(pet.Position.X * (double)display.Bounds.Width / Desktop.Width)
                    : display.Bounds.Width / 2;
                pet.DisplayId = display.Id;
                pet.InitializeMotion();
            }
        }

        int height = ContentHeight();
        foreach (PetDisplay display in _enabled)
        {
            PetOverlayWindow window = new PetOverlayWindow(this, display, height);
            _windows.Add(window);
            window.Show();
            window.Place();
        }
        RefreshVisibility();
        Render();
    }

    /// <summary>
    /// 计算覆盖窗口需要的高度，需容纳最高的宠物
    /// </summary>
    /// <returns>内容高度，至少 100 像素</returns>
    private int ContentHeight()
    {
        int height = 100;
        foreach (Pet pet in PetManager.GetActivePets())
            height = Math.Max(height, (int)Math.Ceiling(pet.FrameSize.Height * pet.Scale * Behavior.ScaleFor(pet.id)));

        return height;
    }

    /// <summary>
    /// 应用预览行为，调整窗口高度和可见性
    /// </summary>
    /// <param name="preview">预览设置，null 表示恢复正式设置</param>
    internal void RefreshBehavior(Settings preview)
    {
        _liveBehavior = preview;
        int height = ContentHeight();
        foreach (PetOverlayWindow window in _windows)
            window.SetContentHeight(height);
        UpdateVisibility();
    }

    /// <summary>
    /// 根据全屏状态和边界编辑状态更新窗口可见性
    /// </summary>
    internal void RefreshVisibility()
    {
        if (_disposed)
            return;

        _fullscreen = Settings.Default.HideFullscreen
            ? Desktop.FullscreenDisplays(_enabled)
            : null;
        UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        bool render = false;
        IReadOnlyList<Pet> pets = PetManager.GetActivePets();
        foreach (PetOverlayWindow window in _windows)
        {
            bool visible = _fullscreen?.Contains(window.Display) != true;
            window.SetVisible(visible);
            render |= visible && PetManager.BordersVisible;
            for (int index = 0; index < pets.Count; index++)
            {
                Pet pet = pets[index];
                if (pet.DisplayId != window.Display.Id)
                    continue;
                if (!visible && pet.Flight != null)
                    pet.InitializeMotion();
                render |= visible;
            }
        }
        if (!render && _render.IsEnabled)
        {
            foreach (PetOverlayWindow window in _windows)
            {
                if (window.IsVisible)
                    window.Render(_held);
            }
        }
        _render.IsEnabled = render;
    }

    /// <summary>
    /// 返回宠物所在的覆盖窗口
    /// </summary>
    /// <param name="pet">宠物</param>
    /// <returns>对应窗口</returns>
    /// <exception cref="InvalidOperationException">宠物没有分配显示器</exception>
    private PetOverlayWindow WindowFor(Pet pet)
    {
        foreach (PetOverlayWindow window in _windows)
        {
            if (window.Display.Id == pet.DisplayId)
                return window;
        }

        throw new InvalidOperationException("No display assigned to pet.");
    }

    /// <summary>
    /// 为漫游模式选择相邻显示器，返回离开当前显示器的横坐标
    /// </summary>
    /// <param name="pet">要跨屏的宠物</param>
    /// <returns>出口横坐标，留在本屏时返回 null</returns>
    private int? ChooseExit(Pet pet)
    {
        if (PetManager.BordersVisible || _windows.Count < 2 || Settings.Default.DisplayMode != "Roam" || Settings.Default.PetDisplays.ContainsKey(pet.id)
            || RandomG.GetNextInt(0, 3) != 0)
        {
            return null;
        }

        PetOverlayWindow source = WindowFor(pet);
        PetOverlayWindow[] neighbors = _windows.Where(window => window.IsVisible && source.Display.Touches(window.Display)).ToArray();
        if (neighbors.Length == 0)
            return null;

        PetOverlayWindow destination = neighbors[RandomG.GetNextInt(0, neighbors.Length)];
        (int exit, int entry) = Crossing(source.Area, destination.Area);
        exit = source.ClampX(pet, exit, true);
        _routes[pet] = (destination, exit, entry);

        return exit;
    }

    /// <summary>
    /// 计算宠物从一块显示器走到相邻显示器的出口和入口坐标
    /// </summary>
    /// <param name="from">起点显示器区域</param>
    /// <param name="to">目标显示器区域</param>
    /// <returns>出口和入口的横坐标</returns>
    internal static (int Exit, int Entry) Crossing(Rectangle from, Rectangle to)
    {
        if (from.Right <= to.Left)
            return (from.Width, 0);
        if (from.Left >= to.Right)
            return (0, to.Width);

        int middle = (Math.Max(from.Left, to.Left) + Math.Min(from.Right, to.Right)) / 2;

        return (middle - from.Left, middle - to.Left);
    }

    /// <summary>
    /// 查找指针所在且允许放置该宠物的显示器窗口
    /// </summary>
    /// <param name="cursor">指针屏幕坐标</param>
    /// <param name="pet">被拖拽的宠物</param>
    /// <returns>目标窗口，找不到时为 null</returns>
    private PetOverlayWindow DropTarget(Point cursor, Pet pet)
    {
        return _windows.FirstOrDefault(window => window.IsVisible && window.Display.Bounds.Contains(cursor) &&
            (window.Display.Id == pet.DisplayId || !Settings.Default.PetDisplays.ContainsKey(pet.id)));
    }

    /// <summary>
    /// 返回拖拽预览使用的缩放
    /// </summary>
    /// <param name="cursor">指针屏幕坐标</param>
    /// <param name="pet">被拖拽的宠物</param>
    /// <returns>预览缩放</returns>
    internal float DragScale(Point cursor, Pet pet) => (DropTarget(cursor, pet) ?? WindowFor(pet)).ScaleFor(pet);

    /// <summary>
    /// 推进所有宠物的移动和飞行，并绘制每一块显示器
    /// </summary>
    private void Render()
    {
        long now = Environment.TickCount64;
        if (now >= _nextTaskbarCheck && (Settings.Default.TopMost || PetManager.BordersVisible))
        {
            _nextTaskbarCheck = now + 200;
            IntPtr menu = Desktop.StartMenuWindow();
            foreach (PetOverlayWindow window in _windows)
            {
                if (window.IsVisible && window.Topmost)
                    window.AlignWithTaskbar(menu);
            }
        }

        bool avoid = Behavior.Interaction == "Avoid";
        Point pointer = avoid ? Desktop.GetPointer() : default;
        IReadOnlyList<Pet> pets = PetManager.GetActivePets();
        for (int index = 0; index < pets.Count; index++)
        {
            Pet pet = pets[index];
            PetOverlayWindow window = WindowFor(pet);
            if (pet == _held || !window.IsVisible)
                continue;

            window.Fit(pet);
            if (pet.Flight != null)
            {
                window.AdvanceFlight(pet);
                continue;
            }

            Point? local = avoid && window.Display.Bounds.Contains(pointer)
                ? new Point(pointer.X - window.Area.Left, pointer.Y - window.Floor)
                : null;
            pet.Petcontroler.AdvanceMotion(local, window.LeftGrip, window.RightGrip, Behavior, _chooseExit);
            if (!_routes.TryGetValue(pet, out (PetOverlayWindow Destination, int Exit, int Entry) route))
                continue;
            if (!route.Destination.IsVisible || pet.Petcontroler.state is PetStates.scared or PetStates.pet || PetManager.BordersVisible)
            {
                _routes.Remove(pet);
                continue;
            }
            if (pet.Position.X != route.Exit)
                continue;

            _routes.Remove(pet);
            pet.DisplayId = route.Destination.Display.Id;
            route.Destination.Fit(pet);
            pet.Position.X = route.Destination.ClampX(pet, route.Entry, true);
            pet.InitializeMotion();
            pet.Petcontroler.WalkTo((route.Destination.LeftGrip + route.Destination.RightGrip) / 2);
        }
        foreach (PetOverlayWindow window in _windows)
        {
            if (window.IsVisible)
                window.Render(_held);
        }
    }

    /// <summary>
    /// 开始拖拽宠物，暂停其正常移动
    /// </summary>
    /// <param name="pet">被拖拽的宠物</param>
    internal void Hold(Pet pet)
    {
        _routes.Remove(pet);
        _held = pet;
        pet.Flight = null;
        pet.Petanimator.PlayFlightAnimation(true);
    }

    /// <summary>
    /// 松开被拖拽的宠物，按落点和速度开始飞行
    /// </summary>
    /// <param name="location">松手时的指针位置，未在任何显示器上时为 null</param>
    /// <param name="footY">宠物脚下的屏幕纵坐标</param>
    /// <param name="velocity">每帧初速度</param>
    internal void Release(Point? location, int footY, PointF velocity)
    {
        Pet pet = _held;
        _held = null;
        if (pet == null)
            return;

        PetOverlayWindow target = location.HasValue ? DropTarget(location.Value, pet) : null;
        if (target == null)
        {
            pet.InitializeMotion();
            return;
        }

        pet.DisplayId = target.Display.Id;
        target.StartFlight(pet, location.Value.X - target.Area.Left, footY - target.Floor, velocity);
    }

    /// <summary>
    /// 关闭全部覆盖窗口，并重置宠物位置
    /// </summary>
    private void CloseWindows()
    {
        _render.Stop();
        _routes.Clear();
        foreach (PetOverlayWindow window in _windows)
            window.Close();
        foreach (Pet pet in PetManager.GetActivePets())
        {
            if (pet.Flight != null || pet.Position.Y != 0)
                pet.InitializeMotion();
        }
        _held = null;
        _windows.Clear();
    }

    /// <summary>
    /// 停止计时器、取消事件订阅并关闭所有窗口
    /// </summary>
    public void Dispose()
    {
        _disposed = true;
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        SystemEvents.UserPreferenceChanged -= OnDisplayChanged;
        _render.Stop();
        _check.Stop();
        CloseWindows();
    }
}