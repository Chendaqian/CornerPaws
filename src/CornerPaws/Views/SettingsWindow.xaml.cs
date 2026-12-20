using CornerPaws.Properties;
using CornerPaws.ViewModels;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Navigation;
using System.Windows.Threading;

namespace CornerPaws.Views;

/// <summary>
/// 设置窗口，管理显示器卡片、宠物选择、实时预览和更新检查
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _model;
    private readonly PetDesktop _overlay;
    private readonly DispatcherTimer _preview = new DispatcherTimer();
    private readonly DispatcherTimer _saveBehavior = new DispatcherTimer();
    private Settings _pendingBehavior;
    private readonly CancellationTokenSource _closing = new CancellationTokenSource();
    private PetTile _hover;
    private Sprite _animation;
    private PetTile _drag;
    private Point _origin;
    private PetTile _selectedOnPress;
    private Action _acceptDialog;
    private IInputElement _dialogFocus;

    /// <summary>
    /// 初始化视图模型、显示器卡片和各类计时器
    /// </summary>
    /// <param name="overlay">桌面宠物管理器</param>
    internal SettingsWindow(PetDesktop overlay)
    {
        _overlay = overlay;
        PetLoader.AddPetFolder(PetManager.PetInfo, PetLoader.LocalFolder);
        _model = new SettingsViewModel(PetManager.PetInfo.Values, PetManager.GetSelection());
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
    /// 根据当前显示器重建下拉选项和显示器卡片
    /// </summary>
    private void RefreshDisplays()
    {
        PetDisplay[] displays = _overlay.Displays;
        if (Array.TrueForAll(displays, display => _model.Draft.DisabledDisplays.Contains(display.Id)))
            _model.Draft.DisabledDisplays.Remove(DisplayLayout.Enabled(displays, _model.Draft)[0].Id);
        _model.UpdateDisplays(displays);
        DisplayMap.Children.Clear();
        System.Drawing.Rectangle bounds = displays[0].Bounds;
        foreach (PetDisplay display in displays)
            bounds = System.Drawing.Rectangle.Union(bounds, display.Bounds);

        double scale = Math.Min(510.0 / bounds.Width, 160.0 / bounds.Height);
        DisplayMap.Width = bounds.Width * scale;
        DisplayMap.Height = bounds.Height * scale;
        bool primaryOnly = _model.Draft.DisplayMode == "Primary";
        Assignments.Visibility = primaryOnly ? Visibility.Collapsed : Visibility.Visible;
        for (int index = 0; index < displays.Length; index++)
        {
            PetDisplay display = displays[index];
            System.Drawing.Rectangle rect = display.Bounds;
            string name = $"{App.Text("Display")} {index + 1}";
            if (display.Primary)
                name += $" · {App.Text("MainDisplay")}";
            string resolution = $"{rect.Width} × {rect.Height}";
            double height = Math.Max(18, (rect.Height * scale) - 4);
            ToggleButton card = new ToggleButton
            {
                Tag = display.Id,
                IsChecked = primaryOnly ? display.Primary : !_model.Draft.DisabledDisplays.Contains(display.Id),
                Content = height >= 46 ? $"{name}\n{resolution}" : name,
                ToolTip = $"{name} · {resolution}",
                Width = Math.Max(24, (rect.Width * scale) - 4),
                Height = height,
                Style = (Style)FindResource("DisplayCard")
            };
            card.Click += OnDisplayClick;
            Canvas.SetLeft(card, ((rect.Left - bounds.Left) * scale) + 2);
            Canvas.SetTop(card, ((rect.Top - bounds.Top) * scale) + 2);
            DisplayMap.Children.Add(card);
        }
    }

    /// <summary>
    /// 处理显示器卡片点击，更新禁用显示器集合
    /// </summary>
    /// <param name="sender">被点击的卡片</param>
    /// <param name="args">路由事件参数</param>
    private void OnDisplayClick(object sender, RoutedEventArgs args)
    {
        ToggleButton card = (ToggleButton)sender;
        string id = (string)card.Tag;
        Settings draft = _model.Draft;
        if (draft.DisplayMode == "Primary" && card.IsChecked != true)
        {
            card.IsChecked = true;
            _model.Message = App.Text("KeepDisplay");
            return;
        }
        if (draft.DisplayMode == "Primary")
        {
            foreach (PetDisplay display in _overlay.Displays)
            {
                if (display.Primary)
                    draft.DisabledDisplays.Remove(display.Id);
                else
                    draft.DisabledDisplays.Add(display.Id);
            }
        }
        if (card.IsChecked == true)
            draft.DisabledDisplays.Remove(id);
        else
            draft.DisabledDisplays.Add(id);

        bool empty = Array.TrueForAll(_overlay.Displays, display => draft.DisabledDisplays.Contains(display.Id));
        if (empty)
            draft.DisabledDisplays.Remove(id);
        else if (draft.DisplayMode == "Primary")
            ModeBox.SelectedValue = "Selected";

        RefreshDisplays();
        _model.Message = empty ? App.Text("KeepDisplay") : string.Empty;
    }

    /// <summary>
    /// 切换到宠物选择页
    /// </summary>
    internal void ShowPets() => Navigation.SelectedIndex = 1;

    private void OnEditPet(object sender, RoutedEventArgs args) => OpenEditor(sender, false);

    private void OnCopyPet(object sender, RoutedEventArgs args) => OpenEditor(sender, true);

    private void OpenEditor(object sender, bool copy)
    {
        if (((MenuItem)sender).DataContext is PetTile tile)
            Editor.OpenPet(tile.Pet, copy, () => EditorTab.IsSelected = true);
    }

    private void OnExportPet(object sender, RoutedEventArgs args)
    {
        if (((MenuItem)sender).DataContext is PetTile tile)
            Editor.ExportPet(tile.Pet);
    }

    private void OnDeletePet(object sender, RoutedEventArgs args)
    {
        if (((MenuItem)sender).DataContext is not PetTile tile || !tile.Local)
            return;

        string message = App.Text("EditorDeletePrompt").Replace("{0}", tile.Name);
        if (Editor.IsEditing(tile.Pet) && Editor.HasChanges)
            message += Environment.NewLine + App.Text("EditorDeleteDraft");
        ShowPrompt("EditorDelete", message, "EditorDeleteAction", () => DeletePet(tile.Pet));
    }

    private void DeletePet(PetInfo pet)
    {
        Settings saved = (_pendingBehavior ?? Settings.Default).Copy();
        saved.RemovePet(pet.Id);
        try
        {
            PetPackageService packages = new PetPackageService(PetLoader.LocalFolder, PetManager.PetInfo);
            packages.Delete(pet, saved.Save);
        }
        catch (Exception error) when (error is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException)
        {
            ShowPrompt("EditorDelete", App.Text("EditorDeleteFailed") + Environment.NewLine + error.Message, "EditorOK");
            return;
        }

        _saveBehavior.Stop();
        _pendingBehavior = null;
        StopPreview(this, null);
        if (Editor.IsEditing(pet))
            Editor.ClearDraft();
        _model.RemoveFromCatalog(pet);
        PetInfo[] selection = PetManager.GetSelection();
        int slot = Array.FindIndex(selection, item => item?.Id == pet.Id);
        if (slot >= 0)
        {
            selection[slot] = null;
            PetManager.ApplySelection(selection);
            _overlay.Reposition();
        }
        _overlay.RefreshBehavior(null);
    }

    private void OnPetSaved(PetInfo pet)
    {
        StopPreview(this, null);
        if (PetManager.UpdateCatalog(pet))
        {
            _overlay.Reposition();
            _overlay.RefreshBehavior(_pendingBehavior);
        }
        PetTile tile = _model.UpdateCatalog(pet);
        ShowPets();
        _model.Message = App.Text("EditorSaved");
        CatalogItems.UpdateLayout();
        if (CatalogItems.ItemContainerGenerator.ContainerFromItem(tile) is FrameworkElement card)
        {
            card.BringIntoView();
            DoubleAnimation highlight = new DoubleAnimation(0.35, 1, TimeSpan.FromMilliseconds(420))
            {
                AutoReverse = true,
                RepeatBehavior = new RepeatBehavior(2),
                FillBehavior = FillBehavior.Stop
            };
            card.BeginAnimation(OpacityProperty, highlight);
        }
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
    /// 记录行为草稿并延迟保存，同时实时预览
    /// </summary>
    /// <param name="change">对设置草稿执行的修改</param>
    private void OnBehaviorChanged(Action<Settings> change)
    {
        _pendingBehavior ??= Settings.Default.Copy();
        change(_pendingBehavior);
        if (!_pendingBehavior.BoundaryEnabled)
        {
            PetManager.BordersVisible = false;
            Boundary.SetResourceReference(ContentProperty, "BoundaryEdit");
        }
        _overlay.RefreshBehavior(_pendingBehavior);
        _saveBehavior.Stop();
        _saveBehavior.Start();
    }

    /// <summary>
    /// 保存待写入的行为草稿，失败时显示提示
    /// </summary>
    /// <returns>保存成功时返回 true</returns>
    private bool SaveBehavior()
    {
        _saveBehavior.Stop();
        if (_pendingBehavior == null)
            return true;

        try
        {
            _pendingBehavior.Save();
        }
        catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException)
        {
            _model.Message = App.Text("SaveFailed");

            return false;
        }

        _pendingBehavior = null;
        _overlay.RefreshBehavior(null);

        return true;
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
        try
        {
            _model.Apply();
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, App.Text("SaveFailed"), MessageBoxButton.OK, MessageBoxImage.Warning);

            return false;
        }

        _saveBehavior.Stop();
        _pendingBehavior = null;
        Boundary.SetResourceReference(ContentProperty, "BoundaryEdit");
        _overlay.Reposition();
        _overlay.RefreshBehavior(null);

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

    /// <summary>
    /// 切换活动边界的把手显示
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">路由事件参数</param>
    private void OnBoundary(object sender, RoutedEventArgs args)
    {
        _model.Message = string.Empty;
        PetManager.BordersVisible = !PetManager.BordersVisible;
        Boundary.SetResourceReference(ContentProperty, PetManager.BordersVisible ? "BoundaryDone" : "BoundaryEdit");
        _overlay.RefreshVisibility();
    }

    /// <summary>
    /// 开始宠物卡片的悬浮预览
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">鼠标事件参数</param>
    private void OnPreview(object sender, MouseEventArgs args)
    {
        StopPreview(sender, args);
        if (((Button)sender).DataContext is not PetTile tile || tile.Pet == null)
            return;

        _hover = tile;
        _animation = PetLoader.CreatePreview(tile.Pet, tile.Icon);
        _preview.Start();
    }

    /// <summary>
    /// 停止悬浮预览并恢复图标
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">路由事件参数</param>
    private void StopPreview(object sender, RoutedEventArgs args)
    {
        _preview.Stop();
        _hover?.Preview(null);
        _hover = null;
        _animation = null;
    }

    /// <summary>
    /// 把卡片对应的宠物放入槽位
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">路由事件参数</param>
    private void OnPick(object sender, RoutedEventArgs args)
    {
        PetTile tile = (PetTile)((Button)sender).DataContext;
        _model.Select(tile.Pet);
    }

    /// <summary>
    /// 恢复卡片对应宠物的默认大小
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">路由事件参数</param>
    private void OnDefaultSize(object sender, RoutedEventArgs args)
    {
        PetTile tile = (PetTile)((Button)sender).DataContext;
        tile.UseDefaultSize();
    }

    /// <summary>
    /// 从槽位移除卡片对应的宠物
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">路由事件参数</param>
    private void OnClear(object sender, RoutedEventArgs args)
    {
        StopPreview(sender, args);
        PetTile tile = (PetTile)((Button)sender).DataContext;
        if (tile.HasPet)
            _model.Remove(tile.Pet);
    }

    /// <summary>
    /// 记录拖拽起点，并处理双击移除
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">鼠标事件参数</param>
    private void OnDragStart(object sender, MouseButtonEventArgs args)
    {
        _origin = args.GetPosition(this);
        PetTile tile = (PetTile)((Button)sender).DataContext;
        // 第一次按下时已经选中，双击才移除，避免刚添加就被第二次点击撤销
        if (args.ClickCount == 2 && tile == _selectedOnPress && tile.Selected)
        {
            _model.Remove(tile.Pet);
            args.Handled = true;
        }
        _selectedOnPress = tile.Selected ? tile : null;
    }

    /// <summary>
    /// 达到拖拽阈值后开始拖放
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">鼠标事件参数</param>
    private void OnDrag(object sender, MouseEventArgs args)
    {
        Button button = (Button)sender;
        if (!button.IsMouseCaptured || args.LeftButton != MouseButtonState.Pressed ||
            button.DataContext is not PetTile tile || !tile.HasPet || tile.Selected)
            return;

        Vector delta = args.GetPosition(this) - _origin;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        button.ReleaseMouseCapture();
        StopPreview(sender, args);
        _drag = tile;
        try
        {
            DragDropEffects effect = _model.Slots.Contains(tile) ? DragDropEffects.Move : DragDropEffects.Copy;
            DragDrop.DoDragDrop(button, tile.Name, effect);
        }
        finally
        {
            _drag = null;
        }
    }

    /// <summary>
    /// 把拖拽的宠物放到目标槽位
    /// </summary>
    /// <param name="sender">目标卡片</param>
    /// <param name="args">拖放事件参数</param>
    private void OnDrop(object sender, DragEventArgs args)
    {
        if (_drag == null)
            return;

        StopPreview(sender, args);
        int destination = _model.Slots.IndexOf((PetTile)((Button)sender).DataContext);
        _model.Drop(_drag, destination);
        args.Handled = true;
    }

    /// <summary>
    /// 打开界面中的网页链接
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">导航事件参数</param>
    private void OnNavigate(object sender, RequestNavigateEventArgs args)
    {
        OpenLink(args.Uri.AbsoluteUri);
        args.Handled = true;
    }

    /// <summary>
    /// 用默认浏览器打开指定地址，失败时提示
    /// </summary>
    /// <param name="url">要打开的地址</param>
    private void OpenLink(string url)
    {
        try
        {
            using Process browser = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            MessageBox.Show(this, App.Text("OpenFailed") + Environment.NewLine + url, Title,
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>
    /// 检查最新发布版本并提示是否打开下载页
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">路由事件参数</param>
    private async void OnCheckUpdate(object sender, RoutedEventArgs args)
    {
        CheckUpdate.IsEnabled = false;
        UpdateStatus.Text = App.Text("Checking");
        try
        {
            Version latest = await ReleaseCheck.GetLatestVersionAsync(_closing.Token);
            if (!IsVisible)
                return;
            if (latest == null)
                UpdateStatus.Text = App.Text("NoRelease");
            else if (latest <= ReleaseCheck.CurrentVersion)
                UpdateStatus.Text = App.Text("UpToDate");
            else
            {
                UpdateStatus.Text = $"{App.Text("NewRelease")} v{latest}";
                if (MessageBox.Show(this, UpdateStatus.Text + Environment.NewLine + App.Text("OpenRelease"),
                    App.Text("CheckUpdates"), MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
                    OpenLink(ReleaseCheck.ReleasesUrl + "/latest");
            }
        }
        catch (Exception)
        {
            UpdateStatus.Text = App.Text("UpdateFailed");
        }
        finally
        {
            CheckUpdate.IsEnabled = true;
        }
    }
}