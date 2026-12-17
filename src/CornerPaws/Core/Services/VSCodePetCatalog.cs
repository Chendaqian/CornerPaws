using CornerPaws.Properties;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media.Imaging;

namespace CornerPaws.Core.Services;

/// <summary>
/// 把 VS Code Pets 的 GIF 素材导入宠物目录
/// </summary>
internal static class VSCodePetCatalog
{
    private const float AnimationSpeed = 8f / Settings.FramesPerSecond;

    /// <summary>
    /// 随包的 VS Code Pets 素材目录
    /// </summary>
    internal static readonly string BundledFolder = Path.Combine(AppContext.BaseDirectory, "Data", "VSCodePets");

    /// <summary>
    /// index.json 中的一条宠物记录
    /// </summary>
    private sealed class Entry
    {
        /// <summary>
        /// 稳定的宠物 ID
        /// </summary>
        public long Id { get; set; }

        /// <summary>
        /// 素材文件名的公共前缀
        /// </summary>
        public string File { get; set; }

        /// <summary>
        /// 英文名称
        /// </summary>
        public string En { get; set; }

        /// <summary>
        /// 中文名称
        /// </summary>
        public string Zh { get; set; }

        /// <summary>
        /// 英文描述
        /// </summary>
        public string EnDesc { get; set; }

        /// <summary>
        /// 中文描述
        /// </summary>
        public string ZhDesc { get; set; }

        /// <summary>
        /// 默认移动速度
        /// </summary>
        public int Speed { get; set; }
    }

    /// <summary>
    /// 依次返回随包目录、缓存目录和已安装扩展的素材目录
    /// </summary>
    /// <returns>候选素材目录</returns>
    private static IEnumerable<string> FindFolders()
    {
        yield return BundledFolder;
        yield return Path.Combine(Settings.DataFolder, "vscode-pets", "1.37.0");
        foreach (string editor in new[] { ".vscode", ".vscode-insiders" })
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), editor, "extensions");
            if (!Directory.Exists(folder))
                continue;

            string[] extensions;
            try
            {
                extensions = Directory.GetDirectories(folder, "tonybaloney.vscode-pets-*");
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                continue;
            }
            foreach (string extension in extensions.OrderByDescending(path => path, StringComparer.OrdinalIgnoreCase))
                yield return Path.Combine(extension, "media");
        }
    }

    /// <summary>
    /// 把可用的 VS Code Pets 加入目录，已存在的 ID 跳过
    /// </summary>
    /// <param name="catalog">目标目录</param>
    /// <param name="folders">素材目录，默认自动查找</param>
    internal static void AddTo(Dictionary<long, PetInfo> catalog, IEnumerable<string> folders = null)
    {
        using Stream stream = typeof(VSCodePetCatalog).Assembly.GetManifestResourceStream("CornerPaws.Data.VSCodePets.index.json");
        using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
        Entry[] entries = JsonConvert.DeserializeObject<Entry[]>(reader.ReadToEnd());
        string[] sources = (folders ?? FindFolders()).Where(Directory.Exists).ToArray();
        foreach (Entry entry in entries)
        {
            if (catalog.ContainsKey(entry.Id))
                continue;

            foreach (string source in sources)
            {
                string prefix = Path.Combine(source, entry.File);
                if (!File.Exists(prefix + "_idle_8fps.gif"))
                    continue;
                try
                {
                    catalog.Add(entry.Id, Load(entry, prefix));
                    break;
                }
                catch (Exception error) when (IsGifError(error))
                {
                    Debug.WriteLine($"Skipping {prefix}: {error.Message}");
                }
            }
        }
    }

    /// <summary>
    /// 从一组 GIF 素材创建宠物目录项
    /// </summary>
    /// <param name="entry">宠物记录</param>
    /// <param name="prefix">素材文件名的公共前缀</param>
    /// <returns>解析后的宠物目录项</returns>
    private static PetInfo Load(Entry entry, string prefix)
    {
        PetInfo pet = new PetInfo
        {
            Id = entry.Id,
            GifPrefix = prefix,
            Speed = entry.Speed / 4f,
            Scale = 0.5f,
            I18Ns =
            [
                new I18n { Name = "en-US", Info = new Info { Name = entry.En, Desc = entry.EnDesc } },
                new I18n { Name = "zh-CN", Info = new Info { Name = entry.Zh, Desc = entry.ZhDesc } }
            ],
            IdleSpeed = AnimationSpeed,
            WalkSpeed = AnimationSpeed,
            RunSpeed = AnimationSpeed,
            PetSpeed = AnimationSpeed,
            MenuSpeed = AnimationSpeed
        };
        pet.IdleLength = GifSpriteSheet.ReadFrameCount(prefix + "_idle_8fps.gif");
        pet.WalkLength = GifSpriteSheet.ReadFrameCount(prefix + "_walk_8fps.gif");
        pet.RunLength = GifSpriteSheet.ReadFrameCount(prefix + "_run_8fps.gif");
        pet.PetLength = GifSpriteSheet.ReadFrameCount(prefix + "_swipe_8fps.gif");
        pet.MenuLenght = pet.WalkLength;

        return pet;
    }

    internal static BitmapSource LoadIcon(PetInfo pet)
    {
        try
        {
            return GifSpriteSheet.Load($"{pet.GifPrefix}_idle_8fps.gif", out _, iconOnly: true);
        }
        catch (Exception error) when (IsGifError(error))
        {
            Debug.WriteLine($"Skipping {pet.GifPrefix} icon: {error.Message}");

            return null;
        }
    }

    /// <summary>
    /// 动画只由活动宠物或当前预览持有，素材失效时尝试显示待机图标
    /// </summary>
    internal static Sprite CreateSprite(PetInfo pet, string action, BitmapSource icon = null)
    {
        string path = $"{pet.GifPrefix}_{action}_8fps.gif";
        try
        {
            BitmapSource sheet = GifSpriteSheet.Load(path, out int count);

            return new Sprite(sheet, count, AnimationSpeed);
        }
        catch (Exception error) when (IsGifError(error))
        {
            Debug.WriteLine($"Skipping {path}: {error.Message}");

            return PetLoader.CreateStillSprite(pet, icon, AnimationSpeed);
        }
    }

    private static bool IsGifError(Exception error) => error is IOException or InvalidDataException or UnauthorizedAccessException
        or ArgumentException or NotSupportedException or FormatException or COMException or InvalidOperationException;
}
