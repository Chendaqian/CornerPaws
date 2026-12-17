using CornerPaws.Properties;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Media.Imaging;

namespace CornerPaws.Core.Services;

/// <summary>
/// 从程序集资源和本地文件夹加载宠物目录，并创建宠物实例
/// </summary>
internal static class PetLoader
{
    /// <summary>
    /// 随包宠物素材目录
    /// </summary>
    internal static readonly string BundledFolder = Path.Combine(AppContext.BaseDirectory, "Data", "Pets");

    /// <summary>
    /// 用户本地宠物素材目录
    /// </summary>
    internal static readonly string LocalFolder = Path.Combine(Settings.DataFolder, "pets");

    // Workshop IDs identify the same pets even when their localized names change.
    private static readonly Dictionary<long, long> BuiltInIds = new Dictionary<long, long>
    {
        { 3414380233L, 0 }, // Chi Chi
        { 3414397526L, 1 }, // Oranz
        { 3414372584L, 2 }, // Capy
        { 3414168272L, 3 }, // Bongo
        { 3414408488L, 4 }, // Snowflake
        { 3414420577L, 5 }, // Wee-bit
        { 3414396775L, 6 }, // Nugget
        { 3414395656L, 7 }, // Niko
        { 3414411111L, 8 }, // Soca
        { 3414387926L, 9 }, // Cooper
        { 3414389365L, 10 }, // Egg Sheeran
    };

    /// <summary>
    /// 把创意工坊 ID 解析为内置序号，未知 ID 原样返回
    /// </summary>
    /// <param name="id">素材中的宠物 ID</param>
    /// <returns>目录使用的宠物 ID</returns>
    internal static long ResolvePetId(long id)
    {
        return BuiltInIds.TryGetValue(id, out long builtInId) ? builtInId : id;
    }

    /// <summary>
    /// 由素材速度换算默认移动速度
    /// </summary>
    /// <param name="info">宠物目录项</param>
    /// <returns>1 到 10 之间的移动速度</returns>
    internal static int DefaultSpeed(PetInfo info) => Math.Clamp((int)(info.Speed * 4f), 1, 10);

    /// <summary>
    /// 根据目录项创建宠物实例，并绑定全部动作
    /// </summary>
    /// <param name="info">宠物目录项</param>
    /// <returns>可直接显示的宠物实例</returns>
    public static Pet CreatePet(PetInfo info)
    {
        Sprite CreateSprite(string action, BitmapSource sheet, int length, float speed)
        {
            if (info.IsVSCodePet)
                return VSCodePetCatalog.CreateSprite(info, action == "pet" ? "swipe" : action);
            if (info.WorkshopFolder != null)
                sheet = TryLoadSheet(info.WorkshopFolder, action, length);

            return sheet == null ? CreateStillSprite(info) : new Sprite(sheet, length, speed);
        }

        Sprite idle = CreateSprite("idle", info.IdleSpriteSheet, info.IdleLength, info.IdleSpeed);
        Sprite walk = CreateSprite("walk", info.WalkSpriteSheet, info.WalkLength, info.WalkSpeed);
        Sprite run = CreateSprite("run", info.RunSpriteSheet, info.RunLength, info.RunSpeed);
        Sprite pet = CreateSprite("pet", info.PetSpriteSheet, info.PetLength, info.PetSpeed);

        Pet instance = new Pet(info.Id, info.Name, idle, walk, run, pet)
        {
            Speed = DefaultSpeed(info),
            Scale = info.Scale
        };
        Sprite drag = CreateOptionalSprite(info.WorkshopMotionFolder, "drag", info.DragAnimation);
        Sprite fall = CreateOptionalSprite(info.WorkshopMotionFolder, "fall", info.FallAnimation);
        instance.Petanimator.DragSprite = drag;
        instance.Petanimator.FallSprite = fall;
        Sprite[] sprites = [idle, walk, run, pet, drag, fall];
        instance.FrameSize = new System.Drawing.Size(
            sprites.Max(sprite => sprite?.FrameSize.Width ?? 0),
            sprites.Max(sprite => sprite?.FrameSize.Height ?? 0));

        return instance;
    }

