using CommunityToolkit.Mvvm.ComponentModel;
using CornerPaws.Properties;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;

namespace CornerPaws.ViewModels;

internal sealed class EditorAnimation : ObservableObject
{
    private bool _current;
    public bool IsCurrent { get => _current; set => SetProperty(ref _current, value); }
    public string Label => App.Text("Editor" + char.ToUpperInvariant(Action[0]) + Action[1..]);

    internal void Translate() => OnPropertyChanged(nameof(Label));

    private string _count;
    private string _fps;
    internal string Action { get; }
    public bool IsIdle => Action == "idle";
    internal BitmapSource Sheet { get; private set; }
    public bool HasImage => Sheet != null;
    public BitmapSource Thumbnail => ValidFrames ? Frame(0) : null;
    internal int Length => int.TryParse(Count, out int value) ? value : 0;
    internal bool ValidFrames => HasImage && PetSpriteImporter.CanSplit(Sheet, Length);

    internal double Rate => double.TryParse(Fps.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
        CultureInfo.InvariantCulture, out double value) ? value : -1;

    public bool Valid => !HasImage || (ValidFrames && Rate is >= 0 and <= Settings.FramesPerSecond);

    public string Count
    {
        get => _count;
        set
        {
            if (SetProperty(ref _count, value))
            {
                OnPropertyChanged(nameof(Thumbnail));
                OnPropertyChanged(nameof(Valid));
            }
        }
    }

    public string Fps
    {
        get => _fps;
        set
        {
            if (SetProperty(ref _fps, value))
                OnPropertyChanged(nameof(Valid));
        }
    }

    internal EditorAnimation(string action)
    {
        Action = action;
        _count = "1";
        _fps = "8";
    }

    internal void Set(BitmapSource sheet, int count = 1, double fps = 8)
    {
        Sheet = sheet;
        _count = count.ToString(CultureInfo.InvariantCulture);
        _fps = fps.ToString("0.######", CultureInfo.InvariantCulture);
        OnPropertyChanged(string.Empty);
    }

    internal BitmapSource Frame(int index) => Sprite.Crop(Sheet, Length, index);

    internal void Move(int from, int to)
    {
        BitmapSource[] frames = Enumerable.Range(0, Length).Select(Frame).ToArray();
        (frames[from], frames[to]) = (frames[to], frames[from]);
        Sheet = PetSpriteImporter.Join(frames);
        OnPropertyChanged(nameof(Thumbnail));
    }
}

internal sealed record EditorLanguage(string Code, string Label)
{
    public override string ToString() => Label;
}

internal sealed class PetEditorViewModel : ObservableObject
{
    private readonly Dictionary<string, Info> _translations = new Dictionary<string, Info>(StringComparer.OrdinalIgnoreCase);
    private int _speed = 5;
    private double _scale = 1;
    private string _language;
    private JObject _metadata = new JObject();

    internal PetInfo Original { get; private set; }
    internal bool Dirty { get; set; }
    public EditorLanguage[] Languages { get; private set; }

    public string Language
    {
        get => _language;
        set
        {
            if (value != null && SetProperty(ref _language, value))
            {
                OnPropertyChanged(nameof(Name));
                OnPropertyChanged(nameof(Description));
            }
        }
    }

    public string Name
    {
        get => _translations[Language].Name;
        set
        {
            Info info = _translations[Language];
            if (info.Name == value)
                return;

            info.Name = value;
            Dirty = true;
            OnPropertyChanged();
        }
    }

    public string Description
    {
        get => _translations[Language].Desc;
        set
        {
            Info info = _translations[Language];
            if (info.Desc == value)
                return;

            info.Desc = value;
            Dirty = true;
            OnPropertyChanged();
        }
    }

    public int Speed { get => _speed; set => SetProperty(ref _speed, value); }
    public double Scale { get => _scale; set => SetProperty(ref _scale, value); }
    public EditorAnimation[] Animations { get; } = [new("icon"), new("idle"), new("walk"), new("run"), new("pet"), new("drag"), new("fall")];

