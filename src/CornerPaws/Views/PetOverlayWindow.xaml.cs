using CornerPaws.Properties;
using CornerPaws.Views.Controls;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using PixelPoint = System.Drawing.Point;
using PointF = System.Drawing.PointF;
using Rectangle = System.Drawing.Rectangle;

namespace CornerPaws.Views;

/// <summary>
/// 每块显示器上的透明覆盖窗口，负责绘制宠物并处理鼠标交互
/// </summary>
public partial class PetOverlayWindow : Window
{
    private readonly PetDesktop _desktop;
    private readonly PetThrowGesture _gesture = new PetThrowGesture();
    private int _contentHeight;
    private bool _airborne;
    private int DrawingBaseline => _airborne ? Floor - Area.Top : _baseline;
    private int _baseline;
    private float _dpi = 1;
    private IntPtr _handle;
    private int _drag;
    private int _hover;
    private Pet _pressed;
    private PixelPoint _start;
    private Window _preview;
    private Image _previewImage;
    private IntPtr _previewHandle;
    private Rectangle _previewBounds;
    private bool _passThrough;

    /// <summary>
    /// 窗口对应的显示器
    /// </summary>
    internal PetDisplay Display { get; }

    /// <summary>
    /// 宠物可使用的屏幕区域
    /// </summary>
    internal Rectangle Area { get; }

    /// <summary>
    /// 宠物脚下的屏幕纵坐标
    /// </summary>
    internal int Floor { get; private set; }

    private double Ratio { get; }

    /// <summary>
    /// 左边界把手的横坐标
    /// </summary>
    internal int LeftGrip => (int)Math.Round(PetManager.MinX * Ratio);

    /// <summary>
    /// 右边界把手的横坐标
    /// </summary>
    internal int RightGrip => (int)Math.Round(PetManager.MaxX * Ratio);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr window, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static partial int SetWindowLong(IntPtr window, int index, int value);

    /// <summary>
    /// 设置窗口的工具窗口样式和鼠标穿透
    /// </summary>
    /// <param name="handle">窗口句柄</param>
    /// <param name="passThrough">是否让鼠标穿透窗口</param>
    private static void SetInputMode(IntPtr handle, bool passThrough)
    {
        const int extendedStyle = -20;
        const int toolWindow = 0x80;
        const int noActivate = 0x08000000;
        const int transparent = 0x20;
        int style = GetWindowLong(handle, extendedStyle) | toolWindow | noActivate;
        SetWindowLong(handle, extendedStyle, passThrough ? style | transparent : style & ~transparent);
    }

    /// <summary>
    /// 为指定显示器创建覆盖窗口，并绑定拖拽和尺寸变化事件
    /// </summary>
    /// <param name="desktop">所属的桌面宠物管理器</param>
    /// <param name="display">目标显示器</param>
    /// <param name="height">初始内容高度</param>
    internal PetOverlayWindow(PetDesktop desktop, PetDisplay display, int height)
    {
        _desktop = desktop;
        Display = display;
        Area = display.Area(Settings.Default.TopMost);
        Ratio = (double)Area.Width / Desktop.Width;
        Floor = CalculateFloor(Area.Bottom, Display.Work.Bottom, Settings.Default.Spaces, Settings.Default.AlignToTaskbarTop, false);
        _contentHeight = height;
        InitializeComponent();
        Topmost = Settings.Default.TopMost;
        Width = Area.Width;
        Height = height;
        SourceInitialized += (sender, args) =>
        {
            _handle = new WindowInteropHelper(this).Handle;
            SetInputMode(_handle, false);
            Desktop.ExcludeFromPeek(_handle);
        };
        DpiChanged += (sender, args) => Dispatcher.InvokeAsync(Place);
        LostMouseCapture += (sender, args) => EndDrag();
        Closed += (sender, args) =>
        {
            _handle = IntPtr.Zero;
            EndDrag();
        };
    }

    /// <summary>
    /// 按当前 DPI 和内容高度把窗口放到地面线上
    /// </summary>
    internal void Place()
    {
        if (_handle == IntPtr.Zero)
            return;

        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        _dpi = (float)dpi.DpiScaleY;
        _baseline = Math.Max(1, Math.Min((int)Math.Ceiling(_contentHeight * _dpi), Floor - Area.Top));
        int baseline = DrawingBaseline;
        Desktop.Position(_handle, new Rectangle(Area.Left, Floor - baseline, Area.Width, baseline));
        Surface.SetDpi(dpi);
    }

    /// <summary>
    /// 调整窗口内容高度，必要时重新放置
    /// </summary>
    /// <param name="height">新的内容高度</param>
    internal void SetContentHeight(int height)
    {
        if (_contentHeight == height)
            return;

        _contentHeight = height;
        Place();
    }

