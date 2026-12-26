using CornerPaws.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;

namespace CornerPaws.Properties;

/// <summary>
/// 应用设置，保存外观、行为、显示器和宠物选择，并负责读写与旧配置迁移
/// </summary>
internal sealed class Settings
{
    /// <summary>
    /// 可选择宠物的槽位数量
    /// </summary>
    internal const int PetLimit = 12;

    /// <summary>
    /// 渲染和动画使用的固定帧率
    /// </summary>
    internal const int FramesPerSecond = 30;

    /// <summary>
    /// 应用名称，用于数据目录和启动项
    /// </summary>
    internal const string AppName = "CornerPaws";

    /// <summary>
    /// 用户数据目录
    /// </summary>
    internal static readonly string DataFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppName);

    /// <summary>
    /// 设置文件路径
    /// </summary>
    internal static readonly string FilePath = Path.Combine(DataFolder, "settings.json");

    /// <summary>
    /// 当前生效的设置
    /// </summary>
    internal static Settings Default { get; private set; } = CreateDefaults();

    /// <summary>
    /// 主题模式：Dark、Light 或 System
    /// </summary>
    public string Theme { get; set; } = "System";

    /// <summary>
    /// 是否随系统启动
    /// </summary>
    public bool Startup { get; set; }

    /// <summary>
    /// 宠物是否始终置顶
    /// </summary>
    public bool TopMost { get; set; } = true;

    /// <summary>
    /// 是否在全屏应用运行时隐藏宠物
    /// </summary>
    public bool HideFullscreen { get; set; } = true;

    /// <summary>
    /// 与鼠标的互动方式：Friendly、Avoid 或 Observe
    /// </summary>
    public string Interaction { get; set; } = "Avoid";

    /// <summary>
    /// 是否强制限制在活动边界内
    /// </summary>
    public bool ForceBoundary { get; set; } = true;

    /// <summary>
    /// 是否使用自定义活动范围
    /// </summary>
    public bool BoundaryEnabled { get; set; } = true;

    /// <summary>
    /// 显示器使用模式：Primary、Selected 或 Roam
    /// </summary>
    public string DisplayMode { get; set; } = "Primary";

    /// <summary>
    /// 已禁用的显示器 ID
    /// </summary>
    public HashSet<string> DisabledDisplays { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 宠物固定显示的显示器，键为宠物 ID
    /// </summary>
    public Dictionary<long, string> PetDisplays { get; set; } = new Dictionary<long, string>(PetLimit);

    /// <summary>
    /// 宠物自定义移动速度，键为宠物 ID
    /// </summary>
    public Dictionary<long, int> PetSpeeds { get; set; } = new Dictionary<long, int>(PetLimit);

    public HashSet<long> Favorites { get; set; } = new HashSet<long>();

    /// <summary>
    /// 是否让宠物贴齐各显示器的工作区底边
    /// </summary>
    public bool AlignToTaskbarTop { get; set; }

    /// <summary>
    /// 手动模式下从宠物区域底边向上移动的像素数
    /// </summary>
    public int Spaces { get; set; }

    /// <summary>
    /// 触发躲避的鼠标半径
    /// </summary>
    public int AvoidZone { get; set; } = 100;

    /// <summary>
    /// 默认宠物缩放
    /// </summary>
    public float PetScale { get; set; } = 2f;

    /// <summary>
    /// 宠物自定义缩放，键为宠物 ID
    /// </summary>
    public Dictionary<long, float> PetScales { get; set; } = new Dictionary<long, float>(PetLimit);

    /// <summary>
    /// 界面语言
    /// </summary>
    public string Language { get; set; } = "en-US";

    /// <summary>
    /// 活动区域左边界
    /// </summary>
    public int MinX { get; set; } = 100;

    /// <summary>
    /// 活动区域右边界
    /// </summary>
    public int MaxX { get; set; } = 1000;

    /// <summary>
    /// 各槽位中的宠物 ID，-1 表示空槽
    /// </summary>
    public long[] Pets { get; set; } = CreateSlots(1);

    /// <summary>
    /// 创建固定长度的槽位数组，并把给定 ID 填入开头
    /// </summary>
    /// <param name="ids">要填入的宠物 ID</param>
    /// <returns>长度为 PetLimit 的槽位数组</returns>
    private static long[] CreateSlots(params long[] ids)
    {
        long[] slots = Enumerable.Repeat(-1L, PetLimit).ToArray();
        Array.Copy(ids, slots, Math.Min(ids.Length, PetLimit));

        return slots;
    }

    /// <summary>
    /// 创建新用户的默认设置，优先选择随包宠物
    /// </summary>
    /// <param name="catalog">宠物目录，缺省时假定随包宠物可用</param>
    /// <returns>默认设置</returns>
    internal static Settings CreateDefaults(IReadOnlyDictionary<long, PetInfo> catalog = null)
    {
        long rabbit = Available(1000000001800L, 1000000000401L); // 白兔子、白狐
        long gingerCat = Available(1000000002115L, 1000000000302L); // 橘白猫、棕小狗
        long husky = Available(3414166175L, 1000000000301L); // 阿吉、黑小狗

        return new Settings
        {
            Theme = "Light",
            Language = "zh-CN",
            Startup = false,
            TopMost = true,
            HideFullscreen = true,
            Interaction = "Avoid",
            ForceBoundary = false,
            BoundaryEnabled = false,
            DisplayMode = "Roam",
            AlignToTaskbarTop = false,
            Spaces = 0,
            AvoidZone = 150,
            PetScale = 3,
            MinX = 5,
            MaxX = 1631,
            Pets = CreateSlots(rabbit, 10, gingerCat, husky),
            PetSpeeds =
            {
                [10] = 3,
                [2] = 3,
                [3416551360L] = 5,
                [3415082229L] = 1,
                [1000000000300L] = 4,
                [1000000002119L] = 6,
                [3414371515L] = 4,
                [gingerCat] = 5,
                [husky] = 4
            },
            PetScales =
            {
                [3416551360L] = 1f,
                [10] = 2.5f,
                [3415082229L] = 2.6f,
                [1000000000300L] = 2.8f,
                [1000000002119L] = 3f,
                [rabbit] = 1.6f,
                [3414371515L] = 2f,
                [husky] = 1.8f,
                [gingerCat] = 2.5f
            }
        };

        long Available(long preferred, long bundled)
        {
            return catalog?.ContainsKey(preferred) == true ? preferred : bundled;
        }
    }

    /// <summary>
    /// 加载设置文件，必要时从旧版 user.config 迁移
    /// </summary>
    /// <param name="catalog">宠物目录</param>
    internal static void Initialize(IReadOnlyDictionary<long, PetInfo> catalog)
    {
        string legacyFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "lazarchee");
        Default = Load(FilePath, legacyFolder, catalog);
    }

    /// <summary>
    /// 读取设置，损坏时回退到备份和默认值，并校验各字段范围
    /// </summary>
    /// <param name="path">设置文件路径</param>
    /// <param name="legacyFolder">旧版配置目录</param>
    /// <param name="catalog">宠物目录</param>
    /// <returns>加载后的设置</returns>
    internal static Settings Load(string path, string legacyFolder, IReadOnlyDictionary<long, PetInfo> catalog = null)
    {
        Settings settings = ReadJson(path);
        bool recovered = false;
        if (settings == null)
        {
            settings = ReadJson(path + ".bak");
            recovered = settings != null;
        }
        if (settings == null && !File.Exists(path))
            settings = ReadLegacy(legacyFolder);

        settings ??= CreateDefaults(catalog);
        settings.Language = string.Equals(settings.Language, "zh-CN", StringComparison.OrdinalIgnoreCase) ? "zh-CN" : "en-US";
        if (settings.Theme is not ("Dark" or "Light"))
            settings.Theme = "System";
        settings.Spaces = Math.Clamp(settings.Spaces, 0, 100);
        settings.AvoidZone = Math.Clamp(settings.AvoidZone, 50, 250);
        if (settings.Interaction is not ("Friendly" or "Observe"))
            settings.Interaction = "Avoid";
        if (settings.DisplayMode is not ("Selected" or "Roam"))
            settings.DisplayMode = "Primary";
        settings.DisabledDisplays ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        settings.PetDisplays ??= new Dictionary<long, string>(PetLimit);
        settings.Favorites ??= new HashSet<long>();
        settings.PetSpeeds = settings.PetSpeeds?
            .Where(pair => pair.Value is >= 1 and <= 10)
            .ToDictionary(pair => pair.Key, pair => pair.Value) ?? new Dictionary<long, int>(PetLimit);
        // 旧版允许将大小调到 1 倍以下，升级时保留最接近的有效值
        settings.PetScale = settings.PetScale is >= -10 and <= 10
            ? Math.Max(1f, settings.PetScale)
            : 2f;
        settings.PetScales = settings.PetScales?
            .Where(pair => pair.Key >= 0 && pair.Value is >= -10 and <= 10)
            .ToDictionary(pair => pair.Key, pair => Math.Max(1f, pair.Value)) ?? new Dictionary<long, float>(PetLimit);
        if (settings.Pets == null || settings.Pets.Length == 0)
            settings.Pets = CreateSlots(1);
        else if (settings.Pets.Length != PetLimit)
            settings.Pets = CreateSlots(settings.Pets);

        if (recovered)
        {
            settings._preserveBackup = true;
            try
            {
                settings.Write(path);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                AppLog.Write(error);
            }
        }
        else if (!File.Exists(path))
            settings.Write(path);

        return settings;
    }

    /// <summary>
    /// 读取 JSON 设置文件，失败时返回 null
    /// </summary>
    /// <param name="path">设置文件路径</param>
    /// <returns>设置实例或 null</returns>
    private static Settings ReadJson(string path)
    {
        if (!File.Exists(path))
            return null;

        try
        {
            JObject values = JsonConvert.DeserializeObject<JObject>(File.ReadAllText(path, Encoding.UTF8));

            return values == null ? null : ReadValues(values);
        }
        catch (JsonException error)
        {
            if (path == FilePath)
                AppLog.Write(error);

            return null;
        }
    }

    /// <summary>
    /// 转换设置字段，并在缺少互动模式时迁移旧版抚摸开关
    /// </summary>
    /// <param name="values">JSON 或旧版配置中的设置字段</param>
    /// <returns>迁移后的设置</returns>
    private static Settings ReadValues(JObject values)
    {
        if (values["Interaction"] == null && bool.TryParse(values["Petting"]?.ToString(), out bool petting))
            values["Interaction"] = petting ? "Friendly" : "Avoid";

        return values.ToObject<Settings>();
    }

    /// <summary>
    /// 从旧版 user.config 中迁移设置，优先使用最近修改的文件
    /// </summary>
    /// <param name="folder">旧版配置目录</param>
    /// <returns>迁移后的设置，未找到时返回 null</returns>
    private static Settings ReadLegacy(string folder)
    {
        if (!Directory.Exists(folder))
            return null;

        foreach (FileInfo file in new DirectoryInfo(folder).EnumerateDirectories("CornerPaws.exe_Url_*")
            .SelectMany(directory => directory.EnumerateFiles("user.config", SearchOption.AllDirectories))
            .OrderByDescending(candidate => candidate.LastWriteTimeUtc))
        {
            try
            {
                XmlDocument document = new XmlDocument { XmlResolver = null };
                using XmlReader reader = XmlReader.Create(file.FullName,
                    new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
                document.Load(reader);
                JObject values = new JObject();
                foreach (XmlElement entry in document.SelectNodes("/configuration/userSettings/CornerPaws.Properties.Settings/setting"))
                {
                    string key = entry.GetAttribute("name");
                    string value = entry["value"]?.InnerText;
                    if (key == "Pets")
                    {
                        if (!string.IsNullOrEmpty(value))
                            values[key] = ReadLegacySlots(value);
                    }
                    else if (key.Length > 0 && value != null)
                    {
                        values[key] = value;
                    }
                }
                if (values.Count > 0)
                    return ReadValues(values);
            }
            catch (Exception error) when (error is XmlException || error is JsonException || error is IOException)
            {
                continue;
            }
        }

        return null;
    }

    /// <summary>
    /// 解密旧版宠物槽位字符串
    /// </summary>
    /// <param name="encrypted">旧版加密文本</param>
    /// <returns>宠物 ID 数组，解密失败时返回 null</returns>
    private static JArray ReadLegacySlots(string encrypted)
    {
        const string legacyKey = "BAzEPU26e9HDKaJn";
        try
        {
            string slots = EncryptDecrypt.DecryptText(encrypted, legacyKey);

            return new JArray(slots.Split(',').Select(id => int.Parse(id, CultureInfo.InvariantCulture)));
        }
        catch (Exception error) when (error is CryptographicException || error is FormatException ||
            error is ArgumentException || error is OverflowException)
        {
            return null;
        }
    }

    /// <summary>
    /// 返回宠物实际使用的缩放，没有自定义值时使用默认缩放
    /// </summary>
    /// <param name="id">宠物 ID</param>
    /// <returns>宠物缩放</returns>
    internal float ScaleFor(long id)
    {
        return PetScales.TryGetValue(id, out float scale) ? scale : PetScale;
    }

    internal bool RequiresReposition(Settings previous)
    {
        return TopMost != previous.TopMost || Spaces != previous.Spaces ||
            AlignToTaskbarTop != previous.AlignToTaskbarTop || DisplayMode != previous.DisplayMode ||
            !Pets.SequenceEqual(previous.Pets) || !DisabledDisplays.SetEquals(previous.DisabledDisplays) ||
            PetDisplays.Count != previous.PetDisplays.Count ||
            PetDisplays.Any(pair => !previous.PetDisplays.TryGetValue(pair.Key, out string id) || pair.Value != id);
    }

    internal void RemovePet(long id)
    {
        for (int index = 0; index < Pets.Length; index++)
        {
            if (Pets[index] == id)
                Pets[index] = -1;
        }
        Favorites.Remove(id);
        PetSpeeds.Remove(id);
        PetScales.Remove(id);
        PetDisplays.Remove(id);
    }

    /// <summary>
    /// 创建设置副本，并复制其中的集合，避免草稿修改影响当前设置
    /// </summary>
    /// <returns>可安全修改的设置副本</returns>
    internal Settings Copy()
    {
        Settings copy = (Settings)MemberwiseClone();
        copy.DisabledDisplays = new HashSet<string>(DisabledDisplays, StringComparer.OrdinalIgnoreCase);
        copy.PetDisplays = new Dictionary<long, string>(PetDisplays);
        copy.PetSpeeds = new Dictionary<long, int>(PetSpeeds);
        copy.PetScales = new Dictionary<long, float>(PetScales);
        copy.Favorites = new HashSet<long>(Favorites);
        copy.Pets = (long[])Pets.Clone();

        return copy;
    }

    /// <summary>
    /// 保存到默认路径，并更新当前设置
    /// </summary>
    internal void Save()
    {
        Write(FilePath);
        Default = this;
    }

    private bool _preserveBackup;

    /// <summary>
    /// 原子写入设置文件，已有文件时保留 .bak 备份
    /// </summary>
    /// <param name="path">目标文件路径</param>
    internal void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonConvert.SerializeObject(this, Newtonsoft.Json.Formatting.Indented), new UTF8Encoding(false));
            if (File.Exists(path))
                File.Replace(temp, path, _preserveBackup ? null : path + ".bak");
            else
                File.Move(temp, path);
            _preserveBackup = false;
        }
        finally
        {
            File.Delete(temp);
        }
    }
}