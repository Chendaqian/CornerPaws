using CornerPaws.Properties;
using CornerPaws.ViewModels;
using Microsoft.Win32;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace CornerPaws.Views;

public partial class PetEditorView : UserControl
{
    private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.0 / Settings.FramesPerSecond) };
    private PetEditorViewModel _draft;
    private int _action;
    private int _frame;
    private double _progress;
    private bool _playing = true;

    internal event Action<PetInfo> Saved;

    private PetPackageService Packages => new PetPackageService(PetLoader.LocalFolder, PetManager.PetInfo);

    public PetEditorView()
    {
        InitializeComponent();
        _timer.Tick += OnTick;
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                Picker.ItemsSource = PetManager.PetInfo.Values.OrderBy(pet => pet.Name).ToArray();
                foreach (EditorAnimation animation in _draft.Animations)
                    animation.Translate();
            }
            RefreshPreview();
        };
        SetDraft(new PetEditorViewModel());
    }

    private SettingsWindow Host => (SettingsWindow)Window.GetWindow(this);
    internal bool HasChanges => _draft.Dirty;

    internal bool IsEditing(PetInfo pet) => _draft.Original?.Id == pet.Id;

    internal void ClearDraft() => SetDraft(new PetEditorViewModel());

    internal void ConfirmDiscard(Action proceed)
    {
        if (HasChanges)
            Host.ShowPrompt("EditorTitle", App.Text("EditorDiscard"), "EditorDiscardAction", proceed);
        else
            proceed();
    }

    private void SetDraft(PetEditorViewModel draft)
    {
        _draft = draft;
        _action = 1;
        _frame = 0;
        _progress = 0;
        _playing = true;
        draft.Animations[_action].IsCurrent = true;
        foreach (EditorAnimation animation in draft.Animations)
            animation.PropertyChanged += OnDraftChanged;
        draft.PropertyChanged += OnDraftChanged;
        DataContext = draft;
        Folder.IsEnabled = draft.Original != null;
        Status.SetResourceReference(TextBlock.TextProperty, "EditorHint");
        RefreshPreview();
    }

    private void OnDraftChanged(object sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(EditorAnimation.IsCurrent) or nameof(EditorAnimation.Label))
            return;
        if (sender is EditorAnimation && args.PropertyName is "" or nameof(EditorAnimation.Count))
            _frame = 0;
        Status.SetResourceReference(TextBlock.TextProperty, "EditorHint");
        RefreshPreview();
    }

    private void TryOperation(Action operation)
    {
        try
        {
            operation();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException
            or ArgumentException or FormatException or OverflowException or NotSupportedException or InvalidCastException
            or InvalidOperationException or System.Runtime.InteropServices.ExternalException or Newtonsoft.Json.JsonException or Win32Exception)
        {
            Debug.WriteLine(error);
            string detail = error is InvalidDataException ? error.Message : App.Text("EditorProblem") + Environment.NewLine + error.Message;
            Host.ShowPrompt("EditorTitle", detail, "EditorOK");
        }
    }

    private void OnNew(object sender, RoutedEventArgs args) => ConfirmDiscard(ClearDraft);

    internal void OpenPet(PetInfo pet, bool copy, Action opened = null)
    {
        ConfirmDiscard(() => TryOperation(() =>
        {
            bool edit = !copy && Packages.CanEdit(pet);
            SetDraft(PetEditorViewModel.Open(pet, edit));
            if (!edit)
                Status.SetResourceReference(TextBlock.TextProperty, "EditorOnlyCopy");
            opened?.Invoke();
        }));
    }

    private void OnChoosePet(object sender, SelectionChangedEventArgs args)
    {
        if (Picker.SelectedItem is not PetInfo pet)
            return;

        Picker.SelectedIndex = -1;
        OpenPet(pet, false);
    }

    private void OnImport(object sender, RoutedEventArgs args)
    {
        OpenFileDialog dialog = new OpenFileDialog { Filter = "ZIP|*.zip" };
        if (dialog.ShowDialog(Host) == true)
            ConfirmDiscard(() => TryOperation(() => Complete(Packages.Import(dialog.FileName))));
    }

    private void OnExport(object sender, RoutedEventArgs args) => Export(_draft);

    internal void ExportPet(PetInfo pet) => TryOperation(() => Export(PetEditorViewModel.Open(pet, false)));

    private void Export(PetEditorViewModel draft)
    {
        TryOperation(() =>
        {
            string name = (string)draft.Metadata()["name"];
            SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "ZIP|*.zip",
                FileName = string.Concat(name.Split(Path.GetInvalidFileNameChars())) + ".zip"
            };
            if (dialog.ShowDialog(Window.GetWindow(this)) != true)
                return;

            Packages.Export(draft, dialog.FileName);
            Status.SetResourceReference(TextBlock.TextProperty, "EditorExported");
        });
    }

    private void OnFolder(object sender, RoutedEventArgs args)
    {
        TryOperation(() =>
        {
            if (!Packages.CanEdit(_draft.Original))
                throw new InvalidDataException(App.Text("EditorReadFailed"));

            using Process process = Process.Start(new ProcessStartInfo(_draft.Original.WorkshopFolder) { UseShellExecute = true });
        });
    }

    private void OnSavePet(object sender, RoutedEventArgs args) => TryOperation(() => Complete(Packages.Save(_draft)));

    private void OnSaveAs(object sender, RoutedEventArgs args) => TryOperation(() => Complete(Packages.Save(_draft, true)));

    private void Complete(PetInfo pet)
    {
        SetDraft(new PetEditorViewModel());
        Saved?.Invoke(pet);
    }

    private void OnLoadImage(object sender, RoutedEventArgs args)
    {
        SelectAction((FrameworkElement)sender);
        OpenFileDialog dialog = new OpenFileDialog
        {
            Multiselect = true,
            Filter = $"{App.Text("EditorFile")}|*.png;*.gif|PNG|*.png|GIF|*.gif"
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
            ImportImages(dialog.FileNames);
    }

    private void OnImageDrag(object sender, DragEventArgs args)
    {
        args.Effects = args.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        args.Handled = true;
    }

    private void OnDropImage(object sender, DragEventArgs args)
    {
        args.Handled = true;
        if (args.Data.GetData(DataFormats.FileDrop) is not string[] paths)
            return;

        SelectAction((FrameworkElement)sender);
        ImportImages(paths);
    }

    private void ImportImages(string[] paths)
    {
        TryOperation(() =>
        {
            if (!paths.All(path => Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase)) &&
                !(paths.Length == 1 && Path.GetExtension(paths[0]).Equals(".gif", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException(App.Text("EditorUnsupported"));

            (BitmapSource sheet, int count, double fps) = PetSpriteImporter.Read(paths);
            _playing = true;
            _draft.Animations[_action].Set(sheet, count, fps);
        });
    }

    private void OnClearImage(object sender, RoutedEventArgs args)
    {
        SelectAction((FrameworkElement)sender);
        _draft.Animations[_action].Set(null);
    }

    private void OnSelectAction(object sender, RoutedEventArgs args) => SelectAction((FrameworkElement)sender);

    private void SelectAction(FrameworkElement element)
    {
        if (element.DataContext is not EditorAnimation animation || animation.IsCurrent)
            return;

        _draft.Animations[_action].IsCurrent = false;
        _action = Array.IndexOf(_draft.Animations, animation);
        animation.IsCurrent = true;
        _playing = true;
        _frame = 0;
        _progress = 0;
        RefreshPreview();
    }

    private int FrameCount(EditorAnimation source) =>
        _action == 0 && !_draft.Animations[0].HasImage ? 1 : source.Length;

    private void OnTick(object sender, EventArgs args)
    {
        EditorAnimation source = _draft.Resolve(_action);
        _progress += source.Rate / Settings.FramesPerSecond;
        if (_progress < 1)
            return;

        _progress -= 1;
        _frame = (_frame + 1) % FrameCount(source);
        RefreshPreview();
    }

    private void OnFrame(object sender, RoutedEventArgs args)
    {
        EditorAnimation source = _draft.Resolve(_action);
        int count = FrameCount(source);
        if (sender == PlayFrame)
            _playing = !_playing;
        else
        {
            _playing = false;
            int offset = sender == PrevFrame || sender == LeftFrame ? -1 : 1;
            int next = (_frame + offset + count) % count;
            if (sender == LeftFrame || sender == RightFrame)
                source.Move(_frame, next);
            _frame = next;
        }
        RefreshPreview();
    }

    private void RefreshPreview()
    {
        EditorAnimation source = _draft.Resolve(_action);
        int count = source.HasImage && source.Valid ? FrameCount(source) : 0;
        bool animate = _playing && count > 1 && source.Rate > 0;
        _timer.IsEnabled = IsVisible && animate;
        PlayFrame.Content = animate ? "Ⅱ" : "▶";
        PlayFrame.IsEnabled = count > 1 && source.Rate > 0;
        PrevFrame.IsEnabled = NextFrame.IsEnabled = count > 1;
        LeftFrame.IsEnabled = count > 1 && _frame > 0 && _draft.Animations[_action].HasImage;
        RightFrame.IsEnabled = _frame + 1 < count && _draft.Animations[_action].HasImage;
        Placeholder.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (count == 0)
        {
            Preview.Source = null;
            FrameInfo.Text = string.Empty;
            Placeholder.SetResourceReference(TextBlock.TextProperty, source.HasImage ? "EditorInvalid" : "EditorPlaceholder");
            return;
        }

        _frame %= count;
        BitmapSource frame = source.Frame(_frame);
        double zoom = Math.Min(_draft.Scale * 2, Math.Min(210.0 / frame.PixelWidth, 90.0 / frame.PixelHeight));
        Preview.Width = frame.PixelWidth * zoom;
        Preview.Height = frame.PixelHeight * zoom;
        Preview.Source = frame;
        FrameInfo.Text = $"{frame.PixelWidth} × {frame.PixelHeight}     {_frame + 1} / {count}";
    }
}