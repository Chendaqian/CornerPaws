using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CornerPaws.Views.Controls;

/// <summary>
/// 绘制宠物、抚摸特效和边界把手的画布
/// </summary>
public sealed class PetCanvas : FrameworkElement
{
    private readonly record struct DrawingFrame(BitmapSource Image, System.Drawing.Rectangle Area, bool Mirror);

    private readonly DrawingFrame[] _frames = new DrawingFrame[Properties.Settings.PetLimit];
    private int _count;
    private bool _redraw;
    private readonly DrawingVisual _scene = new DrawingVisual();
    private readonly EffectManager _effects = new EffectManager();
    private static readonly ScaleTransform _mirror = new ScaleTransform(-1, 1);
    private static readonly Brush _cocoa = new SolidColorBrush(Color.FromRgb(158, 100, 66));
    private static readonly Pen _outline = new Pen(Brushes.White, 4);
    private static readonly Pen _stem = new Pen(_cocoa, 2);
    private static readonly Pen _arrow = new Pen(Brushes.White, 2.5);
    private ScaleTransform _pixels = new ScaleTransform();

    /// <summary>
    /// 创建画布并加入绘制层
    /// </summary>
    public PetCanvas()
    {
        AddVisualChild(_scene);
    }

    /// <summary>
    /// 视觉子元素数量
    /// </summary>
    protected override int VisualChildrenCount => 1;

    /// <summary>
    /// 返回唯一的绘制层
    /// </summary>
    /// <param name="index">子元素序号，固定为 0</param>
    /// <returns>绘制层</returns>
    protected override Visual GetVisualChild(int index) => _scene;

    /// <summary>
    /// 更新画布的 DPI 缩放
    /// </summary>
    /// <param name="dpi">当前窗口的 DPI</param>
    internal void SetDpi(DpiScale dpi)
    {
        _redraw = true;
        _pixels = new ScaleTransform(1 / dpi.DpiScaleX, 1 / dpi.DpiScaleY);
    }

    /// <summary>
    /// 绘制一帧：活动宠物、抚摸特效和可选的边界把手
    /// </summary>
    /// <param name="window">当前覆盖窗口</param>
    /// <param name="held">正在被拖拽的宠物，不重复绘制</param>
    /// <param name="baseline">窗口内的基线纵坐标</param>
    /// <param name="activeGrip">当前高亮的把手方向</param>
    internal void RenderFrame(PetOverlayWindow window, Pet held, int baseline, int activeGrip)
    {
        int count = 0;
        bool dynamicContent = PetManager.BordersVisible || _effects.Active.Count > 0;
        bool changed = _redraw || dynamicContent;
        _redraw = dynamicContent; // 把手或最后一个特效消失时清空旧画面
        IReadOnlyList<Pet> pets = PetManager.GetActivePets();
        for (int index = 0; index < pets.Count; index++)
        {
            Pet pet = pets[index];
            if (pet == held || pet.DisplayId != window.Display.Id)
                continue;

            BitmapSource image = pet.GetCurrentImage();
            pet.RefreshHitArea(image, baseline, pet.DisplayScale);
            DrawingFrame frame = new DrawingFrame(image, pet.Collider, pet.Direction < 0);
            if (_frames[count] != frame)
            {
                changed = true;
                _frames[count] = frame;
            }
            count++;
        }

        if (!changed && count == _count)
            return;
        if (count < _count)
            Array.Clear(_frames, count, _count - count);
        _count = count;

        using DrawingContext context = _scene.RenderOpen();
        context.PushTransform(_pixels);
        for (int index = 0; index < count; index++)
        {
            (BitmapSource image, System.Drawing.Rectangle area, bool mirror) = _frames[index];
            if (mirror)
                context.PushTransform(_mirror);
            context.DrawImage(image, new Rect(mirror ? -area.Right : area.Left, area.Top, area.Width, area.Height));
            if (mirror)
                context.Pop();
        }
        foreach (Effect effect in _effects.Active)
        {
            BitmapSource frame = effect.Animation.AdvanceFrame();
            context.DrawImage(frame, new Rect(effect.Position.X - (frame.PixelWidth / 2),
                baseline + effect.Position.Y - frame.PixelHeight, frame.PixelWidth, frame.PixelHeight));
        }
        _effects.Active.RemoveAll(effect => effect.Finished);
        if (PetManager.BordersVisible)
        {
            DrawGrip(context, window.Area.Width, baseline, window.LeftGrip, 1, activeGrip);
            DrawGrip(context, window.Area.Width, baseline, window.RightGrip, -1, activeGrip);
        }
        context.Pop();
    }

    /// <summary>
    /// 查找显示器上位于指定点的宠物
    /// </summary>
    /// <param name="displayId">显示器标识</param>
    /// <param name="point">覆盖窗口内的像素坐标</param>
    /// <returns>命中的宠物，未命中时为 null</returns>
    internal static Pet HitPet(string displayId, Point point)
    {
        for (int index = PetManager.GetActivePets().Count - 1; index >= 0; index--)
        {
            Pet pet = PetManager.GetActivePets()[index];
            if (pet.DisplayId == displayId && pet.Collider.Contains((int)point.X, (int)point.Y))
                return pet;
        }

        return null;
    }

    /// <summary>
    /// 触发抚摸动画和特效
    /// </summary>
    /// <param name="pet">被抚摸的宠物</param>
    /// <param name="baseline">窗口内的基线纵坐标</param>
    internal void PetAt(Pet pet, int baseline)
    {
        pet.Petcontroler.OnPetClicked();
        _effects.CreatePettingEffect(new System.Drawing.Point(pet.Position.X, pet.Collider.Bottom - baseline));
    }

    /// <summary>
    /// 计算边界把手的命中矩形
    /// </summary>
    /// <param name="width">窗口宽度</param>
    /// <param name="baseline">宠物脚下的基线</param>
    /// <param name="x">把手横坐标</param>
    /// <returns>把手矩形</returns>
    internal static Rect Grip(int width, int baseline, int x)
    {
        return new Rect(Math.Clamp(x, 15, width - 15) - 13, baseline - 92, 26, 34);
    }

    /// <summary>
    /// 绘制一个边界把手
    /// </summary>
    /// <param name="context">绘制上下文</param>
    /// <param name="width">窗口宽度</param>
    /// <param name="baseline">宠物脚下的基线</param>
    /// <param name="x">把手横坐标</param>
    /// <param name="direction">箭头方向</param>
    /// <param name="active">当前高亮的把手</param>
    private static void DrawGrip(DrawingContext context, int width, int baseline, int x, int direction, int active)
    {
        Rect grip = Grip(width, baseline, x);
        Point start = new Point(x, grip.Bottom - 3);
        Point end = new Point(x, baseline);
        context.DrawLine(_outline, start, end);
        context.DrawLine(_stem, start, end);
        context.DrawRoundedRectangle(direction == active ? Brushes.SaddleBrown : _cocoa, _outline, grip, 7, 7);
        double center = grip.Left + 13;
        Point tip = new Point(center + (direction * 2), grip.Top + 17);
        context.DrawLine(_arrow, new Point(center - (direction * 3), tip.Y - 5), tip);
        context.DrawLine(_arrow, new Point(center - (direction * 3), tip.Y + 5), tip);
    }
}