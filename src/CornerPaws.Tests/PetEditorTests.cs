using CornerPaws.Core.Helpers;
using CornerPaws.Core.Models;
using CornerPaws.Core.Services;
using CornerPaws.ViewModels;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;

namespace CornerPaws.Tests;

public sealed class PetEditorTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("CornerPaws-Tests-").FullName;
    private readonly Dictionary<long, PetInfo> _catalog = new Dictionary<long, PetInfo>();
    private PetPackageService Packages => new PetPackageService(_root, _catalog);

    public void Dispose() => Directory.Delete(_root, true);

    private static BitmapSource Image(int color, int width = 2)
    {
        BitmapSource image = BitmapSource.Create(width, 2, 96, 96, PixelFormats.Bgra32, null,
            Enumerable.Range(0, width * 2).Select(index => index == 0 ? color : 0).ToArray(), width * 4);
        image.Freeze();

        return image;
    }

    private static PetEditorViewModel CreateDraft()
    {
        PetEditorViewModel draft = new PetEditorViewModel { Name = "云朵", Description = "A cloud", Speed = 6, Scale = 0.75 };
        draft.Animations[1].Set(Image(-1));

        return draft;
    }

    [Fact]
    public void DeleteRemovesLocalPetAndItsSettingsWithoutMovingOtherSlots()
    {
        PetInfo pet = Packages.Save(CreateDraft());
        _catalog.Add(pet.Id, pet);
        PetInfo other = new PetInfo { Id = 1 };
        SettingsViewModel model = new SettingsViewModel([pet, other], [pet, other]);
        model.Draft.Pets = [pet.Id, other.Id];
        model.Draft.PetSpeeds[pet.Id] = 3;
        model.Draft.PetDisplays[pet.Id] = "screen";
        model.Draft.PetScales[pet.Id] = 2;
        model.Draft.PetSpeeds[other.Id] = 8;
        Packages.Delete(pet, () => { });
        model.RemoveFromCatalog(pet);

        Assert.Empty(_catalog);
        Assert.False(Directory.Exists(pet.WorkshopFolder));
        Assert.Null(model.Slots[0].Pet);
        Assert.Same(other, model.Slots[1].Pet);
        Assert.Same(other, Assert.Single(model.Catalog).Pet);
        Assert.Equal(new long[] { -1, 1 }, model.Draft.Pets);
        Assert.False(model.Draft.PetSpeeds.ContainsKey(pet.Id));
        Assert.False(model.Draft.PetDisplays.ContainsKey(pet.Id));
        Assert.False(model.Draft.PetScales.ContainsKey(pet.Id));
        Assert.Equal(8, model.Draft.PetSpeeds[other.Id]);
    }

    [Fact]
    public void DeleteRollsBackOnSettingsFailureAndLeavesUnrelatedFilesAlone()
    {
        PetInfo pet = Packages.Save(CreateDraft());
        _catalog.Add(pet.Id, pet);
        string note = Path.Combine(pet.WorkshopFolder, "notes.txt");
        File.WriteAllText(note, "keep", Encoding.UTF8);
        Assert.Throws<IOException>(() => Packages.Delete(pet, () => throw new IOException()));
        Assert.Same(pet, _catalog[pet.Id]);
        Assert.NotNull(PetEditorViewModel.Open(pet, true).Animations[1].Sheet);
        Assert.Equal("云朵", (string)PetPackageService.ReadMetadata(pet.WorkshopFolder)["name"]);

        Packages.Delete(pet, () => { });
        Assert.Equal("keep", File.ReadAllText(note, Encoding.UTF8));
        Assert.Single(Directory.GetFiles(pet.WorkshopFolder));
    }

    [Fact]
    public void DeleteRejectsOutsidePathsAndStaleEntries()
    {
        PetInfo pet = Packages.Save(CreateDraft());
        _catalog.Add(pet.Id, new PetInfo { Id = pet.Id, WorkshopFolder = _root });
        Assert.Throws<InvalidDataException>(() => Packages.Delete(_catalog[pet.Id], () => { }));
        Assert.Throws<InvalidDataException>(() => Packages.Delete(pet, () => { }));
        Assert.Throws<InvalidDataException>(() => Packages.Delete(new PetInfo { Id = 0 }, () => { }));
        Assert.True(File.Exists(Path.Combine(pet.WorkshopFolder, "data.json")));
    }

    [Fact]
    public void LanguageSwitchKeepsBothTranslationsThroughZipRoundTrip()
    {
        PetEditorViewModel draft = CreateDraft();
        draft.Language = "zh-CN";
        draft.Name = "云朵";
        draft.Description = "飘过窗边";
        draft.Language = "en-US";
        draft.Name = "Cloud";
        draft.Description = "Drifts past the window";
        draft.Language = "zh-CN";
        Assert.Equal("云朵", draft.Name);
        Assert.Equal("飘过窗边", draft.Description);

        string path = Path.Combine(_root, "cloud.zip");
        Packages.Export(draft, path);
        PetInfo pet = Packages.Import(path);
        PetEditorViewModel reopened = PetEditorViewModel.Open(pet, true);
        reopened.Language = "en-US";
        Assert.Equal("Cloud", reopened.Name);
        Assert.Equal("Drifts past the window", reopened.Description);
        reopened.Language = "zh-CN";
        Assert.Equal("云朵", reopened.Name);
        Assert.False(reopened.Dirty);
    }

    [Fact]
    public void LegacyTextCanGainATranslationAndKeepOtherLanguages()
    {
        PetInfo pet = Packages.Save(CreateDraft());
        _catalog.Add(pet.Id, pet);
        string path = Path.Combine(pet.WorkshopFolder, "data.json");
        JObject metadata = PetPackageService.ReadMetadata(pet.WorkshopFolder);
        metadata.Remove("i18n");
        File.WriteAllText(path, metadata.ToString(), Encoding.UTF8);
        PetInfo legacy = PetLoader.LoadPetFolder(pet.WorkshopFolder, pet.Id, null);
        legacy.I18Ns = [.. legacy.I18Ns, new I18n { Name = "ja-JP", Info = new Info { Name = "雲" } }];
        _catalog[pet.Id] = legacy;

        PetEditorViewModel reopened = PetEditorViewModel.Open(legacy, true);
        reopened.Language = "en-US";
        Assert.Equal("云朵", reopened.Name);
        reopened.Language = "zh-CN";
        Assert.Equal(string.Empty, reopened.Name);
        reopened.Name = "小云";
        reopened.Description = "一片云";
        PetInfo saved = Packages.Save(reopened);
        Assert.Equal("云朵", saved.I18Ns.Single(item => item.Name == "en-US").Info.Name);
        Assert.Equal("小云", saved.I18Ns.Single(item => item.Name == "zh-CN").Info.Name);
        Assert.Equal("雲", saved.I18Ns.Single(item => item.Name == "ja-JP").Info.Name);
    }

    [Fact]
    public void OneLanguageIsEnoughEvenWhenAnotherLanguageIsSelected()
    {
        PetEditorViewModel draft = new PetEditorViewModel { Language = "zh-CN", Name = "云朵" };
        draft.Animations[1].Set(Image(-1));
        draft.Language = "en-US";

        PetInfo pet = Packages.Save(draft);
        Assert.Equal("zh-CN", Assert.Single(pet.I18Ns).Name);
        Assert.Equal("云朵", pet.Name);
    }

    private string SaveImage(string file, int color, int width = 2)
    {
        string path = Path.Combine(_root, file);
        using FileStream stream = File.Create(path);
        PngBitmapEncoder encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(Image(color, width)));
        encoder.Save(stream);

        return path;
    }

    private static int[] Pixels(BitmapSource image)
    {
        int[] data = new int[image.PixelWidth * image.PixelHeight];
        image.CopyPixels(data, image.PixelWidth * 4, 0);

        return data;
    }

    [Fact]
    public void PngSequenceSortsNaturallyAndCanBeReorderedAndResliced()
    {
        string last = SaveImage("frame10.png", -10);
        string first = SaveImage("frame2.png", -2);
        (BitmapSource sheet, int count, double fps) = PetSpriteImporter.Read([last, first]);
        Assert.Equal(2, count);
        EditorAnimation animation = new EditorAnimation("walk");
        animation.Set(sheet, count, fps);
        Assert.Equal(new[] { -2, 0, 0, 0 }, Pixels(animation.Frame(0)));
        animation.Move(0, 1);
        Assert.Equal(-10, Pixels(animation.Frame(0))[0]);
        Assert.Equal(-2, Pixels(animation.Frame(1))[0]);
        animation.Count = "3";
        Assert.False(animation.Valid);
        animation.Count = "1";
        Assert.True(animation.Valid);
        Assert.Equal(4, animation.Frame(0).PixelWidth);
        animation.Fps = "31";
        Assert.False(animation.Valid);
        Assert.Throws<InvalidDataException>(() => PetSpriteImporter.Read([last, SaveImage("bad.png", -1, 3)]));
        Assert.Equal(4, PetSpriteImporter.Read([SaveImage("strip.png", -1, 1024)]).Count);
        File.Delete(last);
        File.Delete(first);
    }

    [Fact]
    public void GifComposesPartialFramesAndPreservesTransparencyAndTiming()
    {
        string path = Path.Combine(_root, "test.gif");
        File.WriteAllBytes(path, Convert.FromHexString(
            "47494638396102000100800000000000FFFFFF" +
            "21F904050A0000002C00000000010001000002024C0100" +
            "21F904050A0000002C01000000010001000002024C01003B"));
        (BitmapSource sheet, int count, double fps) = PetSpriteImporter.Read([path]);
        Assert.Equal(2, count);
        Assert.Equal(10, fps);
        Assert.Equal(new[] { -1, 0, -1, -1 }, Pixels(sheet));
    }

    [Fact]
    public void UnevenGifDelaysUseRepeatedFrames()
    {
        string path = Path.Combine(_root, "pauses.gif");
        File.WriteAllBytes(path, Convert.FromHexString(
            "47494638396102000100800000000000FFFFFF" +
            "21F904090A0000002C00000000010001000002024C0100" +
            "21F90405140000002C01000000010001000002024C01003B"));
        (BitmapSource sheet, int count, double fps) = PetSpriteImporter.Read([path]);
        Assert.Equal(3, count);
        Assert.Equal(10, fps);
        Assert.Equal(new[] { -1, 0, 0, -1, 0, -1 }, Pixels(sheet));
    }

    [Fact]
    public void SingleImageCreatesPlayablePetWithAutomaticFallbacks()
    {
        PetEditorViewModel draft = CreateDraft();
        PetInfo pet = Packages.Save(draft);
        Assert.True(Packages.CanEdit(pet));
        Assert.Equal(6, PetLoader.DefaultSpeed(pet));
        Assert.Equal(0.75f, pet.Scale);
        Assert.Equal("云朵", pet.Name);
        Assert.NotNull(PetLoader.CreatePet(pet).GetCurrentImage());
        Assert.Equal(6, Directory.GetFiles(pet.WorkshopFolder).Length);
        PetEditorViewModel reopened = PetEditorViewModel.Open(pet, true);
        Assert.False(reopened.Dirty);
        Assert.False(reopened.Animations[0].HasImage);
        Assert.Same(reopened.Animations[1], reopened.Resolve(3));
        reopened.Animations[2].Set(Image(-2));
        Assert.Same(reopened.Animations[2], reopened.Resolve(3));
        Assert.True(reopened.Dirty);
    }

    [Fact]
    public void AllBundledPetsCanBeCopiedWithoutEditingTheirSources()
    {
        Dictionary<long, PetInfo> catalog = PetLoader.LoadPetCatalog();
        Assert.Equal(125, catalog.Count);
        foreach (PetInfo original in catalog.Values)
        {
            Assert.False(Packages.CanEdit(original));
            PetEditorViewModel draft = PetEditorViewModel.Open(original, false);
            PetInfo copy = Packages.Save(draft);
            Assert.NotEqual(original.Id, copy.Id);
            Assert.Equal(original.Name, copy.Name);
            Assert.Equal(original.I18Ns.Length, copy.I18Ns.Length);
            Assert.Equal(original.WalkLength, copy.WalkLength);
            Assert.Equal(original.DragAnimation.Length, copy.DragAnimation.Length);
            Assert.Equal(original.FallAnimation.Length, copy.FallAnimation.Length);
            Assert.NotNull(PetLoader.CreatePet(copy).GetCurrentImage());
        }
    }

    [Fact]
    public void EditingKeepsIdExtensionsAndSelectionWithoutResettingSettingsDraft()
    {
        PetInfo pet = Packages.Save(CreateDraft());
        _catalog.Add(pet.Id, pet);
        SettingsViewModel settings = new SettingsViewModel([pet], [null, pet]);
        settings.Draft.PetSpeeds[pet.Id] = 9;
        string path = Path.Combine(pet.WorkshopFolder, "data.json");
        JObject data = PetPackageService.ReadMetadata(pet.WorkshopFolder);
        data["author"] = "artist";
        File.WriteAllText(path, data.ToString(), Encoding.UTF8);
        PetEditorViewModel draft = PetEditorViewModel.Open(pet, true);
        draft.Name = "新名字";
        PetInfo edited = Packages.Save(draft);
        Assert.Equal(pet.Id, edited.Id);
        Assert.Equal("artist", (string)PetPackageService.ReadMetadata(pet.WorkshopFolder)["author"]);
        Assert.Equal("新名字", edited.Name);
        Assert.True(settings.UpdateCatalog(edited).Selected);
        Assert.Same(edited, settings.Slots[1].Pet);
        Assert.Equal(9, settings.Draft.PetSpeeds[edited.Id]);
        PetInfo another = Packages.Save(draft, true);
        Assert.NotEqual(pet.Id, another.Id);
        Assert.False(settings.UpdateCatalog(another).Selected);
        Assert.Null(settings.Slots[0].Pet);
        Assert.Equal(2, settings.Catalog.Length);
    }

    [Fact]
    public void FailedEditsLeaveOriginalPackageIntact()
    {
        PetInfo pet = Packages.Save(CreateDraft());
        _catalog.Add(pet.Id, pet);
        PetEditorViewModel draft = PetEditorViewModel.Open(pet, true);
        draft.Animations[1].Count = "3";
        Assert.Throws<InvalidDataException>(() => Packages.Save(draft));
        draft.Animations[1].Set(null);
        Assert.Throws<InvalidDataException>(() => Packages.Save(draft));
        draft.Animations[1].Set(Image(-2));
        draft.Name = "Changed";
        draft.Animations[5].Set(Image(-3));
        Directory.CreateDirectory(Path.Combine(pet.WorkshopFolder, "drag.png"));
        Assert.ThrowsAny<IOException>(() => Packages.Save(draft));
        Assert.Equal("云朵", (string)PetPackageService.ReadMetadata(pet.WorkshopFolder)["name"]);
        Assert.NotNull(PetLoader.CreatePet(pet).GetCurrentImage());
        Assert.Single(Directory.GetDirectories(_root));
    }

    [Fact]
    public void ZipRoundTripCreatesNewPetAndKeepsAllSevenAnimations()
    {
        PetEditorViewModel draft = CreateDraft();
        foreach (EditorAnimation action in draft.Animations)
            action.Set(PetSpriteImporter.Join([Image(-2), Image(-3)]), 2, 12);
        string path = Path.Combine(_root, "pet.zip");
        Packages.Export(draft, path);
        PetInfo first = Packages.Import(path);
        PetInfo second = Packages.Import(path);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(first.Name, second.Name);
        PetEditorViewModel opened = PetEditorViewModel.Open(second, true);
        foreach (EditorAnimation animation in opened.Animations)
        {
            Assert.Equal(2, animation.Length);
            Assert.Equal(12, animation.Rate);
            Assert.Equal(-3, Pixels(animation.Frame(1))[0]);
        }
    }

    [Fact]
    public void InvalidImagesAndOversizedEntriesCannotReplaceExistingPet()
    {
        PetInfo original = Packages.Save(CreateDraft());
        _catalog.Add(original.Id, original);
        string path = Path.Combine(_root, "broken.zip");
        Packages.Export(CreateDraft(), path);
        using (ZipArchive archive = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            archive.GetEntry("idle.png").Delete();
            using Stream entry = archive.CreateEntry("idle.png").Open();
            entry.WriteByte(1);
        }
        Assert.Throws<InvalidDataException>(() => Packages.Import(path));
        using (ZipArchive archive = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            archive.GetEntry("idle.png").Delete();
            using Stream entry = archive.CreateEntry("idle.png").Open();
            entry.Write(new byte[PetSpriteImporter.MaxBytes + 1]);
        }
        Assert.Throws<InvalidDataException>(() => Packages.Import(path));
        Assert.Single(Directory.GetDirectories(_root));
        Assert.NotNull(PetLoader.CreatePet(original).GetCurrentImage());
    }

    [Theory]
    [InlineData("../unexpected.txt")]
    [InlineData("run.exe")]
    [InlineData("data.json")]
    [InlineData("nested/icon.png")]
    public void RejectsUnexpectedAndDuplicateArchiveEntries(string file)
    {
        string path = Path.Combine(_root, "pet.zip");
        Packages.Export(CreateDraft(), path);
        using (ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Update))
            zip.CreateEntry(file);
        Assert.Throws<InvalidDataException>(() => Packages.Import(path));
        Assert.Empty(Directory.GetDirectories(_root));
    }
}