    /// <summary>
    /// 计算指定垂直间距和开始菜单状态下的地面坐标
    /// </summary>
    /// <param name="areaBottom">宠物区域底边</param>
    /// <param name="workBottom">工作区底边</param>
    /// <param name="spaces">用户设置的垂直间距</param>
    /// <param name="alignToTaskbarTop">是否贴齐任务栏上沿</param>
    /// <param name="menuOpen">开始菜单是否在当前显示器打开</param>
    /// <returns>宠物脚下的屏幕纵坐标</returns>
    internal static int CalculateFloor(int areaBottom, int workBottom, int spaces, bool alignToTaskbarTop, bool menuOpen)
    {
        if (alignToTaskbarTop)
            return workBottom;

        int floor = areaBottom - spaces;

        return menuOpen
            ? Math.Min(floor, workBottom)
            : floor;
    }

    /// <summary>
    /// 开始菜单弹出时按需避让任务栏，结束后恢复原位置和层级
    /// </summary>
    /// <param name="menu">开始菜单窗口句柄，没有时为 IntPtr.Zero</param>
    internal void AlignWithTaskbar(IntPtr menu)
    {
        // 开始菜单打开时仅避让任务栏，不重复叠加用户设置的垂直间距
        bool menuOpen = menu != IntPtr.Zero && DisplayLayout.SameMonitor(menu, Display.Taskbar);
        int floor = CalculateFloor(Area.Bottom, Display.Work.Bottom, Settings.Default.Spaces, Settings.Default.AlignToTaskbarTop, menuOpen);
        if (floor != Floor)
        {
            Floor = floor;
            Place();
        }
        if (!menuOpen)
            Desktop.KeepAboveTaskbar(_handle, Display.Taskbar);
    }

    /// <summary>
    /// 计算宠物在该显示器上可用的缩放
    /// </summary>
    /// <param name="pet">宠物</param>
    /// <returns>实际缩放</returns>
    internal float ScaleFor(Pet pet)
    {
        return pet.FittedScale(Area.Width, _baseline, _desktop.Behavior.ScaleFor(pet.id) * _dpi);
    }

    /// <summary>
    /// 按当前显示器尺寸更新宠物的缩放和活动边界
    /// </summary>
    /// <param name="pet">宠物</param>
    internal void Fit(Pet pet)
    {
        pet.FitToDisplay(Area.Width, _baseline, _desktop.Behavior.ScaleFor(pet.id) * _dpi);
    }

    /// <summary>
    /// 在指定位置开始飞行
    /// </summary>
    /// <param name="pet">被抛出的宠物</param>
    /// <param name="x">起始横坐标</param>
    /// <param name="y">起始纵坐标</param>
    /// <param name="velocity">每帧初速度</param>
    internal void StartFlight(Pet pet, int x, int y, PointF velocity)
    {
        Fit(pet);
        pet.Position = new PixelPoint(ClampX(pet, x, Settings.Default.ForceBoundary),
            Math.Clamp(y, Ceiling(pet), 0));
        pet.Flight = new PetFlight(pet.Position, velocity, _dpi);
    }

    /// <summary>
    /// 推进宠物的飞行，并在落地后恢复待机
    /// </summary>
    /// <param name="pet">飞行中的宠物</param>
    internal void AdvanceFlight(Pet pet)
    {
        bool forced = Settings.Default.ForceBoundary;
        int left = ClampX(pet, 0, forced);
        int right = ClampX(pet, Area.Width, forced);
        bool landed = pet.Flight.Advance(left, right, Ceiling(pet), _dpi, out pet.Position);
        if (landed)
            pet.InitializeMotion();
        else if (pet.Flight.Airborne)
            pet.Petanimator.PlayFlightAnimation(false);
        else
            pet.Petanimator.PlayIdleAnimation();
    }

    /// <summary>
    /// 计算宠物飞行时允许到达的最高纵坐标
    /// </summary>
    /// <param name="pet">宠物</param>
    /// <returns>天花板纵坐标，不超过 0</returns>
    private int Ceiling(Pet pet)
    {
        int height = (int)Math.Ceiling(pet.FrameSize.Height * pet.Scale * pet.DisplayScale);

        return Math.Min(0, Area.Top - Floor + height);
    }

    /// <summary>
    /// 把宠物的横坐标限制在活动边界内
    /// </summary>
    /// <param name="pet">宠物</param>
    /// <param name="x">待限制的横坐标</param>
    /// <param name="enforce">是否同时限制在用户设置的边界内</param>
    /// <returns>限制后的横坐标</returns>
    internal int ClampX(Pet pet, int x, bool enforce)
    {
        enforce &= _desktop.Behavior.BoundaryEnabled;
        int margin = Math.Min(Area.Width / 2, pet.EdgeMargin);
        int left = enforce ? Math.Max(margin, LeftGrip) : margin;
        int right = enforce ? Math.Min(Area.Width - margin, RightGrip) : Area.Width - margin;

        return left <= right ? Math.Clamp(x, left, right) : Math.Clamp(x, margin, Area.Width - margin);
    }

