using CornerPaws.Properties;
using System;
using System.Collections.Generic;

namespace CornerPaws.Core.Services;

/// <summary>
/// 管理已选宠物、活动宠物实例和活动边界
/// </summary>
public static class PetManager
{
    /// <summary>
    /// 是否显示可拖动边界的把手
    /// </summary>
    public static bool BordersVisible = false;

    /// <summary>
    /// 宠物活动区域的左边界
    /// </summary>
    public static int Min_X = 250;

    /// <summary>
    /// 宠物活动区域的右边界
    /// </summary>
    public static int Max_X = 1250;

    /// <summary>
    /// 当前可用的全部宠物目录
    /// </summary>
    public static Dictionary<long, PetInfo> PetInfo;

    private static PetInfo[] Selected = new PetInfo[Settings.PetLimit];

    private static List<Pet> Outside = new List<Pet>(Settings.PetLimit);

    /// <summary>
    /// 返回当前选择的宠物目录项副本
    /// </summary>
    /// <returns>选择槽位的副本</returns>
    internal static PetInfo[] GetSelection()
    {
        return (PetInfo[])Selected.Clone();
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

            Pet pet = Outside.Find(active => active.id == info.Id);
            if (pet == null)
            {
                pet = PetLoader.CreatePet(info);
                pet.Position.X = Settings.Default.BoundaryEnabled
                    ? RandomG.GetNextInt(Min_X, Max_X)
                    : RandomG.GetNextInt(0, Desktop.Width);
                pet.InitializeMotion();
            }
            ordered.Add(pet);
        }

        Selected = (PetInfo[])selection.Clone();
        Outside = ordered;
    }

    internal static bool UpdateCatalog(PetInfo info)
    {
        PetInfo[info.Id] = info;
        int index = Array.FindIndex(Selected, pet => pet?.Id == info.Id);
        if (index < 0)
            return false;

        Selected[index] = info;
        Outside.RemoveAll(pet => pet.id == info.Id);
        ApplySelection(Selected);

        return true;
    }

    /// <summary>
    /// 返回当前活动的宠物实例列表
    /// </summary>
    /// <returns>活动宠物列表</returns>
    public static List<Pet> GetActivePets()
    {
        return Outside;
    }

    /// <summary>
    /// 根据设置更新活动边界的默认范围
    /// </summary>
    /// <param name="settings">当前设置</param>
    internal static void Configure(Settings settings)
    {
        int width = Desktop.Width;
        Min_X = Math.Clamp(settings.MinX, 5, width - 105);
        Max_X = Math.Clamp(settings.MaxX, Min_X + 100, width - 5);
        BordersVisible = false;
    }

    /// <summary>
    /// 加载随包和本地宠物目录
    /// </summary>
    internal static void LoadCatalog()
    {
        PetInfo = PetLoader.LoadPetCatalog(PetLoader.LocalFolder);
    }

    /// <summary>
    /// 从设置恢复上次选择的宠物
    /// </summary>
    internal static void RestoreSelection()
    {
        ApplySelection(PetLoader.RestoreSelectedPets(Settings.Default.Pets, PetInfo));
    }
}