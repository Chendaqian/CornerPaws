using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Navigation;

namespace CornerPaws.Views;

public partial class SettingsWindow
{
    private readonly CancellationTokenSource _closing = new CancellationTokenSource();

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
        catch (OperationCanceledException) when (_closing.IsCancellationRequested)
        {
            return;
        }
        catch (Exception error)
        {
            AppLog.Write(error);
            UpdateStatus.Text = App.Text("UpdateFailed");
        }
        finally
        {
            CheckUpdate.IsEnabled = true;
        }
    }
}