    /// <summary>
    /// 读取设置页使用的单帧图标
    /// </summary>
    internal static BitmapSource LoadIcon(PetInfo pet)
    {
        if (pet.IsVSCodePet)
            return VSCodePetCatalog.LoadIcon(pet);
        if (pet.WorkshopFolder != null)
            return TryLoadSheet(pet.WorkshopFolder, "icon", pet.WorkshopIconLength, firstFrameOnly: true);

        return pet.Icon;
    }

    /// <summary>
    /// 为当前悬停的宠物创建预览动画
    /// </summary>
    internal static Sprite CreatePreview(PetInfo pet, BitmapSource icon = null)
    {
        if (pet.IsVSCodePet)
            return VSCodePetCatalog.CreateSprite(pet, "walk", icon);

        BitmapSource sheet = pet.WorkshopFolder == null
            ? pet.MenuSpriteSheet
            : TryLoadSheet(pet.WorkshopFolder, pet.WorkshopPreviewAction, pet.MenuLenght);

        return sheet == null ? CreateStillSprite(pet, icon) : new Sprite(sheet, pet.MenuLenght, pet.MenuSpeed);
    }

    internal static Sprite CreateStillSprite(PetInfo pet, BitmapSource icon = null, float speed = 0.2f)
    {
        icon ??= LoadIcon(pet) ?? PictureTranslator.DecodeSpriteImage("1|1\n#t");

        return new Sprite(icon, 1, speed);
    }

    private static Sprite CreateOptionalSprite(string folder, string action, (int Length, float Speed) animation)
    {
        if (animation.Length == 0)
            return null;

        BitmapSource sheet = TryLoadSheet(folder, action, animation.Length);

        return sheet == null ? null : new Sprite(sheet, animation.Length, animation.Speed);
    }

    /// <summary>
    /// 读取内置目录，并合并本地和随包的宠物素材
    /// </summary>
    /// <param name="localFolder">用户宠物目录，默认使用 LocalFolder</param>
    /// <returns>以宠物 ID 为键的目录</returns>
    internal static Dictionary<long, PetInfo> LoadPetCatalog(string localFolder = null)
    {
        Dictionary<long, PetInfo> catalog = ReadCatalog<PetInfo>("Data.json");
        foreach (KeyValuePair<long, PetInfo> entry in catalog)
        {
            PetInfo pet = entry.Value;
            pet.Id = entry.Key;
            pet.Icon = PictureTranslator.DecodeSpriteImage(pet.IconSpriteText);
            pet.IdleSpriteSheet = PictureTranslator.DecodeSpriteImage(pet.IdleSpriteText);
            pet.WalkSpriteSheet = PictureTranslator.DecodeSpriteImage(pet.WalkSpriteText);
            pet.RunSpriteSheet = PictureTranslator.DecodeSpriteImage(pet.RunSpriteText);
            pet.PetSpriteSheet = PictureTranslator.DecodeSpriteImage(pet.PetSpriteText);
            pet.MenuSpriteSheet = PictureTranslator.DecodeSpriteImage(pet.MenuSpriteText);
            pet.IconSpriteText = pet.IdleSpriteText = pet.WalkSpriteText = string.Empty;
            pet.RunSpriteText = pet.PetSpriteText = pet.MenuSpriteText = string.Empty;
        }

        AddPetFolder(catalog, localFolder);
        AddPetFolder(catalog, BundledFolder, bundledWorkshop: true);

        return catalog;
    }

