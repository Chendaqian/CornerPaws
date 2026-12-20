using CornerPaws.Properties;
using CornerPaws.ViewModels;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows.Media.Imaging;

namespace CornerPaws.Core.Services;

internal sealed class PetPackageService
{
    private const int MaxMetadataBytes = 256 * 1024;
    private static readonly string[] Files = ["data.json", "icon.png", "idle.png", "walk.png", "run.png", "pet.png", "drag.png", "fall.png"];
    private readonly string _root;
    private readonly Dictionary<long, PetInfo> _catalog;

    internal PetPackageService(string root, Dictionary<long, PetInfo> catalog)
    {
        _root = Path.GetFullPath(root);
        _catalog = catalog;
    }

    internal bool CanEdit(PetInfo pet)
    {
        return pet?.WorkshopFolder != null && pet.Id > 0 &&
            string.Equals(Path.GetFullPath(pet.WorkshopFolder), Path.Combine(_root, pet.Id.ToString()), StringComparison.OrdinalIgnoreCase)
            && !File.GetAttributes(pet.WorkshopFolder).HasFlag(FileAttributes.ReparsePoint);
    }

    internal static JObject ReadMetadata(string folder)
    {
        string path = Path.Combine(folder, "data.json");
        if (new FileInfo(path).Length > MaxMetadataBytes)
            throw new InvalidDataException(App.Text("EditorReadFailed"));

        return JObject.Parse(File.ReadAllText(path, Encoding.UTF8));
    }