    /// <summary>
    /// 更新窗口可见性、鼠标穿透和置顶状态
    /// </summary>
    /// <param name="visible">是否显示宠物</param>
    internal void SetVisible(bool visible)
    {
        bool passThrough = _desktop.Behavior.Interaction == "Observe" && !PetManager.BordersVisible;
        if (!visible || passThrough || (_drag != 0 && !PetManager.BordersVisible))
            EndDrag();
        if (passThrough != _passThrough)
        {
            _passThrough = passThrough;
            SetInputMode(_handle, passThrough);
        }
        if (visible != IsVisible)
        {
            if (visible)
            {
                Show();
                Place();
            }
            else
                Hide();
        }
        bool topmost = Settings.Default.TopMost || PetManager.BordersVisible;
        if (Topmost != topmost)
            Topmost = topmost;
        if (visible && WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
    }

    /// <summary>
    /// 绘制一帧宠物画面，并更新拖拽预览和手势采样
    /// </summary>
    /// <param name="held">正在被拖拽的宠物</param>
    internal void Render(Pet held)
    {
        bool airborne = false;
        IReadOnlyList<Pet> pets = PetManager.GetActivePets();
        for (int index = 0; index < pets.Count; index++)
        {
            Pet pet = pets[index];
            if (pet.DisplayId == Display.Id && pet.Flight?.Airborne == true)
            {
                airborne = true;
                break;
            }
        }
        if (_airborne != airborne)
        {
            _airborne = airborne;
            Place();
        }
        if (_previewImage != null)
        {
            _previewImage.Source = _pressed.GetCurrentImage();
            PixelPoint cursor = Desktop.GetPointer();
            _gesture.AddSample(cursor, Environment.TickCount64);
            UpdatePreviewBounds(cursor);
        }
        Surface.RenderFrame(this, held, DrawingBaseline, _drag == 0 ? _hover : _drag);
    }

    /// <summary>
    /// 把鼠标事件坐标转换为像素坐标
    /// </summary>
    /// <param name="args">鼠标事件参数</param>
    /// <returns>像素坐标</returns>
    private Point ToPixels(MouseEventArgs args)
    {
        return ToPixels(args.GetPosition(Surface), VisualTreeHelper.GetDpi(this));
    }

    /// <summary>
    /// 按 DPI 把逻辑坐标转换为像素坐标
    /// </summary>
    /// <param name="point">逻辑坐标</param>
    /// <param name="dpi">DPI 缩放</param>
    /// <returns>像素坐标</returns>
    internal static Point ToPixels(Point point, DpiScale dpi)
    {
        return new Point(point.X * dpi.DpiScaleX, point.Y * dpi.DpiScaleY);
    }

    /// <summary>
    /// 判断鼠标是否按在边界把手上
    /// </summary>
    /// <param name="point">像素坐标</param>
    /// <returns>1 为左把手，-1 为右把手，0 为普通区域</returns>
    private int GetGrip(Point point)
    {
        if (!PetManager.BordersVisible)
            return 0;
        if (PetCanvas.Grip(Area.Width, DrawingBaseline, LeftGrip).Contains(point))
            return 1;

        return PetCanvas.Grip(Area.Width, DrawingBaseline, RightGrip).Contains(point) ? -1 : 0;
    }

    /// <summary>
    /// 处理鼠标按下，开始拖动边界把手或宠物
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">鼠标事件参数</param>
    private void OnPress(object sender, MouseButtonEventArgs args)
    {
        Point point = ToPixels(args);
        _drag = GetGrip(point);
        if (_drag == 0 && _desktop.Behavior.Interaction != "Observe")
        {
            _pressed = PetCanvas.HitPet(Display.Id, point);
            _start = Desktop.GetPointer();
            if (_pressed != null)
                _gesture.Reset(_start, Environment.TickCount64);
        }
        if (_drag != 0 || _pressed != null)
            CaptureMouse();
    }

    /// <summary>
    /// 处理鼠标移动，更新边界或拖拽预览位置
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">鼠标事件参数</param>
    private void OnMove(object sender, MouseEventArgs args)
    {
        Point point = ToPixels(args);
        if (args.LeftButton != MouseButtonState.Pressed)
            EndDrag();

        _hover = GetGrip(point);
        Cursor = _drag != 0 || _hover != 0 ? Cursors.SizeWE : Cursors.Arrow;
        int x = (int)Math.Round(point.X / Ratio);
        if (_drag == 1)
            PetManager.SetBounds(Math.Min(x, PetManager.MaxX - 100), PetManager.MaxX);
        else if (_drag == -1)
            PetManager.SetBounds(PetManager.MinX, x);
        else if (_pressed != null)
            MovePreview(Desktop.GetPointer());
    }

    /// <summary>
    /// 创建或更新跟随指针的拖拽预览窗口
    /// </summary>
    /// <param name="cursor">指针屏幕坐标</param>
    private void MovePreview(PixelPoint cursor)
    {
        _gesture.AddSample(cursor, Environment.TickCount64);
        if (_preview == null)
        {
            if (Math.Abs(cursor.X - _start.X) < 5 && Math.Abs(cursor.Y - _start.Y) < 5)
                return;

            _desktop.Hold(_pressed);
            _previewImage = new Image
            {
                Source = _pressed.GetCurrentImage(),
                Stretch = Stretch.Fill,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(_pressed.Direction < 0 ? -1 : 1, 1)
            };
            RenderOptions.SetBitmapScalingMode(_previewImage, BitmapScalingMode.NearestNeighbor);
            _preview = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ShowInTaskbar = false,
                ShowActivated = false,
                Topmost = true,
                Focusable = false,
                ResizeMode = ResizeMode.NoResize,
                Width = 1,
                Height = 1,
                Content = _previewImage
            };
            _preview.DpiChanged += (sender, args) => Dispatcher.InvokeAsync(PlacePreview);
            _previewHandle = new WindowInteropHelper(_preview).EnsureHandle();
            SetInputMode(_previewHandle, true);
            Desktop.ExcludeFromPeek(_previewHandle);
            UpdatePreviewBounds(cursor);
            _preview.Show();
        }
        UpdatePreviewBounds(cursor);
    }

