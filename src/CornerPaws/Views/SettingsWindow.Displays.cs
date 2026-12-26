using CornerPaws.Properties;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace CornerPaws.Views;

public partial class SettingsWindow
{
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
}