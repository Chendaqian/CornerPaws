using CornerPaws.Properties;
using System;
using System.Drawing;

namespace CornerPaws.Core.Animation;

/// <summary>
/// 控制宠物的待机、行走、躲避和被抚摸状态
/// </summary>
public class PetController
{
    private readonly Pet _pet;
    private readonly PetAnimator _animator;
    private readonly int _waitSeconds = RandomG.GetNextInt(5, 10);
    private int _targetX;
    private int _idleFrames;
    private int _escapeDirection;
    private bool _started;

    /// <summary>
    /// 当前行为状态
    /// </summary>
    public PetStates state { get; private set; } = PetStates.idle;

    /// <summary>
    /// 绑定宠物和动画控制器，并订阅抚摸动画的结束事件
    /// </summary>
    /// <param name="pet">受控的宠物</param>
    /// <param name="animator">宠物的动画控制器</param>
    public PetController(Pet pet, PetAnimator animator)
    {
        _pet = pet;
        _animator = animator;
        _animator.PettingSprite.AnimationEnd += OnPetAnimationFinished;
    }

    /// <summary>
    /// 重置计时和状态，并把宠物放到指定横坐标
    /// </summary>
    /// <param name="posX">宠物初始横坐标</param>
    public void InitializePosition(int posX)
    {
        _idleFrames = 0;
        _escapeDirection = 0;
        state = PetStates.idle;
        _targetX = posX;
        _started = true;
    }

    /// <summary>
    /// 抚摸动画结束后恢复到待机状态
    /// </summary>
    private void OnPetAnimationFinished()
    {
        if (state == PetStates.pet)
            state = PetStates.idle;
    }

    /// <summary>
    /// 响应宠物被点击，进入被抚摸状态
    /// </summary>
    public void OnPetClicked()
    {
        _animator.PettingSprite.StartPetting();
        state = PetStates.pet;
        _escapeDirection = 0;
    }

    /// <summary>
    /// 设置新的行走目标
    /// </summary>
    /// <param name="target">目标横坐标</param>
    internal void WalkTo(int target)
    {
        _targetX = target;
        _idleFrames = 0;
    }

    /// <summary>
    /// 每帧推进一次行为状态，处理躲避、待机和移动
    /// </summary>
    /// <param name="pointer">窗口内的指针位置，指针不在窗口内时为 null</param>
    /// <param name="minX">活动区左边界</param>
    /// <param name="maxX">活动区右边界</param>
    /// <param name="settings">当前行为设置</param>
    /// <param name="chooseExit">跨显示器行走时选择出口的回调</param>
    internal void AdvanceMotion(Point? pointer, int minX, int maxX, Settings settings, Func<Pet, int?> chooseExit = null)
    {
        if (!_started)
            return;

        int left = settings.BoundaryEnabled ? Math.Max(minX, _pet.EdgeMargin) : _pet.EdgeMargin;
        int right = settings.BoundaryEnabled ? Math.Min(maxX, _pet.RightLimit) : _pet.RightLimit;
        if (left >= right)
        {
            left = _pet.EdgeMargin;
            right = _pet.RightLimit;
        }
        int limitLeft = settings.ForceBoundary ? left : _pet.EdgeMargin;
        int limitRight = settings.ForceBoundary ? right : _pet.RightLimit;
        _pet.Position.X = Math.Clamp(_pet.Position.X, limitLeft, limitRight);
        _targetX = Math.Clamp(_targetX, left, right);
        if (state == PetStates.pet)
        {
            _animator.PlayPettingAnimation();
            return;
        }

        Point cursor = pointer.GetValueOrDefault();
        double dx = _pet.Position.X - cursor.X;
        double dy = _pet.Position.Y - cursor.Y;
        bool scared = settings.Interaction == "Avoid" && pointer.HasValue &&
            (dx * dx) + (dy * dy) < settings.AvoidZone * settings.AvoidZone;
        if (scared)
        {
            if (_escapeDirection == 0)
                _escapeDirection = dx == 0 ? _pet.Direction : Math.Sign(dx);

            // 到边界后保持转向，直到离开鼠标范围，避免下一帧又跑回墙上
            if (_pet.Position.X == limitLeft)
                _escapeDirection = 1;
            else if (_pet.Position.X == limitRight)
                _escapeDirection = -1;
            _targetX = Math.Clamp(_pet.Position.X + (_escapeDirection * 50), limitLeft, limitRight);
        }
        else
        {
            _escapeDirection = 0;
            if (_pet.Position.X == _targetX)
            {
                if (_idleFrames == 0)
                    _idleFrames = RandomG.GetNextInt(_waitSeconds / 2, _waitSeconds) * Settings.FramesPerSecond;
                if (--_idleFrames == 0)
                    _targetX = chooseExit?.Invoke(_pet) ?? RandomG.GetNextInt(left, right);
            }
        }

        int remaining = _targetX - _pet.Position.X;
        if (remaining == 0)
        {
            state = PetStates.idle;
            _animator.PlayIdleAnimation();
            return;
        }

        _idleFrames = 0;
        state = scared ? PetStates.scared : PetStates.move;
        if (scared)
            _animator.PlayRunAnimation();
        else
            _animator.PlayWalkAnimation();

        _pet.Direction = Math.Sign(remaining);
        int speed = settings.PetSpeeds.TryGetValue(_pet.id, out int value) ? value : _pet.Speed;
        int step = scared ? speed * 3 : speed;
        _pet.Position.X += Math.Clamp(remaining, -step, step);
    }
}