    /// <summary>
    /// 根据指针位置和当前缩放更新预览窗口的矩形
    /// </summary>
    /// <param name="cursor">指针屏幕坐标</param>
    private void UpdatePreviewBounds(PixelPoint cursor)
    {
        System.Windows.Media.Imaging.BitmapSource frame = (System.Windows.Media.Imaging.BitmapSource)_previewImage.Source;
        float scale = _desktop.DragScale(cursor, _pressed) * _pressed.Scale;
        int width = Math.Max(1, (int)Math.Round(frame.PixelWidth * scale));
        int height = Math.Max(1, (int)Math.Round(frame.PixelHeight * scale));
        _previewBounds = new Rectangle(cursor.X - (width / 2), cursor.Y - (height / 2), width, height);
        PlacePreview();
    }

    /// <summary>
    /// 把预览窗口放到当前预览矩形
    /// </summary>
    private void PlacePreview()
    {
        if (_preview != null)
            Desktop.Position(_previewHandle, _previewBounds);
    }

    /// <summary>
    /// 在没有落点的情况下结束拖拽
    /// </summary>
    private void EndDrag() => FinishDrag(null);

    /// <summary>
    /// 结束拖拽，释放预览窗口并按落点抛出宠物
    /// </summary>
    /// <param name="drop">松手位置，取消拖拽时为 null</param>
    private void FinishDrag(PixelPoint? drop)
    {
        _drag = 0;
        _hover = 0;
        _pressed = null;
        if (_preview != null)
        {
            PointF velocity = drop.HasValue ? _gesture.Release(drop.Value, Environment.TickCount64) : PointF.Empty;
            int footY = drop.GetValueOrDefault().Y + _previewBounds.Height - (_previewBounds.Height / 2);
            _desktop.Release(drop, footY, velocity);
            Window preview = _preview;
            _preview = null;
            _previewImage = null;
            preview.Close();
        }
        if (Cursor != Cursors.Arrow)
            Cursor = Cursors.Arrow;
        if (IsMouseCaptured)
            ReleaseMouseCapture();
    }

    /// <summary>
    /// 处理鼠标松开，完成拖拽
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">鼠标事件参数</param>
    private void OnRelease(object sender, MouseButtonEventArgs args)
    {
        PixelPoint pointer = Desktop.GetPointer();
        if (_preview != null)
            UpdatePreviewBounds(pointer);
        FinishDrag(pointer);
    }

    /// <summary>
    /// 处理宠物点击，触发抚摸动画和特效
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">鼠标事件参数</param>
    private void OnPetClick(object sender, MouseButtonEventArgs args)
    {
        if (_desktop.Behavior.Interaction == "Observe" || _pressed != null)
            return;

        Point point = ToPixels(args);
        Pet pet = PetCanvas.HitPet(Display.Id, point);
        if (pet != null && pet.Flight == null && GetGrip(point) == 0)
        {
            Surface.PetAt(pet, DrawingBaseline);
            args.Handled = true;
        }
    }
}