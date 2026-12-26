using System;
using System.Drawing;
using System.Windows.Media.Imaging;

namespace CornerPaws.Core.Animation;

/// <summary>
/// 桌面宠物实例，保存位置、精灵、动画控制器和点击区域
/// </summary>
public class Pet
{
    /// <summary>
    /// 宠物锚点的横坐标和相对地面的纵坐标
    /// </summary>
    public Point Position;

    private (int Width, int Height, float Requested, float Scale, Size Size) _lastFit;

    /// <summary>
    /// 宠物显示名称
    /// </summary>
    public string Name;

    /// <summary>
    /// 宠物唯一标识，内置宠物与创意工坊宠物共用该字段
    /// </summary>
    public long id;

    /// <summary>
    /// 当前正在播放的精灵动画
    /// </summary>
    public Sprite Sprite;

    /// <summary>
    /// 每帧移动的像素数
    /// </summary>
    public int Speed;

    /// <summary>
    /// 朝向，-1 表示向左，1 表示向右
    /// </summary>
    public int Direction = -1;

    /// <summary>
    /// 宠物素材的原始缩放系数
    /// </summary>
    public float Scale;

    /// <summary>
    /// 宠物所在显示器的标识
    /// </summary>
    internal string DisplayId { get; set; }

    /// <summary>
    /// 活动区域距显示器左右边缘的留白
    /// </summary>
    internal int EdgeMargin { get; private set; }

    /// <summary>
    /// 活动区域允许到达的最右位置
    /// </summary>
    internal int RightLimit { get; private set; } = int.MaxValue;

    /// <summary>
    /// 适配当前显示器高度后的额外缩放
    /// </summary>
    internal float DisplayScale { get; private set; } = 1;

    /// <summary>
    /// 所有动作中最大的单帧尺寸
    /// </summary>
    internal Size FrameSize { get; set; }

    /// <summary>
    /// 拖拽抛出后的飞行状态，未飞行时为 null
    /// </summary>
    internal PetFlight Flight { get; set; }

    /// <summary>
    /// 计算宠物在显示器内可用的缩放，避免超出屏幕
    /// </summary>
    /// <param name="width">显示器活动区域宽度</param>
    /// <param name="height">显示器活动区域高度</param>
    /// <param name="requestedScale">用户设置的缩放</param>
    /// <returns>实际使用的缩放</returns>
    internal float FittedScale(int width, int height, float requestedScale)
    {
        float maxScale = Math.Min((float)width / FrameSize.Width, (float)height / FrameSize.Height);

        return Math.Min(requestedScale, maxScale / Scale);
    }

    /// <summary>
    /// 按显示器尺寸更新缩放和活动边界
    /// </summary>
    /// <param name="width">显示器活动区域宽度</param>
    /// <param name="height">显示器活动区域高度</param>
    /// <param name="requestedScale">用户设置的缩放</param>
    internal void FitToDisplay(int width, int height, float requestedScale)
    {
        if (_lastFit == (width, height, requestedScale, Scale, FrameSize))
            return;

        _lastFit = (width, height, requestedScale, Scale, FrameSize);
        DisplayScale = FittedScale(width, height, requestedScale);
        EdgeMargin = Math.Min(width / 2, (int)Math.Ceiling(FrameSize.Width * DisplayScale * Scale / 2));
        RightLimit = width - EdgeMargin;
    }

    /// <summary>
    /// 切换宠物动画的控制器
    /// </summary>
    public PetAnimator Petanimator;

    /// <summary>
    /// 驱动宠物移动和状态切换的控制器
    /// </summary>
    public PetController Petcontroler;

    /// <summary>
    /// 当前帧的点击区域，使用覆盖窗口内的像素坐标
    /// </summary>
    public Rectangle Collider;

    /// <summary>
    /// 创建空实例，供反序列化和测试使用
    /// </summary>
    public Pet()
    {
    }

    /// <summary>
    /// 创建带完整动作素材的宠物实例
    /// </summary>
    /// <param name="id">宠物唯一标识</param>
    /// <param name="name">宠物显示名称</param>
    /// <param name="idle">待机动画</param>
    /// <param name="walk">行走动画</param>
    /// <param name="run">奔跑动画</param>
    /// <param name="pet">被抚摸时的动画</param>
    public Pet(long id, string name, Sprite idle, Sprite walk, Sprite run, Sprite pet)
    {
        Position = default(Point);
        this.Name = name;
        this.id = id;
        Sprite = idle;
        Scale = 1f;
        Petanimator = new PetAnimator(this, idle, walk, run, pet);
        Petcontroler = new PetController(this, Petanimator);
        Collider = default(Rectangle);
    }

    /// <summary>
    /// 推进当前精灵动画并返回下一帧
    /// </summary>
    /// <returns>当前需要绘制的帧</returns>
    public BitmapSource GetCurrentImage()
    {
        return Sprite.AdvanceFrame();
    }

    /// <summary>
    /// 重置位置、飞行状态和行为控制器，并播放待机动画
    /// </summary>
    public void InitializeMotion()
    {
        Position.Y = 0;
        Flight = null;
        Petanimator.PlayIdleAnimation();
        Petcontroler.InitializePosition(Position.X);
    }

    /// <summary>
    /// 根据当前帧和缩放重新计算点击区域
    /// </summary>
    /// <param name="image">当前帧图像</param>
    /// <param name="baseline">窗口内宠物脚下的纵坐标</param>
    /// <param name="petScale">当前生效的缩放</param>
    internal void RefreshHitArea(BitmapSource image, int baseline, float petScale)
    {
        float scale = petScale * Scale;
        int width = Math.Max(1, (int)Math.Round(image.PixelWidth * scale));
        int height = Math.Max(1, (int)Math.Round(image.PixelHeight * scale));
        Collider = new Rectangle(Position.X - (width / 2), baseline + Position.Y - height, width, height);
    }
}