using CornerPaws.Properties;
using CornerPaws.ViewModels;
using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace CornerPaws.Views;

/// <summary>
/// 设置窗口，管理显示器卡片、宠物选择、实时预览和更新检查
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _model;
    private readonly PetDesktop _overlay;
    private Action _acceptDialog;
    private IInputElement _dialogFocus;

    /// <summary>
    /// 初始化视图模型、显示器卡片和各类计时器
    /// </summary>
    /// <param name="overlay">桌面宠物管理器</param>
    internal SettingsWindow(PetDesktop overlay)
    {
        _overlay = overlay;
        PetLoader.AddPetFolder(App.Catalog, PetLoader.LocalFolder);
        _model = new SettingsViewModel(App.Catalog.Values, PetManager.GetSelection());
        InitializeComponent();
        _overlay.DisplaysChanged += RefreshDisplays;
        RefreshDisplays();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        _saveBehavior.Interval = TimeSpan.FromMilliseconds(250);
        _saveBehavior.Tick += (sender, args) => SaveBehavior();
        _model.BehaviorChanged += OnBehaviorChanged;
        DataContext = _model;
        Title = $"CornerPaws · {App.Text("Settings")}";
        VersionLink.Text = $"v{ReleaseCheck.CurrentVersion}";
        VersionLabel.Text = $"CornerPaws v{ReleaseCheck.CurrentVersion}";
        _preview.Interval = TimeSpan.FromMilliseconds(1000 / Settings.FramesPerSecond);
        _preview.Tick += (sender, args) => _hover?.Preview(_animation.AdvanceFrame());
        AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler(ClearMessage));
        AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler(ClearMessage));
        SpacesSlider.ValueChanged += ClearMessage;
        AvoidZoneSlider.ValueChanged += ClearMessage;
        Navigation.SelectionChanged += StopPreview;
        Editor.Saved += OnPetSaved;
    }

    /// <summary>
    /// 清除状态提示
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">路由事件参数</param>
    private void ClearMessage(object sender, RoutedEventArgs args) => _model.Message = string.Empty;

    /// <summary>
    /// 拖动标题栏移动窗口
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">鼠标事件参数</param>
    private void OnTitleDrag(object sender, MouseButtonEventArgs args) => DragMove();

    /// <summary>
    /// 关闭窗口
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">路由事件参数</param>
    private void OnClose(object sender, RoutedEventArgs args) => Close();

    /// <summary>
    /// 按 Escape 关闭重置对话框或窗口
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">键盘事件参数</param>
    private void OnKey(object sender, KeyEventArgs args)
    {
        if (args.Key != Key.Escape)
            return;

        args.Handled = true;
        if (DialogOverlay.IsVisible)
            CloseDialog();
        else
            Close();
    }

    /// <summary>
    /// 关闭前保存行为草稿，失败时弹出提示
    /// </summary>
    /// <param name="args">关闭事件参数</param>
    protected override void OnClosing(CancelEventArgs args)
    {
        if (!Dispatcher.HasShutdownStarted && (DialogOverlay.IsVisible || Editor.HasChanges))
        {
            args.Cancel = true;
            if (!DialogOverlay.IsVisible)
            {
                Editor.ConfirmDiscard(() =>
                {
                    Editor.ClearDraft();
                    Close();
                });
            }
            return;
        }
        if (!SaveBehavior() && !Dispatcher.HasShutdownStarted)
            MessageBox.Show(this, App.Text("SaveFailed"), Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        base.OnClosing(args);
    }

    /// <summary>
    /// 取消事件订阅、释放资源，并恢复语言和主题
    /// </summary>
    /// <param name="args">关闭后事件参数</param>
    protected override void OnClosed(EventArgs args)
    {
        _overlay.DisplaysChanged -= RefreshDisplays;
        _model.BehaviorChanged -= OnBehaviorChanged;
        _closing.Cancel();
        _closing.Dispose();
        StopPreview(this, null);
        PetManager.Configure(Settings.Default);
        App app = (App)Application.Current;
        app.SetLanguage(Settings.Default.Language);
        app.SetTheme(Settings.Default.Theme);
        if (!Dispatcher.HasShutdownStarted)
            _overlay.RefreshBehavior(null);
        base.OnClosed(args);
    }

    /// <summary>
    /// 处理显示模式、语言和主题下拉框的变化
    /// </summary>
    /// <param name="sender">下拉框</param>
    /// <param name="args">选择变化参数</param>
    private void OnAppearance(object sender, SelectionChangedEventArgs args)
    {
        if (sender is not ComboBox box || box.SelectedValue is not string value)
            return;

        App app = (App)Application.Current;
        if (box == ModeBox)
        {
            _model.Draft.DisplayMode = value;
            RefreshDisplays();
        }
        else if (box == LanguageBox)
        {
            app.SetLanguage(value);
            Title = $"CornerPaws · {App.Text("Settings")}";
            UpdateStatus.Text = CheckUpdate.IsEnabled ? string.Empty : App.Text("Checking");
            _model.Translate();
            RefreshDisplays();
        }
        else if (box == ThemeBox)
        {
            app.SetTheme(value);
        }
        _model.Message = string.Empty;
    }

    /// <summary>
    /// 显示重置确认对话框
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">路由事件参数</param>
    private void OnReset(object sender, RoutedEventArgs args)
    {
        ShowPrompt("Reset", App.Text("ResetPrompt"), "Reset", () =>
        {
            _model.Reset();
            RefreshDisplays();
        });
    }

    internal void ShowPrompt(string titleKey, string message, string actionKey, Action accept = null)
    {
        _acceptDialog = accept;
        _dialogFocus = Keyboard.FocusedElement;
        DialogTitle.Text = App.Text(titleKey);
        DialogMessage.Text = message;
        DialogAccept.Content = App.Text(actionKey);
        DialogCancel.Visibility = accept == null ? Visibility.Collapsed : Visibility.Visible;
        SettingsContent.IsEnabled = false;
        DialogOverlay.Visibility = Visibility.Visible;
        (accept == null ? DialogAccept : DialogCancel).Focus();
    }

    private void CloseDialog()
    {
        _acceptDialog = null;
        DialogOverlay.Visibility = Visibility.Collapsed;
        SettingsContent.IsEnabled = true;
        _dialogFocus?.Focus();
        _dialogFocus = null;
    }

    private void OnCancelDialog(object sender, RoutedEventArgs args) => CloseDialog();

    private void OnAcceptDialog(object sender, RoutedEventArgs args)
    {
        Action accept = _acceptDialog;
        CloseDialog();
        accept?.Invoke();
    }

    /// <summary>
    /// 应用设置草稿，失败时提示
    /// </summary>
    /// <returns>应用成功时返回 true</returns>
    private bool Apply()
    {
        Settings previous = Settings.Default;
        try
        {
            _model.Apply();
        }
        catch (Exception error)
        {
            AppLog.Write(error);
            MessageBox.Show(this, error.Message, App.Text("SaveFailed"), MessageBoxButton.OK, MessageBoxImage.Warning);

            return false;
        }

        _saveBehavior.Stop();
        _pendingBehavior = null;
        Boundary.SetResourceReference(ContentProperty, "BoundaryEdit");
        _overlay.RefreshBehavior(null);
        if (Settings.Default.RequiresReposition(previous))
            _overlay.Reposition();
        else if (Settings.Default.HideFullscreen != previous.HideFullscreen)
            _overlay.RefreshVisibility();

        return true;
    }

    /// <summary>
    /// 应用设置但不关闭窗口
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">路由事件参数</param>
    private void OnApply(object sender, RoutedEventArgs args) => Apply();

    /// <summary>
    /// 应用设置并关闭窗口
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">路由事件参数</param>
    private void OnSave(object sender, RoutedEventArgs args)
    {
        if (Apply())
            Close();
    }
}