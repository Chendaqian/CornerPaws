using CornerPaws.Properties;
using System;
using System.Collections.Generic;

namespace CornerPaws.Core.Services;

/// <summary>
/// 管理已选宠物、活动宠物实例和活动边界
/// </summary>
internal static class PetManager
{
    /// <summary>
    /// 是否显示可拖动边界的把手
    /// </summary>
    internal static bool BordersVisible { get; set; }

    /// <summary>
    /// 宠物活动区域的左边界
    /// </summary>
    internal static int MinX { get; private set; } = 250;

    /// <summary>
    /// 宠物活动区域的右边界
    /// </summary>
    internal static int MaxX { get; private set; } = 1250;

    private static PetInfo[] _selected = new PetInfo[Settings.PetLimit];

    private static List<Pet> _active = new List<Pet>(Settings.PetLimit);

    /// <summary>
    /// 返回当前选择的宠物目录项副本
    /// </summary>
    /// <returns>选择槽位的副本</returns>
    internal static PetInfo[] GetSelection()
    {
        return (PetInfo[])_selected.Clone();
    }

    /// <summary>
    /// 应用新的宠物选择，复用已存在的实例并创建缺失的宠物
    /// </summary>
    /// <param name="selection">新的选择槽位</param>
    internal static void ApplySelection(PetInfo[] selection)
    {
        List<Pet> ordered = new List<Pet>(Settings.PetLimit);
        foreach (PetInfo info in selection)
        {
            if (info == null)
                continue;

            Pet pet = _active.Find(active => active.id == info.Id);
            if (pet == null)
            {
                pet = PetLoader.CreatePet(info);
                pet.Position.X = Settings.Default.BoundaryEnabled
                    ? RandomG.GetNextInt(MinX, MaxX)
                    : RandomG.GetNextInt(0, Desktop.Width);
                pet.InitializeMotion();
            }
            ordered.Add(pet);
        }

        _selected = (PetInfo[])selection.Clone();
        _active = ordered;
    }

    internal static bool ReplaceActive(PetInfo info)
    {
        int index = Array.FindIndex(_selected, pet => pet?.Id == info.Id);
        if (index < 0)
            return false;

        _selected[index] = info;
        _active.RemoveAll(pet => pet.id == info.Id);
        ApplySelection(_selected);

        return true;
    }

    /// <summary>
    /// 返回当前活动的宠物实例列表
    /// </summary>
    /// <returns>活动宠物列表</returns>
    internal static IReadOnlyList<Pet> GetActivePets()
    {
        return _active;
    }

    /// <summary>
    /// 根据设置更新活动边界的默认范围
    /// </summary>
    /// <param name="settings">当前设置</param>
    internal static void Configure(Settings settings)
    {
        SetBounds(settings.MinX, settings.MaxX);
        BordersVisible = false;
    }

    internal static void SetBounds(int min, int max)
    {
        int width = Desktop.Width;
        MinX = Math.Clamp(min, 5, width - 105);
        MaxX = Math.Clamp(max, MinX + 100, width - 5);
    }
}