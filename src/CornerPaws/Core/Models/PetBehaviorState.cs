namespace CornerPaws.Core.Models;

/// <summary>
/// 宠物的行为状态
/// </summary>
public enum PetStates
{
    /// <summary>
    /// 站立待机
    /// </summary>
    idle = 0,

    /// <summary>
    /// 正在走向目标
    /// </summary>
    move = 1,

    /// <summary>
    /// 正在被抚摸
    /// </summary>
    pet = 2,

    /// <summary>
    /// 躲避鼠标
    /// </summary>
    scared = 3
}