    internal PetEditorViewModel()
    {
        _translations.Add("zh-CN", new Info { Name = string.Empty, Desc = string.Empty });
        _translations.Add("en-US", new Info { Name = string.Empty, Desc = string.Empty });
        _language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh" ? "zh-CN" : "en-US";
        UpdateLanguageChoices();
        PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(Speed) or nameof(Scale))
                Dirty = true;
        };
        foreach (EditorAnimation animation in Animations)
            animation.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName is not (nameof(EditorAnimation.IsCurrent) or nameof(EditorAnimation.Label)))
                    Dirty = true;
            };
    }

    private void UpdateLanguageChoices()
    {
        Languages = _translations.Keys.Select(code => new EditorLanguage(code, code switch
        {
            "zh-CN" => "简体中文",
            "en-US" => "English",
            _ => code
        })).ToArray();
    }

    internal static PetEditorViewModel Open(PetInfo pet, bool edit)
    {
        PetEditorViewModel draft = new PetEditorViewModel
        {
            Original = edit ? pet : null,
            Speed = PetLoader.DefaultSpeed(pet),
            Scale = Math.Round(pet.Scale, 4),
            _language = pet.DefaultI18N.Name
        };
        JObject metadata = pet.WorkshopFolder == null
            ? new JObject()
            : PetPackageService.ReadMetadata(pet.WorkshopFolder);
        draft._metadata = metadata;
        foreach (I18n translation in pet.I18Ns)
        {
            draft._translations.TryAdd(translation.Name, new Info());
            Info info = draft._translations[translation.Name];
            if (!string.IsNullOrEmpty(info.Name))
                continue;

            info.Name = translation.Info.Name;
            info.Desc = translation.Info.Desc ?? string.Empty;
        }
        draft._language = draft._translations.Keys.First(code => string.Equals(code, draft._language, StringComparison.OrdinalIgnoreCase));
        draft.UpdateLanguageChoices();

        JArray automatic = metadata["autoActions"] as JArray;
        void Load(int index, BitmapSource embedded, int count, double fps, string folder)
        {
            EditorAnimation animation = draft.Animations[index];
            bool useFallback = automatic?.Any(item => item.Type == JTokenType.String && (string)item == animation.Action) == true;
            if (count < 1 || (!animation.IsIdle && useFallback))
                return;

            BitmapSource sheet = embedded ?? PetLoader.TryLoadSheet(folder, animation.Action, count);
            if (sheet == null || !PetSpriteImporter.CanSplit(sheet, count))
                throw new InvalidDataException(App.Text("EditorReadFailed"));
            animation.Set(sheet, count, Math.Round(fps, 5));
        }

        Load(0, pet.Icon, pet.WorkshopFolder == null ? 1 : pet.WorkshopIconLength,
            ((double?)metadata["iconSpeed"] ?? 0.2) * Settings.FramesPerSecond, pet.WorkshopFolder);
        Load(1, pet.IdleSpriteSheet, pet.IdleLength, pet.IdleSpeed * Settings.FramesPerSecond, pet.WorkshopFolder);
        Load(2, pet.WalkSpriteSheet, pet.WalkLength, pet.WalkSpeed * Settings.FramesPerSecond, pet.WorkshopFolder);
        Load(3, pet.RunSpriteSheet, pet.RunLength, pet.RunSpeed * Settings.FramesPerSecond, pet.WorkshopFolder);
        Load(4, pet.PetSpriteSheet, pet.PetLength, pet.PetSpeed * Settings.FramesPerSecond, pet.WorkshopFolder);
        Load(5, null, pet.DragAnimation.Length, pet.DragAnimation.Speed * Settings.FramesPerSecond, pet.WorkshopMotionFolder);
        Load(6, null, pet.FallAnimation.Length, pet.FallAnimation.Speed * Settings.FramesPerSecond, pet.WorkshopMotionFolder);
        draft.Dirty = false;

        return draft;
    }

    internal EditorAnimation Resolve(int index)
    {
        if (Animations[index].HasImage)
            return Animations[index];
        if (index == 3 && Animations[2].HasImage)
            return Animations[2];
        if (index == 6 && Animations[5].HasImage)
            return Animations[5];

        return Animations[1];
    }

    internal JObject Metadata()
    {
        Info fallback = _translations["en-US"];
        if (string.IsNullOrWhiteSpace(fallback.Name))
            fallback = _translations.Values.FirstOrDefault(info => !string.IsNullOrWhiteSpace(info.Name));
        if (fallback == null || !Animations[1].HasImage)
            throw new InvalidDataException(App.Text("EditorRequired"));
        if (_translations.Values.Any(info => string.IsNullOrWhiteSpace(info.Name) && !string.IsNullOrWhiteSpace(info.Desc)))
            throw new InvalidDataException(App.Text("EditorTranslationNameRequired"));
        if (Animations.Any(animation => !animation.Valid))
            throw new InvalidDataException(App.Text("EditorInvalid"));

        JObject data = (JObject)_metadata.DeepClone();
        JArray previous = data["i18n"] as JArray;
        JArray languages = new JArray();
        foreach ((string code, Info translation) in _translations)
        {
            if (string.IsNullOrWhiteSpace(translation.Name))
                continue;

            JObject language = previous?.OfType<JObject>().FirstOrDefault(item =>
                string.Equals((string)item["name"], code, StringComparison.OrdinalIgnoreCase)) ?? new JObject();
            JObject info = language["info"] as JObject ?? new JObject();
            info["name"] = translation.Name.Trim();
            info["desc"] = translation.Desc;
            language["name"] = code;
            language["info"] = info;
            languages.Add(language);
        }
        data["i18n"] = languages;
        data["name"] = fallback.Name.Trim();
        data["description"] = fallback.Desc;
        if (data.ContainsKey("desc"))
            data["desc"] = fallback.Desc;
        data["speed"] = Speed;
        data["scale"] = Scale * 2;
        data["autoActions"] = new JArray(Animations.Take(5).Where(item => !item.HasImage).Select(item => item.Action));

        return data;
    }
}