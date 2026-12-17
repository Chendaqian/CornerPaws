using Newtonsoft.Json;
using System;
using System.Linq;
using System.Threading;
using System.Windows.Media.Imaging;

namespace CornerPaws.Core.Models;

/// <summary>
/// 宠物目录中的一只宠物，包含各动作的素材和各语言名称
/// </summary>
[Serializable]
public class PetInfo
{
    /// <summary>
    /// 宠物唯一标识，对应创意工坊 ID 或内置序号
    /// </summary>
    [JsonProperty("id")]
    public long Id;

    /// <summary>
    /// 是否来自 VS Code Pets 素材
    /// </summary>
    internal bool IsVSCodePet => GifPrefix != null;

    /// <summary>
    /// VS Code 宠物的 GIF 路径前缀，供预览和创建实例时读取
    /// </summary>
    internal string GifPrefix { get; set; }

    /// <summary>
    /// 是否来自随包的创意工坊素材
    /// </summary>
    internal bool IsSteamWorkshopPet { get; set; }

    internal string WorkshopFolder { get; set; }
    internal string WorkshopMotionFolder { get; set; }
    internal int WorkshopIconLength { get; set; }
    internal string WorkshopPreviewAction { get; set; }
    internal (int Length, float Speed) DragAnimation { get; set; }
    internal (int Length, float Speed) FallAnimation { get; set; }

    /// <summary>
    /// 宠物类型，沿用旧存档字段
    /// </summary>
    [JsonProperty("type")]
    public int Type;

    /// <summary>
    /// 默认移动速度
    /// </summary>
    [JsonProperty("speed")]
    public float Speed;

    /// <summary>
    /// 素材缩放系数
    /// </summary>
    [JsonProperty("scale")]
    public float Scale;

    /// <summary>
    /// 待机动作的文本位图，仅内置目录使用
    /// </summary>
    [JsonProperty("idleSpriteText")]
    public string IdleSpriteText;

    /// <summary>
    /// 待机动作的帧数
    /// </summary>
    [JsonProperty("idleLength")]
    public int IdleLength;

    /// <summary>
    /// 待机动画每帧推进的速度
    /// </summary>
    [JsonProperty("idleSpeed")]
    public float IdleSpeed = 0.2f;

    /// <summary>
    /// 行走动作的文本位图，仅内置目录使用
    /// </summary>
    [JsonProperty("walkSpriteText")]
    public string WalkSpriteText;

    /// <summary>
    /// 行走动作的帧数
    /// </summary>
    [JsonProperty("walkLength")]
    public int WalkLength;

    /// <summary>
    /// 行走动画每帧推进的速度
    /// </summary>
    [JsonProperty("walkSpeed")]
    public float WalkSpeed = 0.2f;

    /// <summary>
    /// 奔跑动作的文本位图，仅内置目录使用
    /// </summary>
    [JsonProperty("runSpriteText")]
    public string RunSpriteText;

    /// <summary>
    /// 奔跑动作的帧数
    /// </summary>
    [JsonProperty("runLength")]
    public int RunLength;

    /// <summary>
    /// 奔跑动画每帧推进的速度
    /// </summary>
    [JsonProperty("runSpeed")]
    public float RunSpeed = 0.2f;

    /// <summary>
    /// 行走动作的精灵表，加载目录后解码填充
    /// </summary>
    [NonSerialized]
    public BitmapSource WalkSpriteSheet;

    /// <summary>
    /// 抚摸动作的精灵表，加载目录后解码填充
    /// </summary>
    [NonSerialized]
    public BitmapSource PetSpriteSheet;

    /// <summary>
    /// 选择列表预览用的精灵表，加载目录后解码填充
    /// </summary>
    [NonSerialized]
    public BitmapSource MenuSpriteSheet;

    /// <summary>
    /// 奔跑动作的精灵表，加载目录后解码填充
    /// </summary>
    [NonSerialized]
    public BitmapSource RunSpriteSheet;

    /// <summary>
    /// 宠物图标，取自动作素材的首帧
    /// </summary>
    [NonSerialized]
    public BitmapSource Icon;

    /// <summary>
    /// 待机动作的精灵表，加载目录后解码填充
    /// </summary>
    [NonSerialized]
    public BitmapSource IdleSpriteSheet;

    /// <summary>
    /// 图标的文本位图，仅内置目录使用
    /// </summary>
    [JsonProperty("iconSpriteText")]
    public string IconSpriteText;

    /// <summary>
    /// 抚摸动作的文本位图，仅内置目录使用
    /// </summary>
    [JsonProperty("petSpriteText")]
    public string PetSpriteText;

    /// <summary>
    /// 抚摸动作的帧数
    /// </summary>
    [JsonProperty("petLength")]
    public int PetLength;

    /// <summary>
    /// 抚摸动画每帧推进的速度
    /// </summary>
    [JsonProperty("petSpeed")]
    public float PetSpeed = 0.2f;

    /// <summary>
    /// 选择列表预览的文本位图，仅内置目录使用
    /// </summary>
    [JsonProperty("menuSpriteText")]
    public string MenuSpriteText;

    /// <summary>
    /// 选择列表预览的帧数
    /// </summary>
    [JsonProperty("menuLenght")]
    public int MenuLenght;

    /// <summary>
    /// 选择列表预览每帧推进的速度
    /// </summary>
    [JsonProperty("menuSpeed")]
    public float MenuSpeed = 0.2f;

    /// <summary>
    /// 当前语言下的宠物名称
    /// </summary>
    public string Name
    {
        get
        {
            return DefaultI18N.Info.Name;
        }
    }

    /// <summary>
    /// 当前语言下的宠物描述
    /// </summary>
    public string Desc
    {
        get
        {
            return DefaultI18N.Info.Desc;
        }
    }

    /// <summary>
    /// 当前语言对应的翻译，找不到时回退到英文，再回退到第一项
    /// </summary>
    [JsonIgnore]
    public I18n DefaultI18N
    {
        get
        {
            string language = Thread.CurrentThread.CurrentUICulture.Name;

            return I18Ns.FirstOrDefault(item => string.Equals(item.Name, language, StringComparison.OrdinalIgnoreCase))
                ?? I18Ns.FirstOrDefault(item => string.Equals(item.Name, "en-US", StringComparison.OrdinalIgnoreCase))
                ?? I18Ns[0];
        }
    }

    /// <summary>
    /// 宠物支持的全部语言翻译
    /// </summary>
    [JsonProperty("i18n")]
    public I18n[] I18Ns { get; set; }

    /// <summary>
    /// 返回当前语言下的宠物名称
    /// </summary>
    /// <returns>宠物名称</returns>
    public override string ToString()
    {
        return Name;
    }
}

/// <summary>
/// 一种语言的宠物名称和描述
/// </summary>
public class I18n
{
    /// <summary>
    /// 语言名称，例如 zh-CN 或 en-US
    /// </summary>
    [JsonProperty("name")]
    public string Name { get; set; }

    /// <summary>
    /// 该语言下的名称和描述
    /// </summary>
    [JsonProperty("info")]
    public Info Info { get; set; }
}

/// <summary>
/// 单种语言下的宠物名称和描述
/// </summary>
public class Info
{
    /// <summary>
    /// 宠物名称
    /// </summary>
    [JsonProperty("name")]
    public string Name { get; set; }

    /// <summary>
    /// 宠物描述
    /// </summary>
    [JsonProperty("desc")]
    public string Desc { get; set; }
}