    private static void WriteDraft(PetEditorViewModel draft, string folder, long id)
    {
        JObject data = draft.Metadata();
        if (data.ContainsKey("id"))
            data["id"] = id;
        for (int index = 0; index < draft.Animations.Length; index++)
        {
            EditorAnimation action = draft.Animations[index];
            string key = action.Action;
            if (!action.HasImage && index >= 5)
            {
                data.Remove(key + "Length");
                data.Remove(key + "Speed");
                continue;
            }

            EditorAnimation source = draft.Resolve(index);
            bool first = index == 0 && !action.HasImage;
            data[key + "Length"] = first ? 1 : source.Length;
            data[key + "Speed"] = first ? 0 : source.Rate / Settings.FramesPerSecond;
            using FileStream stream = File.Create(Path.Combine(folder, key + ".png"));
            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(first ? source.Frame(0) : source.Sheet));
            encoder.Save(stream);
        }
        File.WriteAllText(Path.Combine(folder, "data.json"), data.ToString(Formatting.Indented), Encoding.UTF8);
    }

    private static PetInfo Validate(string folder, long id)
    {
        JObject metadata = ReadMetadata(folder);
        PetInfo pet = PetLoader.LoadPetFolder(folder, id, null);
        if (pet == null)
            throw new InvalidDataException(App.Text("EditorReadFailed"));
        foreach (string file in Files.Skip(1))
        {
            string action = Path.GetFileNameWithoutExtension(file);
            bool present = File.Exists(Path.Combine(folder, file));
            int count = (int?)metadata[action + "Length"] ?? (action == "icon" ? 1 : 0);
            if (!present && count == 0)
                continue;
            if (!present || PetLoader.TryLoadSheet(folder, action, count) == null ||
                (action == "drag" && pet.DragAnimation.Length == 0) || (action == "fall" && pet.FallAnimation.Length == 0))
                throw new InvalidDataException(App.Text("EditorReadFailed"));
        }

        return pet;
    }

    internal PetInfo Save(PetEditorViewModel draft, bool saveAs = false)
    {
        PetInfo original = saveAs ? null : draft.Original;
        if (original != null && (!CanEdit(original) || !_catalog.TryGetValue(original.Id, out PetInfo current) || current != original))
            throw new InvalidDataException(App.Text("EditorReadFailed"));

        return Install(original, (folder, id) => WriteDraft(draft, folder, id));
    }

    private PetInfo Install(PetInfo original, Action<string, long> write)
    {
        Directory.CreateDirectory(_root);
        string staging = Path.Combine(_root, $".draft-{Guid.NewGuid():N}");
        long id = original?.Id ?? Random.Shared.NextInt64(2000000000000L, 9000000000000000L);
        while (original == null && (_catalog.ContainsKey(id) || Directory.Exists(Path.Combine(_root, id.ToString()))))
            id++;
        string target = Path.Combine(_root, id.ToString());
        Directory.CreateDirectory(staging);
        try
        {
            write(staging, id);
            PetInfo pet = Validate(staging, id);
            if (original == null)
                Directory.Move(staging, target);
            else
                ReplaceFiles(staging, target);
            pet.WorkshopFolder = target;
            pet.WorkshopMotionFolder = target;

            return pet;
        }
        finally
        {
            if (Directory.Exists(staging))
                Directory.Delete(staging, true);
        }
    }

    internal void Delete(PetInfo pet, Action saveSettings)
    {
        if (!CanEdit(pet) || !_catalog.TryGetValue(pet.Id, out PetInfo current) || current != pet ||
            File.GetAttributes(_root).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException(App.Text("EditorReadFailed"));

        string target = pet.WorkshopFolder;
        ReplaceFiles(null, target, saveSettings);
        _catalog.Remove(pet.Id);
        CleanUp(target, false);
    }

    private static void ReplaceFiles(string staging, string target, Action saveSettings = null)
    {
        string backup = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(target), $".backup-{Guid.NewGuid():N}")).FullName;
        List<string> installed = new List<string>(Files.Length);
        try
        {
            foreach (string file in Files)
            {
                string old = Path.Combine(target, file);
                if (File.Exists(old))
                    File.Move(old, Path.Combine(backup, file));
            }
            string[] newFiles = staging == null
                ? Array.Empty<string>()
                : Directory.GetFiles(staging);
            foreach (string path in newFiles)
            {
                string destination = Path.Combine(target, Path.GetFileName(path));
                File.Move(path, destination);
                installed.Add(destination);
            }
            saveSettings?.Invoke();
        }
        catch
        {
            foreach (string path in installed)
                File.Delete(path);
            foreach (string path in Directory.GetFiles(backup))
                File.Move(path, Path.Combine(target, Path.GetFileName(path)));
            Directory.Delete(backup);
            throw;
        }
        CleanUp(backup, true);
    }

    private static void CleanUp(string folder, bool backup)
    {
        try
        {
            if (backup || !Directory.EnumerateFileSystemEntries(folder).Any())
                Directory.Delete(folder, backup);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine(error); // 已提交的变更不受清理失败影响
        }
    }

    internal void Export(PetEditorViewModel draft, string destination)
    {
        string temp = destination + $".{Guid.NewGuid():N}.tmp";
        string folder = Directory.CreateTempSubdirectory("CornerPaws-").FullName;
        try
        {
            WriteDraft(draft, folder, 0);
            Validate(folder, 0);
            using (ZipArchive archive = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                foreach (string path in Directory.GetFiles(folder))
                    archive.CreateEntryFromFile(path, Path.GetFileName(path));
            }
            File.Move(temp, destination, true);
        }
        finally
        {
            File.Delete(temp);
            Directory.Delete(folder, true);
        }
    }

    internal PetInfo Import(string path)
    {
        if (new FileInfo(path).Length > 64 * 1024 * 1024)
            throw new InvalidDataException(App.Text("EditorZipError"));

        return Install(null, (folder, id) =>
        {
            using ZipArchive archive = ZipFile.OpenRead(path);
            HashSet<string> found = new HashSet<string>(StringComparer.Ordinal);
            byte[] buffer = new byte[81920];
            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                string name = entry.FullName;
                int limit = name == "data.json" ? MaxMetadataBytes : PetSpriteImporter.MaxBytes;
                if (!Files.Contains(name, StringComparer.Ordinal) || !found.Add(name) || entry.Length > limit)
                    throw new InvalidDataException(App.Text("EditorZipError"));

                using Stream input = entry.Open();
                using FileStream output = File.Create(Path.Combine(folder, name));
                int read;
                while ((read = input.Read(buffer)) > 0)
                {
                    if (output.Length + read > limit)
                        throw new InvalidDataException(App.Text("EditorZipError"));
                    output.Write(buffer, 0, read);
                }
            }
            if (!found.Contains("data.json"))
                throw new InvalidDataException(App.Text("EditorZipError"));
            JObject metadata = ReadMetadata(folder);
            if (metadata.ContainsKey("id"))
            {
                metadata["id"] = id;
                File.WriteAllText(Path.Combine(folder, "data.json"), metadata.ToString(Formatting.Indented), Encoding.UTF8);
            }
        });
    }
}