using CommunityToolkit.Mvvm.ComponentModel;
using CornerPaws.Properties;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Media.Imaging;

namespace CornerPaws.ViewModels;

/// <summary>
/// 显示器下拉选项
/// </summary>
/// <param name="Id">显示器标识，空字符串表示自动分配</param>
/// <param name="Label">下拉框显示文字</param>
internal sealed record DisplayChoice(string Id, string Label)
{
    /// <summary>
    /// 返回用于界面显示的标签
    /// </summary>
    /// <returns>显示器标签</returns>
    public override string ToString() => Label;
}

/// <summary>
/// 选择列表和槽位中的一个宠物卡片
/// </summary>
internal sealed class PetTile : ObservableObject
{
    private readonly SettingsViewModel _owner;
    private bool _selected;

    /// <summary>
    /// 对应的宠物目录项，空槽为 null
    /// </summary>
    internal PetInfo Pet { get; }

    /// <summary>
    /// 显示名称，空槽显示提示文字
    /// </summary>
    public string Name => Pet?.Name ?? App.Text("EmptySlot");

    /// <summary>
    /// 悬浮提示，包含名称和描述
    /// </summary>
    public string Hint => Pet == null ? Name : $"{Name}\n{Pet.Desc}";

    private BitmapSource _preview;

    public BitmapSource Icon => _preview ?? (Pet == null ? null : PetLoader.LoadIcon(Pet));

    /// <summary>
    /// 更新悬浮预览帧
    /// </summary>
    /// <param name="frame">预览帧，null 表示恢复图标</param>
    internal void Preview(BitmapSource frame)
    {
        SetProperty(ref _preview, frame, nameof(Icon));
    }

    /// <summary>
    /// 是否已在宠物选择槽位中
    /// </summary>
    public bool Selected
    {
        get => _selected;
        set => SetProperty(ref _selected, value);
    }

    /// <summary>
    /// 是否存在宠物
    /// </summary>
    public bool HasPet => Pet != null;

    public bool Favorite => HasPet && _owner.Draft.Favorites.Contains(Pet.Id);
    public string FavoriteAction => App.Text(Favorite ? "RemoveFavorite" : "AddFavorite");

    internal void RefreshFavorite()
    {
        OnPropertyChanged(nameof(Favorite));
        OnPropertyChanged(nameof(FavoriteAction));
    }

    public bool Local => Pet?.WorkshopFolder != null &&
        string.Equals(Pet.WorkshopFolder, System.IO.Path.Combine(PetLoader.LocalFolder, Pet.Id.ToString()), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 是否设置了自定义缩放
    /// </summary>
    public bool HasCustomSize => HasPet && _owner.Draft.PetScales.ContainsKey(Pet.Id);

    /// <summary>
    /// 宠物缩放，写入时更新设置草稿
    /// </summary>
    public float Size
    {
        get => HasPet ? _owner.Draft.ScaleFor(Pet.Id) : 1;
        set
        {
            if (!HasPet || Size == value)
                return;

            _owner.ChangeBehavior(settings => settings.PetScales[Pet.Id] = value);
            RefreshSize();
        }
    }

    /// <summary>
    /// 宠物移动速度，写入时更新设置草稿
    /// </summary>
    public int Speed
    {
        get => !HasPet ? 1 : _owner.Draft.PetSpeeds.TryGetValue(Pet.Id, out int speed)
            ? speed
            : PetLoader.DefaultSpeed(Pet);
        set
        {
            if (!HasPet || value == Speed)
                return;

            bool useDefault = value == PetLoader.DefaultSpeed(Pet);
            _owner.ChangeBehavior(settings =>
            {
                if (useDefault)
                    settings.PetSpeeds.Remove(Pet.Id);
                else
                    settings.PetSpeeds[Pet.Id] = value;
            });
            OnPropertyChanged();
            _owner.Message = string.Empty;
        }
    }

    /// <summary>
    /// 宠物固定显示的显示器 ID，自动分配时为空
    /// </summary>
    internal string DisplayId => HasPet && _owner.Draft.PetDisplays.TryGetValue(Pet.Id, out string id) ? id : string.Empty;

    /// <summary>
    /// 当前选择的显示器选项，写入时更新设置草稿
    /// </summary>
    public DisplayChoice SelectedDisplay
    {
        get => _owner.DisplayChoices.FirstOrDefault(choice => choice.Id == DisplayId);
        set
        {
            if (!HasPet || value == null || value.Id == DisplayId)
                return;

            if (value.Id.Length == 0)
                _owner.Draft.PetDisplays.Remove(Pet.Id);
            else
                _owner.Draft.PetDisplays[Pet.Id] = value.Id;
            OnPropertyChanged();
            _owner.Message = string.Empty;
        }
    }

    /// <summary>
    /// 通知界面刷新显示器选项
    /// </summary>
    internal void RefreshDisplay() => OnPropertyChanged(nameof(SelectedDisplay));

    /// <summary>
    /// 清除该宠物的自定义缩放
    /// </summary>
    internal void UseDefaultSize()
    {
        _owner.ChangeBehavior(settings => settings.PetScales.Remove(Pet.Id));
        RefreshSize();
    }

    /// <summary>
    /// 通知界面刷新缩放相关属性
    /// </summary>
    internal void RefreshSize()
    {
        OnPropertyChanged(nameof(Size));
        OnPropertyChanged(nameof(HasCustomSize));
        _owner.Message = string.Empty;
    }

    /// <summary>
    /// 创建宠物卡片
    /// </summary>
    /// <param name="pet">宠物目录项，空槽为 null</param>
    /// <param name="owner">所属的设置视图模型</param>
    internal PetTile(PetInfo pet, SettingsViewModel owner)
    {
        _owner = owner;
        Pet = pet;
    }

    /// <summary>
    /// 通知界面刷新本地化文本
    /// </summary>
    internal void Translate()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Hint));
        OnPropertyChanged(nameof(FavoriteAction));
    }
}

