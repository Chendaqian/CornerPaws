using CornerPaws.Properties;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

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
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
                    or ArgumentException or NotSupportedException or FormatException or COMException or InvalidOperationException)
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
            IsVSCodePet = true,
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
        pet.IdleSpriteSheet = GifSpriteSheet.Load(prefix + "_idle_8fps.gif", out pet.IdleLength);
        pet.WalkSpriteSheet = GifSpriteSheet.Load(prefix + "_walk_8fps.gif", out pet.WalkLength);
        pet.RunSpriteSheet = GifSpriteSheet.Load(prefix + "_run_8fps.gif", out pet.RunLength);
        pet.PetSpriteSheet = GifSpriteSheet.Load(prefix + "_swipe_8fps.gif", out pet.PetLength);
        pet.MenuSpriteSheet = pet.WalkSpriteSheet;
        pet.MenuLenght = pet.WalkLength;
        pet.Icon = Sprite.Crop(pet.IdleSpriteSheet, pet.IdleLength, 0);

        return pet;
    }
}