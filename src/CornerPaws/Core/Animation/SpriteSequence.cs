using System;
using System.Windows;
using System.Windows.Media.Imaging;

namespace CornerPaws.Core.Animation;

/// <summary>
/// 把横向排列的精灵表切成帧并循环播放
/// </summary>
public sealed class Sprite
{
    private readonly BitmapSource[] _frames;
    private readonly float _speed;
    private int _holdFrames;
    private float _index;

    /// <summary>
    /// 单帧的像素尺寸
    /// </summary>
    internal System.Drawing.Size FrameSize => new System.Drawing.Size(_frames[0].PixelWidth, _frames[0].PixelHeight);

    /// <summary>
    /// 一轮动画播放完毕时触发
    /// </summary>
    public event Action AnimationEnd;

    /// <summary>
    /// 用精灵表和帧数创建动画，并预先切好每一帧
    /// </summary>
    /// <param name="sheet">横向排列的精灵表</param>
    /// <param name="length">帧数</param>
    /// <param name="speed">每帧推进的帧索引增量</param>
    public Sprite(BitmapSource sheet, int length, float speed)
    {
        _speed = speed;
        _frames = new BitmapSource[length];
        for (int i = 0; i < length; i++)
            _frames[i] = Crop(sheet, length, i);
    }

    /// <summary>
    /// 从精灵表中截取指定序号的一帧并冻结
    /// </summary>
    /// <param name="sheet">精灵表</param>
    /// <param name="length">总帧数</param>
    /// <param name="index">要截取的帧序号</param>
    /// <returns>冻结后的帧图像</returns>
    internal static BitmapSource Crop(BitmapSource sheet, int length, int index)
    {
        int width = sheet.PixelWidth / length;
        CroppedBitmap frame = new CroppedBitmap(sheet, new Int32Rect(index * width, 0, width, sheet.PixelHeight));
        frame.Freeze();

        return frame;
    }

    /// <summary>
    /// 把播放进度重置到第一帧
    /// </summary>
    internal void Reset() => _index = 0;

    internal void StartPetting()
    {
        Reset();
        if (_speed == 0)
            _holdFrames = Properties.Settings.FramesPerSecond / 2;
    }

    /// <summary>
    /// 推进动画并返回当前帧，播放完一轮时回到开头
    /// </summary>
    /// <returns>当前帧图像</returns>
    public BitmapSource AdvanceFrame()
    {
        if (_holdFrames > 0 && --_holdFrames == 0)
            AnimationEnd?.Invoke();
        _index += _speed;
        if (_index >= _frames.Length)
        {
            _index = 0;
            AnimationEnd?.Invoke();
        }

        return _frames[(int)_index];
    }
}