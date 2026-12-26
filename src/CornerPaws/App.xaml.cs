using CornerPaws.Properties;
using CornerPaws.Views;
using Hardcodet.Wpf.TaskbarNotification;
using Microsoft.Win32;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Resources;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;

namespace CornerPaws;

/// <summary>
/// 在初始化 WPF 前检查单实例，所有版本共用同一个互斥体
/// </summary>
internal static class Program
{
    [STAThread]
    internal static int Main()
    {
        using Mutex instance = new Mutex(false, Settings.AppName, out bool first);
        if (!first)
            return 0;

        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        App app = new App();
        app.InitializeComponent();

        return app.Run();
    }
}

/// <summary>
/// 负责设置加载、托盘菜单和宠物桌面层
/// </summary>
public partial class App : Application
{
    private static readonly ResourceManager _strings = new ResourceManager("CornerPaws.SettingsMenu", typeof(App).Assembly);
    internal static Dictionary<long, PetInfo> Catalog { get; private set; }

    private TaskbarIcon _tray;
    private SettingsWindow _settings;
    private PetDesktop _overlay;
    private string _theme;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(IntPtr window);

    /// <summary>
    /// 初始化宠物目录、设置、托盘图标和桌面宠物
    /// </summary>
    /// <param name="e">启动事件参数</param>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        Catalog = PetLoader.LoadPetCatalog(PetLoader.LocalFolder);
        try
        {
            Settings.Initialize(Catalog);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            AppLog.Write(error);
            MessageBox.Show(Text("LoadFailed") + Environment.NewLine + error.Message,
                Settings.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        Settings preferences = Settings.Default;
        SetLanguage(preferences.Language);
        SetTheme(preferences.Theme);
        SystemEvents.UserPreferenceChanged += OnPreferencesChanged;
        PetManager.Configure(preferences);
        PetManager.ApplySelection(PetLoader.RestoreSelectedPets(preferences.Pets, Catalog));

        _tray = (TaskbarIcon)FindResource("TrayIcon");
        _tray.TrayLeftMouseDown += (sender, args) => ShowSettings(true);
        ContextMenu menu = new ContextMenu { Placement = PlacementMode.MousePoint };
        menu.Items.Add(CreateItem("Settings", "SettingsIconGeometry", () => ShowSettings(false)));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateItem("TrayExit", "ExitIconGeometry", Shutdown));
        _tray.ContextMenu = menu;
        _tray.PreviewTrayContextMenuOpen += (sender, args) =>
        {
            args.Handled = true;
            menu.UpdateDefaultStyle();
            menu.IsOpen = true;
            if (PresentationSource.FromVisual(menu) is HwndSource source)
                SetForegroundWindow(source.Handle);
            menu.Focus();
        };
        _overlay = new PetDesktop();
    }

    /// <summary>
    /// 创建带图标和本地化文字的托盘菜单项
    /// </summary>
    /// <param name="key">SettingsMenu 资源中的文字键</param>
    /// <param name="geometry">图标几何资源名</param>
    /// <param name="action">点击菜单项后执行的操作</param>
    /// <returns>配置好的菜单项</returns>
    private static MenuItem CreateItem(string key, string geometry, Action action)
    {
        System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path
        {
            Width = 16,
            Height = 16,
            Stretch = Stretch.Uniform,
            Data = (Geometry)Current.FindResource(geometry),
            Margin = new Thickness(2, 0, 8, 0)
        };
        icon.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "TextPrimaryBrush");
        TextBlock label = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        label.SetResourceReference(TextBlock.TextProperty, key);
        StackPanel header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(icon);
        header.Children.Add(label);
        MenuItem item = new MenuItem { Header = header };
        item.Click += (sender, args) => action();

        return item;
    }

    /// <summary>
    /// 显示设置窗口，按需切换宠物选择页
    /// </summary>
    /// <param name="choosePets">是否切换到宠物选择页</param>
    private void ShowSettings(bool choosePets)
    {
        if (_settings == null)
        {
            _settings = new SettingsWindow(_overlay);
            _settings.Closed += (sender, args) => _settings = null;
        }
        if (choosePets)
            _settings.ShowPets();
        _settings.Show();
        _settings.Activate();
    }

    /// <summary>
    /// 按资源键读取当前语言的界面文字
    /// </summary>
    /// <param name="key">SettingsMenu 资源键</param>
    /// <returns>本地化后的文字</returns>
    internal static string Text(string key) => _strings.GetString(key);

    /// <summary>
    /// 切换界面语言，并把资源写入应用资源字典
    /// </summary>
    /// <param name="name">语言名称，例如 zh-CN 或 en-US</param>
    internal void SetLanguage(string name)
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);
        ResourceSet defaults = _strings.GetResourceSet(CultureInfo.InvariantCulture, true, true);
        foreach (DictionaryEntry entry in defaults)
            Resources[entry.Key] = Text((string)entry.Key);
    }

    /// <summary>
    /// 切换浅色、深色或跟随系统的主题
    /// </summary>
    /// <param name="mode">主题模式：Dark、Light 或 System</param>
    internal void SetTheme(string mode)
    {
        _theme = mode;
        bool dark = mode == "Dark" || (mode == "System" && Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "AppsUseLightTheme", 1) is 0);
        Uri uri = new Uri(dark ? "Views/Themes/Dark.xaml" : "Views/Themes/Light.xaml", UriKind.Relative);
        if (Resources.MergedDictionaries[0].Source != uri)
            Resources.MergedDictionaries[0] = new ResourceDictionary { Source = uri };
    }

    /// <summary>
    /// 系统个性化设置变化时，跟随系统模式下重新应用主题
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">变化类型</param>
    private void OnPreferencesChanged(object sender, UserPreferenceChangedEventArgs args)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (_theme == "System")
                SetTheme(_theme);
        });
    }

    /// <summary>
    /// 释放桌面宠物和托盘图标
    /// </summary>
    /// <param name="e">退出事件参数</param>
    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnPreferencesChanged;
        _overlay?.Dispose();
        _tray?.Dispose();
        base.OnExit(e);
    }
}