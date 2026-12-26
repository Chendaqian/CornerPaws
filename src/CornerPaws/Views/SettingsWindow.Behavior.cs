using CornerPaws.Properties;
using CornerPaws.ViewModels;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace CornerPaws.Views;

public partial class SettingsWindow
{
    private readonly DispatcherTimer _saveBehavior = new DispatcherTimer();
    private Settings _pendingBehavior;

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
            AppLog.Write(error);
            _model.Message = App.Text("SaveFailed");

            return false;
        }

        _pendingBehavior = null;
        _overlay.RefreshBehavior(null);

        return true;
    }

    /// <summary>
    /// 让交互模式下拉列表右对齐展开，避免较长说明超出窗口右侧
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">路由事件参数</param>
    private void OnInteractionLoaded(object sender, RoutedEventArgs args)
    {
        InteractionBox.ApplyTemplate();
        if (InteractionBox.Template.FindName("PART_Popup", InteractionBox) is not Popup popup)
            return;

        popup.Placement = PlacementMode.Custom;
        popup.CustomPopupPlacementCallback = AlignInteractionPopup;
    }

    /// <summary>
    /// 计算交互模式下拉列表的右对齐位置
    /// </summary>
    /// <param name="popupSize">下拉列表尺寸</param>
    /// <param name="targetSize">下拉框尺寸</param>
    /// <param name="offset">附加偏移</param>
    /// <returns>首选在下方右对齐，空间不足时在上方右对齐</returns>
    internal static CustomPopupPlacement[] AlignInteractionPopup(Size popupSize, Size targetSize, Point offset)
    {
        double left = targetSize.Width - popupSize.Width;

        return
        [
            new CustomPopupPlacement(new Point(left, targetSize.Height), PopupPrimaryAxis.Horizontal),
            new CustomPopupPlacement(new Point(left, -popupSize.Height), PopupPrimaryAxis.Horizontal)
        ];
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
    /// 恢复卡片对应宠物的默认大小
    /// </summary>
    /// <param name="sender">事件源</param>
    /// <param name="args">路由事件参数</param>
    private void OnDefaultSize(object sender, RoutedEventArgs args)
    {
        PetTile tile = (PetTile)((Button)sender).DataContext;
        tile.UseDefaultSize();
    }
}