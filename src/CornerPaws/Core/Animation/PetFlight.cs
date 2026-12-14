using CornerPaws.Properties;
using System;
using System.Collections.Generic;
using System.Drawing;

namespace CornerPaws.Core.Animation;

/// <summary>
/// 记录拖拽过程中的指针采样，用于松开时估算抛出速度
/// </summary>
internal sealed class PetThrowGesture
{
    private const int SampleAge = 100;
    private readonly Queue<(Point Position, long Time)> _samples = new Queue<(Point, long)>();

    /// <summary>
    /// 清空旧采样并记录拖拽起点
    /// </summary>
    /// <param name="position">指针位置</param>
    /// <param name="time">采样时间，单位毫秒</param>
    internal void Reset(Point position, long time)
    {
        _samples.Clear();
        AddSample(position, time);
    }

    /// <summary>
    /// 记录一次指针位置，并丢弃超过采样时长的旧数据
    /// </summary>
    /// <param name="position">指针位置</param>
    /// <param name="time">采样时间，单位毫秒</param>
    internal void AddSample(Point position, long time)
    {
        while (_samples.TryPeek(out (Point Position, long Time) sample) && time - sample.Time > SampleAge)
            _samples.Dequeue();
        _samples.Enqueue((position, time));
    }

    /// <summary>
    /// 根据最近的指针移动计算松手时的每帧速度
    /// </summary>
    /// <param name="position">松手时的指针位置</param>
    /// <param name="time">松手时间，单位毫秒</param>
    /// <returns>每帧的水平和垂直速度</returns>
    internal PointF Release(Point position, long time)
    {
        AddSample(position, time);
        (Point origin, long started) = _samples.Peek();
        long elapsed = time - started;
        if (elapsed == 0)
            return PointF.Empty;

        float frames = Math.Max(1f, elapsed * Settings.FramesPerSecond / 1000f);

        return new PointF((position.X - origin.X) / frames, (position.Y - origin.Y) / frames);
    }
}

/// <summary>
/// 宠物被抛出后的抛物线运动状态
/// </summary>
internal sealed class PetFlight
{
    private float _x;
    private float _y;
    private float _horizontalSpeed;
    private float _verticalSpeed;

    /// <summary>
    /// 是否仍处于空中
    /// </summary>
    internal bool Airborne => _y < 0 || _verticalSpeed < 0;

    /// <summary>
    /// 用起始位置、初速度和 DPI 创建飞行状态
    /// </summary>
    /// <param name="position">宠物起始位置</param>
    /// <param name="velocity">每帧初速度</param>
    /// <param name="dpi">当前显示器缩放</param>
    internal PetFlight(Point position, PointF velocity, float dpi)
    {
        _x = position.X;
        _y = position.Y;
        _horizontalSpeed = Math.Clamp(velocity.X, -36 * dpi, 36 * dpi);
        _verticalSpeed = Math.Clamp(velocity.Y, -26 * dpi, 26 * dpi);
    }

    /// <summary>
    /// 推进一帧飞行，处理地面、天花板和左右边界的碰撞
    /// </summary>
    /// <param name="left">活动区左边界</param>
    /// <param name="right">活动区右边界</param>
    /// <param name="ceiling">活动区顶部边界</param>
    /// <param name="dpi">当前显示器缩放</param>
    /// <param name="position">推进后的宠物位置</param>
    /// <returns>落地且水平速度足够小时返回 true</returns>
    internal bool Advance(int left, int right, int ceiling, float dpi, out Point position)
    {
        float nextX = _x + _horizontalSpeed;
        _x = Math.Clamp(nextX, left, right);
        _horizontalSpeed = nextX == _x ? _horizontalSpeed * (Airborne ? 0.985f : 0.78f) : 0;
        _verticalSpeed = Math.Min(_verticalSpeed + (1.25f * dpi), 32 * dpi);
        _y = Math.Clamp(_y + _verticalSpeed, ceiling, 0);
        if ((_y == 0 && _verticalSpeed > 0) || (_y == ceiling && _verticalSpeed < 0))
            _verticalSpeed = 0;

        position = new Point((int)Math.Round(_x), (int)Math.Round(_y));

        return !Airborne && Math.Abs(_horizontalSpeed) < 0.6f * dpi;
    }
}