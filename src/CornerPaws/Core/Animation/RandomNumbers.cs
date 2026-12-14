using System;

namespace CornerPaws.Core.Animation;

/// <summary>
/// 线程安全的随机数来源
/// </summary>
internal static class RandomG
{
    private static readonly Random random = new Random();

    private static readonly object syncLock = new object();

    /// <summary>
    /// 返回指定范围内的随机整数
    /// </summary>
    /// <param name="min">包含的下限</param>
    /// <param name="max">不包含的上限</param>
    /// <returns>范围内的随机整数</returns>
    public static int GetNextInt(int min, int max)
    {
        lock (syncLock)
        {
            return random.Next(min, max);
        }
    }
}