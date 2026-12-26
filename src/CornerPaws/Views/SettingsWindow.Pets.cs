using CornerPaws.Properties;
using CornerPaws.ViewModels;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace CornerPaws.Views;

public partial class SettingsWindow
{
    private readonly DispatcherTimer _preview = new DispatcherTimer();

    private PetTile _hover;
    private Sprite _animation;
    private PetTile _drag;
    private Point _origin;
    private PetTile _selectedOnPress;

    /// <summary>
    /// 切换到宠物选择页
    /// </summary>
    internal void ShowPets() => Navigation.SelectedIndex = 1;

    private void OnFavorite(object sender, RoutedEventArgs args)
    {
        if (((MenuItem)sender).DataContext is PetTile tile)
        {
            StopPreview(this, null);
            _model.ToggleFavorite(tile);
        }
    }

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
            PetPackageService packages = new PetPackageService(PetLoader.LocalFolder, App.Catalog);
            packages.Delete(pet, saved.Save);
        }
        catch (Exception error) when (error is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException)
        {
            AppLog.Write(error);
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
        App.Catalog[pet.Id] = pet;
        if (PetManager.ReplaceActive(pet))
        {
            _overlay.Reposition();
            _overlay.RefreshBehavior(_pendingBehavior);
        }
        _model.Search = string.Empty;
        _model.FavoritesOnly = false;
        _model.SelectedOnly = false;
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
}