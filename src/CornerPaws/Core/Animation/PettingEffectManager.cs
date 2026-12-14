using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Media.Imaging;

namespace CornerPaws.Core.Animation;

/// <summary>
/// 管理抚摸特效的创建和播放结束后的清理
/// </summary>
internal sealed class EffectManager
{
    private readonly BitmapImage[] _sheets =
    [
        new BitmapImage(new Uri("pack://application:,,,/Resources/PetEffect1.png")),
        new BitmapImage(new Uri("pack://application:,,,/Resources/PetEffect2.png"))
    ];

    /// <summary>
    /// 当前正在播放的特效
    /// </summary>
    internal List<Effect> Active { get; } = new List<Effect>(4);

    /// <summary>
    /// 在指定位置创建一个随机图案的抚摸特效
    /// </summary>
    /// <param name="position">特效位置</param>
    internal void CreatePettingEffect(Point position)
    {
        Active.Add(new Effect(position, _sheets[Random.Shared.Next(_sheets.Length)]));
    }
}