namespace CornerPaws.Core.Animation;

/// <summary>
/// 负责在宠物的待机、行走、奔跑和抚摸动画之间切换
/// </summary>
public class PetAnimator
{
    private readonly Pet parent;

    private readonly Sprite idle;

    private readonly Sprite walk;

    private readonly Sprite run;

    /// <summary>
    /// 被抚摸时播放的动画，其结束事件用于恢复待机
    /// </summary>
    internal Sprite PettingSprite { get; }

    /// <summary>
    /// 拖拽时播放的动画，素材缺失时为 null
    /// </summary>
    internal Sprite DragSprite { get; set; }

    /// <summary>
    /// 下落时播放的动画，素材缺失时为 null
    /// </summary>
    internal Sprite FallSprite { get; set; }

    /// <summary>
    /// 切换拖拽或下落动画
    /// </summary>
    /// <param name="dragging">true 表示正在拖拽，false 表示自由下落</param>
    internal void PlayFlightAnimation(bool dragging)
    {
        Sprite next = dragging ? DragSprite ?? idle : FallSprite ?? DragSprite ?? idle;
        if (parent.Sprite == next)
            return;

        next.Reset();
        parent.Sprite = next;
    }

    /// <summary>
    /// 为指定宠物绑定各类动作动画
    /// </summary>
    /// <param name="obj">动画对应的宠物</param>
    /// <param name="i">待机动画</param>
    /// <param name="w">行走动画</param>
    /// <param name="r">奔跑动画</param>
    /// <param name="p">抚摸动画</param>
    public PetAnimator(Pet obj, Sprite i, Sprite w, Sprite r, Sprite p)
    {
        parent = obj;
        idle = i;
        walk = w;
        run = r;
        PettingSprite = p;
    }

    /// <summary>
    /// 播放行走动画
    /// </summary>
    public void PlayWalkAnimation()
    {
        parent.Sprite = walk;
    }

    /// <summary>
    /// 播放奔跑动画
    /// </summary>
    public void PlayRunAnimation()
    {
        parent.Sprite = run;
    }

    /// <summary>
    /// 播放待机动画
    /// </summary>
    public void PlayIdleAnimation()
    {
        parent.Sprite = idle;
    }

    /// <summary>
    /// 播放被抚摸动画
    /// </summary>
    public void PlayPettingAnimation()
    {
        parent.Sprite = PettingSprite;
    }
}