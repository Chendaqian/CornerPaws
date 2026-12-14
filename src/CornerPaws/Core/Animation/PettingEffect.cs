using System.Drawing;
using System.Windows.Media.Imaging;

namespace CornerPaws.Core.Animation;

/// <summary>
/// 一次性的抚摸特效动画
/// </summary>
internal sealed class Effect
{
    /// <summary>
    /// 特效在窗口中的位置
    /// </summary>
    internal Point Position { get; }

    /// <summary>
    /// 正在播放的特效精灵
    /// </summary>
    internal Sprite Animation { get; }

    /// <summary>
    /// 动画是否已经播放完毕
    /// </summary>
    internal bool Finished { get; private set; }

    /// <summary>
    /// 用特效位置和精灵表创建动画
    /// </summary>
    /// <param name="position">特效位置</param>
    /// <param name="sheet">特效精灵表</param>
    internal Effect(Point position, BitmapSource sheet)
    {
        Position = position;
        Animation = new Sprite(sheet, 11, 0.4f);
        Animation.AnimationEnd += () => Finished = true;
    }
}