    /// <summary>
    /// 把文件夹中的宠物加入目录
    /// </summary>
    /// <param name="catalog">目标目录</param>
    /// <param name="folder">宠物素材根目录</param>
    /// <param name="bundledWorkshop">是否来自随包创意工坊素材</param>
    internal static void AddPetFolder(Dictionary<long, PetInfo> catalog, string folder, bool bundledWorkshop = false)
    {
        if (!Directory.Exists(folder))
            return;

        Dictionary<long, I18n[]> translations = ReadCatalog<I18n[]>("WorkshopPets.json");
        try
        {
            foreach (string directory in Directory.GetDirectories(folder).OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
            {
                if (!long.TryParse(Path.GetFileName(directory), out long id) || id <= 0)
                    continue;

                if (catalog.TryGetValue(ResolvePetId(id), out PetInfo existing))
                {
                    // 合并到原卡片，补充随包动作并保留素材来源
                    if (bundledWorkshop && !existing.IsVSCodePet && !existing.IsSteamWorkshopPet && File.Exists(Path.Combine(directory, "data.json")))
                    {
                        existing.IsSteamWorkshopPet = true;
                        LoadWorkshopMotion(existing, directory);
                    }
                    continue;
                }

                translations.TryGetValue(id, out I18n[] localized);
                PetInfo pet = LoadWorkshopPet(directory, id, localized);
                if (pet == null)
                    continue;
                pet.IsSteamWorkshopPet = bundledWorkshop;
                catalog.Add(id, pet);
            }
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            Debug.WriteLine(error.Message);
        }
    }

    /// <summary>
    /// 从程序集资源读取 JSON 目录
    /// </summary>
    /// <typeparam name="TValue">目录项类型。</typeparam>
    /// <param name="name">资源文件名</param>
    /// <returns>反序列化后的目录</returns>
    private static Dictionary<long, TValue> ReadCatalog<TValue>(string name)
    {
        Assembly assembly = typeof(PetLoader).Assembly;
        using Stream stream = assembly.GetManifestResourceStream($"CornerPaws.Data.{name}");
        using StreamReader reader = new StreamReader(stream, Encoding.UTF8);

        return JsonConvert.DeserializeObject<Dictionary<long, TValue>>(reader.ReadToEnd());
    }

    /// <summary>
    /// 读取单个创意工坊宠物目录，非法素材返回 null
    /// </summary>
    /// <param name="directory">宠物素材目录</param>
    /// <param name="id">宠物 ID</param>
    /// <param name="localized">随包的翻译，没有时为 null</param>
    /// <returns>解析后的宠物目录项，失败时为 null</returns>
    private static PetInfo LoadWorkshopPet(string directory, long id, I18n[] localized)
    {
        try
        {
            JObject metadata = JObject.Parse(File.ReadAllText(Path.Combine(directory, "data.json"), Encoding.UTF8));
            string name = (string)metadata["name"];
            if (string.IsNullOrWhiteSpace(name))
                return null;

            PetInfo pet = metadata.ToObject<PetInfo>();
            pet.Id = id;
            pet.MenuLenght = (int?)metadata["iconLength"] ?? 1;
            pet.MenuSpeed = (float?)metadata["iconSpeed"] ?? 0.2f;
            pet.Speed = Math.Max(1, Math.Min(10, pet.Speed)) / 4f;
            pet.Scale = pet.Scale > 0 && pet.Scale <= 6 ? pet.Scale / 2f : 1f;
            if (localized != null)
                pet.I18Ns = localized;
            if (pet.I18Ns == null || pet.I18Ns.Length == 0)
            {
                string description = (string)metadata["description"] ?? (string)metadata["desc"] ?? string.Empty;
                pet.I18Ns = new[] { new I18n { Name = "en-US", Info = new Info { Name = name, Desc = description } } };
            }
            if (pet.I18Ns.Any(item => string.IsNullOrWhiteSpace(item?.Name) || string.IsNullOrWhiteSpace(item.Info?.Name)))
                return null;

            float[] rates = { pet.IdleSpeed, pet.WalkSpeed, pet.RunSpeed, pet.PetSpeed, pet.MenuSpeed };
            if (rates.Any(rate => !(rate >= 0 && rate <= 1)))
                return null;

            ValidateSheet(directory, "icon", pet.MenuLenght);
            ValidateSheet(directory, "idle", pet.IdleLength);
            ValidateSheet(directory, "walk", pet.WalkLength);
            ValidateSheet(directory, "run", pet.RunLength);
            ValidateSheet(directory, "pet", pet.PetLength);
            pet.WorkshopFolder = directory;
            pet.WorkshopIconLength = pet.MenuLenght;
            pet.WorkshopPreviewAction = "icon";
            SetWorkshopMotion(pet, directory, metadata);
            if (pet.MenuLenght == 1 || pet.MenuSpeed == 0)
            {
                bool useIdle = pet.IdleLength > 1 && pet.IdleSpeed > 0;
                pet.WorkshopPreviewAction = useIdle ? "idle" : "walk";
                pet.MenuLenght = useIdle ? pet.IdleLength : pet.WalkLength;
                pet.MenuSpeed = useIdle ? pet.IdleSpeed : pet.WalkSpeed;
            }

            return pet;
        }
        catch (Exception error) when (error is JsonException || IsWorkshopAssetError(error))
        {
            Debug.WriteLine($"Skipping {directory} ({error.Message})");

            return null;
        }
    }

    /// <summary>
    /// 为随包宠物补充拖拽和下落动作
    /// </summary>
    /// <param name="pet">要补充的宠物目录项</param>
    /// <param name="directory">随包素材目录</param>
    private static void LoadWorkshopMotion(PetInfo pet, string directory)
    {
        try
        {
            JObject metadata = JObject.Parse(File.ReadAllText(Path.Combine(directory, "data.json"), Encoding.UTF8));
            SetWorkshopMotion(pet, directory, metadata);
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Skipping Workshop animations in {directory} ({error.Message})");
        }
    }

    private static void SetWorkshopMotion(PetInfo pet, string directory, JObject metadata)
    {
        pet.WorkshopMotionFolder = directory;
        pet.DragAnimation = ReadOptionalAnimation(metadata, directory, "drag");
        pet.FallAnimation = ReadOptionalAnimation(metadata, directory, "fall");
    }

    private static (int Length, float Speed) ReadOptionalAnimation(JObject metadata, string directory, string name)
    {
        try
        {
            int length = (int?)metadata[$"{name}Length"] ?? 0;
            float speed = (float?)metadata[$"{name}Speed"] ?? 0.2f;
            if (length > 0 && speed is >= 0 and <= 1)
            {
                ValidateSheet(directory, name, length);

                return (length, speed);
            }
        }
        catch (Exception error) when (IsWorkshopAssetError(error))
        {
            Debug.WriteLine($"Skipping {name} animation in {directory} ({error.Message})");
        }

        return default;
    }

    private static void ValidateSheet(string directory, string name, int frames)
    {
        using FileStream file = File.OpenRead(Path.Combine(directory, name + ".png"));
        ReadSheetHeader(file, frames);
    }

    private static BitmapSource TryLoadSheet(string directory, string name, int frames, bool firstFrameOnly = false)
    {
        try
        {
            using FileStream file = File.OpenRead(Path.Combine(directory, name + ".png"));
            BitmapFrame source = ReadSheetHeader(file, frames);
            int width = firstFrameOnly ? source.PixelWidth / frames : source.PixelWidth;
            int height = source.PixelHeight;
            int stride = (width * source.Format.BitsPerPixel + 7) / 8;
            byte[] pixels = new byte[stride * height];
            source.CopyPixels(new Int32Rect(0, 0, width, height), pixels, stride, 0);
            BitmapSource bitmap = BitmapSource.Create(width, height, source.DpiX, source.DpiY,
                source.Format, source.Palette, pixels, stride);
            bitmap.Freeze();

            return bitmap;
        }
        catch (Exception error) when (IsWorkshopAssetError(error))
        {
            Debug.WriteLine($"Skipping {name} in {directory} ({error.Message})");

            return null;
        }
    }

    private static BitmapFrame ReadSheetHeader(FileStream file, int frames)
    {
        if (frames < 1 || frames > 256 || file.Length > 8388608)
            throw new InvalidDataException();

        PngBitmapDecoder decoder = new PngBitmapDecoder(file, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.None);
        BitmapFrame source = decoder.Frames[0];
        if (source.PixelHeight > 256 || source.PixelWidth > 8192 || source.PixelWidth % frames != 0 || source.PixelWidth / frames > 256)
            throw new InvalidDataException();

        return source;
    }

    private static bool IsWorkshopAssetError(Exception error) => error is IOException or InvalidDataException
        or UnauthorizedAccessException or ArgumentException or FormatException or OverflowException or NotSupportedException
        or InvalidCastException or InvalidOperationException or System.Runtime.InteropServices.ExternalException;

    /// <summary>
    /// 把保存的宠物 ID 列表恢复为目录项，并保持槽位顺序
    /// </summary>
    /// <param name="ids">保存的宠物 ID</param>
    /// <param name="catalog">宠物目录</param>
    /// <returns>固定长度的选择槽位</returns>
    internal static PetInfo[] RestoreSelectedPets(long[] ids, Dictionary<long, PetInfo> catalog)
    {
        PetInfo[] selection = new PetInfo[Settings.PetLimit];
        HashSet<long> seen = new HashSet<long>();
        for (int index = 0; index < selection.Length && index < ids.Length; index++)
        {
            long id = ResolvePetId(ids[index]);
            if (id >= 0 && seen.Add(id))
                catalog.TryGetValue(id, out selection[index]);
        }

        return selection;
    }
}
