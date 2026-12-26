using CornerPaws.Properties;
using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace CornerPaws.Core.Helpers;

internal static class AppLog
{
    internal static void Write(Exception error)
    {
        Debug.WriteLine(error);
        if (System.Windows.Application.Current is not App)
            return;

        try
        {
            Directory.CreateDirectory(Settings.DataFolder);
            string path = Path.Combine(Settings.DataFolder, "errors.log");
            if (File.Exists(path) && new FileInfo(path).Length >= 1024 * 1024)
                File.Move(path, path + ".old", true);
            File.AppendAllText(path, $"{DateTimeOffset.Now:O} {error}{Environment.NewLine}", Encoding.UTF8);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine(failure);
        }
    }
}