/// <summary>
/// 设置窗口的视图模型，管理工作中的设置草稿和宠物槽位
/// </summary>
internal sealed class SettingsViewModel : ObservableObject
{
    private Settings _draft;
    private string _message;

    /// <summary>
    /// 行为草稿发生变化时触发，用于实时预览
    /// </summary>
    internal event Action<Action<Settings>> BehaviorChanged;

    /// <summary>
    /// 修改设置草稿并通知实时预览
    /// </summary>
    /// <param name="change">对草稿执行的修改</param>
    internal void ChangeBehavior(Action<Settings> change)
    {
        change(Draft);
        BehaviorChanged?.Invoke(change);
    }

    /// <summary>
    /// 当前工作草稿，保存前不会影响正式设置
    /// </summary>
    public Settings Draft => _draft;

    /// <summary>
    /// 宠物可选择的显示器
    /// </summary>
    public ObservableCollection<DisplayChoice> DisplayChoices { get; } = new ObservableCollection<DisplayChoice>();

    /// <summary>
    /// 根据当前显示器重建显示器选项
    /// </summary>
    /// <param name="displays">全部显示器</param>
    internal void UpdateDisplays(PetDisplay[] displays)
    {
        DisplayChoices.Clear();
        DisplayChoices.Add(new DisplayChoice(string.Empty, App.Text("Automatic")));
        for (int i = 0; i < displays.Length; i++)
        {
            PetDisplay screen = displays[i];
            if (!Draft.DisabledDisplays.Contains(screen.Id))
                DisplayChoices.Add(new DisplayChoice(screen.Id, $"{App.Text("Display")} {i + 1} · {screen.Bounds.Width} × {screen.Bounds.Height}"));
        }
        foreach (string id in Draft.PetDisplays.Values.Distinct())
        {
            if (!string.IsNullOrEmpty(id) && DisplayChoices.All(choice => choice.Id != id))
                DisplayChoices.Add(new DisplayChoice(id, App.Text("DisplayUnavailable")));
        }
        foreach (PetTile slot in Slots)
            slot.RefreshDisplay();
    }

    /// <summary>
    /// 默认宠物缩放，写入时更新草稿并刷新所有卡片
    /// </summary>
    public float DefaultSize
    {
        get => Draft.PetScale;
        set
        {
            if (Draft.PetScale == value)
                return;

            ChangeBehavior(settings => settings.PetScale = value);
            foreach (PetTile slot in Slots)
                slot.RefreshSize();
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 与鼠标的互动方式
    /// </summary>
    public string Interaction
    {
        get => Draft.Interaction;
        set
        {
            if (value is not ("Friendly" or "Avoid" or "Observe") || value == Draft.Interaction)
                return;

            ChangeBehavior(settings => settings.Interaction = value);
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 是否使用自定义活动范围
    /// </summary>
    public bool BoundaryEnabled
    {
        get => Draft.BoundaryEnabled;
        set
        {
            if (value == Draft.BoundaryEnabled)
                return;

            ChangeBehavior(settings => settings.BoundaryEnabled = value);
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 已选择的宠物槽位
    /// </summary>
    public ObservableCollection<PetTile> Slots { get; } = new ObservableCollection<PetTile>();

    /// <summary>
    /// 全部宠物卡片
    /// </summary>
    public PetTile[] Catalog { get; private set; }

    private string _search = string.Empty;
    private bool _favoritesOnly;
    private bool _selectedOnly;

    public string Search
    {
        get => _search;
        set
        {
            if (SetProperty(ref _search, value))
                OnPropertyChanged(nameof(VisibleCatalog));
        }
    }

    public bool FavoritesOnly
    {
        get => _favoritesOnly;
        set
        {
            if (SetProperty(ref _favoritesOnly, value))
                OnPropertyChanged(nameof(VisibleCatalog));
        }
    }

    public bool SelectedOnly
    {
        get => _selectedOnly;
        set
        {
            if (SetProperty(ref _selectedOnly, value))
                OnPropertyChanged(nameof(VisibleCatalog));
        }
    }

    public PetTile[] VisibleCatalog
    {
        get
        {
            string query = Search.Trim();
            if (query.Length == 0 && !FavoritesOnly && !SelectedOnly)
                return Catalog;

            return Catalog.Where(tile => (!SelectedOnly || tile.Selected) && (!FavoritesOnly || tile.Favorite) &&
                (query.Length == 0 || tile.Pet.I18Ns.Any(item =>
                    item.Info.Name.Contains(query, StringComparison.OrdinalIgnoreCase)))).ToArray();
        }
    }

    internal void ToggleFavorite(PetTile tile)
    {
        if (!Draft.Favorites.Add(tile.Pet.Id))
            Draft.Favorites.Remove(tile.Pet.Id);
        tile.RefreshFavorite();
        Slots.FirstOrDefault(slot => slot.Pet == tile.Pet)?.RefreshFavorite();
        if (FavoritesOnly)
            OnPropertyChanged(nameof(VisibleCatalog));
        Message = string.Empty;
    }

    internal void RemoveFromCatalog(PetInfo pet)
    {
        Remove(pet);
        Draft.RemovePet(pet.Id);
        Catalog = Catalog.Where(tile => tile.Pet.Id != pet.Id).ToArray();
        OnPropertyChanged(nameof(VisibleCatalog));
        Message = App.Text("EditorDeleted");
    }

    internal PetTile UpdateCatalog(PetInfo pet)
    {
        int index = Array.FindIndex(Catalog, item => item.Pet.Id == pet.Id);
        PetTile tile = new PetTile(pet, this);
        PetTile[] updated = new PetTile[Catalog.Length + (index < 0 ? 1 : 0)];
        Catalog.CopyTo(updated, 0);
        updated[index < 0 ? Catalog.Length : index] = tile;
        Catalog = updated;
        for (int slot = 0; slot < Slots.Count; slot++)
        {
            if (Slots[slot].Pet?.Id == pet.Id)
                Slots[slot] = new PetTile(pet, this);
        }
        RefreshSelection();
        OnPropertyChanged(nameof(VisibleCatalog));

        return tile;
    }

    /// <summary>
    /// 状态提示文字
    /// </summary>
    public string Message
    {
        get => _message;
        set => SetProperty(ref _message, value);
    }

    /// <summary>
    /// 用宠物目录和当前选择初始化视图模型
    /// </summary>
    /// <param name="pets">全部宠物目录项</param>
    /// <param name="selection">当前选择的宠物槽位</param>
    internal SettingsViewModel(IEnumerable<PetInfo> pets, PetInfo[] selection)
    {
        Catalog = pets.Select(pet => new PetTile(pet, this)).ToArray();
        Load(Settings.Default.Copy(), selection);
    }

    /// <summary>
    /// 恢复默认设置和默认宠物选择
    /// </summary>
    internal void Reset()
    {
        Settings defaults = Settings.CreateDefaults(App.Catalog);
        Load(defaults, PetLoader.RestoreSelectedPets(defaults.Pets, App.Catalog));
        foreach (PetTile tile in Catalog)
            tile.RefreshFavorite();
        OnPropertyChanged(nameof(VisibleCatalog));
        PetManager.SetBounds(defaults.MinX, defaults.MaxX);
    }

    /// <summary>
    /// 载入设置草稿和宠物选择
    /// </summary>
    /// <param name="draft">设置草稿</param>
    /// <param name="selection">宠物选择槽位</param>
    private void Load(Settings draft, PetInfo[] selection)
    {
        _draft = draft;
        Slots.Clear();
        foreach (PetInfo pet in selection)
            Slots.Add(new PetTile(pet, this));
        RefreshSelection();
        OnPropertyChanged(nameof(Draft));
        OnPropertyChanged(nameof(DefaultSize));
        OnPropertyChanged(nameof(Interaction));
        OnPropertyChanged(nameof(BoundaryEnabled));
    }

    /// <summary>
    /// 通知所有卡片刷新本地化文本
    /// </summary>
    internal void Translate()
    {
        foreach (PetTile tile in Slots.Concat(Catalog))
            tile.Translate();
        Message = string.Empty;
    }

    /// <summary>
    /// 从槽位移除指定宠物
    /// </summary>
    /// <param name="pet">要移除的宠物</param>
    internal void Remove(PetInfo pet)
    {
        PetTile slot = Slots.FirstOrDefault(item => item.Pet == pet);
        if (slot != null)
            Select(null, Slots.IndexOf(slot));
    }

    /// <summary>
    /// 把卡片放入槽位：目录中的宠物复制进来，槽位中的宠物调整顺序
    /// </summary>
    /// <param name="tile">拖拽的卡片</param>
    /// <param name="destination">目标槽位序号</param>
    internal void Drop(PetTile tile, int destination)
    {
        int source = Slots.IndexOf(tile);
        if (source < 0)
        {
            Select(tile.Pet, destination);
        }
        else if (source != destination && tile.HasPet)
        {
            Slots.Move(source, destination);
            Message = string.Empty;
        }
    }

    /// <summary>
    /// 把宠物放入指定槽位，已选择时忽略，没有空位时显示提示
    /// </summary>
    /// <param name="pet">要选择的宠物，null 表示清空槽位</param>
    /// <param name="index">目标槽位序号，-1 表示第一个空槽</param>
    internal void Select(PetInfo pet, int index = -1)
    {
        if (pet != null && Slots.Any(slot => slot.Pet == pet))
            return;
        if (index < 0)
            index = Slots.IndexOf(Slots.FirstOrDefault(slot => slot.Pet == null));
        if (index < 0)
        {
            Message = App.Text("FullSlots");
            return;
        }
        Slots[index] = new PetTile(pet, this);
        RefreshSelection();
    }

    /// <summary>
    /// 根据槽位刷新目录卡片的选择状态
    /// </summary>
    private void RefreshSelection()
    {
        foreach (PetTile tile in Catalog)
            tile.Selected = Slots.Any(slot => slot.Pet == tile.Pet);
        if (SelectedOnly)
            OnPropertyChanged(nameof(VisibleCatalog));
        Message = string.Empty;
    }

    /// <summary>
    /// 保存草稿，更新开机启动项和当前活动的宠物
    /// </summary>
    internal void Apply()
    {
        Settings preferences = Draft.Copy();
        preferences.MinX = PetManager.MinX;
        preferences.MaxX = PetManager.MaxX;
        preferences.Pets = Slots.Select(slot => slot.Pet?.Id ?? -1).ToArray();
        using RegistryKey key = preferences.Startup == Settings.Default.Startup
            ? null
            : Registry.CurrentUser.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run");
        string previous = key?.GetValue(Settings.AppName) as string;
        if (key != null)
            SetStartup(key, preferences.Startup ? $"\"{Environment.ProcessPath}\"" : null);

        try
        {
            preferences.Save();
        }
        catch
        {
            if (key != null)
                SetStartup(key, previous);
            throw;
        }
        PetManager.Configure(preferences);
        PetManager.ApplySelection(Slots.Select(slot => slot.Pet).ToArray());
        Message = App.Text("Applied");
    }

    /// <summary>
    /// 写入或删除开机启动项
    /// </summary>
    /// <param name="key">当前用户的启动项注册表键</param>
    /// <param name="command">启动命令，null 表示删除</param>
    private static void SetStartup(RegistryKey key, string command)
    {
        if (command == null)
            key.DeleteValue(Settings.AppName, false);
        else
            key.SetValue(Settings.AppName, command);
    }
}