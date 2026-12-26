using CornerPaws.Core.Animation;
using CornerPaws.Core.Models;
using CornerPaws.Core.Services;
using CornerPaws.Properties;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;

namespace CornerPaws.Tests
{
    /// <summary>
    /// 验证宠物目录加载、素材解码和选择恢复
    /// </summary>
    public class PetLoaderTests
    {
        /// <summary>
        /// 生成指定宽度的测试 PNG 精灵表
        /// </summary>
        /// <param name="path">输出文件路径</param>
        /// <param name="width">像素宽度</param>
        private static void SaveSheet(string path, int width)
        {
            using FileStream stream = File.Create(path);
            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, 16, 96, 96,
                PixelFormats.Bgra32, null, new int[width * 16], width * 4)));
            encoder.Save(stream);
        }

        /// <summary>
        /// 内置目录包含默认宠物和全部精灵素材
        /// </summary>
        [Fact]
        public void EmbeddedCatalogContainsDefaultPetAndSprites()
        {
            Dictionary<long, PetInfo> catalog = PetLoader.LoadPetCatalog();

            Assert.True(catalog.TryGetValue(1, out PetInfo pet));
            Assert.Equal(1L, pet.Id);
            Assert.Null(pet.CachedIcon);
            Assert.NotNull(pet.Icon);
            Assert.Same(pet.Icon, PetLoader.LoadIcon(pet));
            Assert.NotNull(pet.IdleSpriteSheet);
            Assert.NotNull(pet.WalkSpriteSheet);
            Assert.NotNull(pet.RunSpriteSheet);
            Assert.NotNull(pet.PetSpriteSheet);
            Assert.NotNull(pet.MenuSpriteSheet);
            foreach (PetInfo entry in catalog.Values.Where(item => item.WorkshopFolder == null))
            {
                Assert.NotNull(entry.Icon);
                Assert.NotNull(entry.IdleSpriteSheet);
                Assert.NotNull(entry.WalkSpriteSheet);
                Assert.NotNull(entry.RunSpriteSheet);
                Assert.NotNull(entry.PetSpriteSheet);
                Assert.NotNull(entry.MenuSpriteSheet);
            }
        }

        /// <summary>
        /// 转换后的宠物从统一目录加载，保留原有动画、预览和双语介绍
        /// </summary>
        [Fact]
        public void ConvertedPetsKeepAnimationsAndWalkPreviewInUnifiedCatalog()
        {
            Dictionary<long, PetInfo> catalog = PetLoader.LoadPetCatalog();
            PetInfo[] converted = catalog.Values.Where(pet => pet.Id >= 1000000000000L).ToArray();
            Assert.Equal(95, converted.Length);
            foreach (PetInfo pet in converted)
            {
                Assert.Equal(0.5f, pet.Scale);
                Assert.Equal(8f / Settings.FramesPerSecond, pet.IdleSpeed);
                Assert.Equal(pet.IdleSpeed, pet.WalkSpeed);
                Assert.Equal(pet.IdleSpeed, pet.RunSpeed);
                Assert.Equal(pet.IdleSpeed, pet.PetSpeed);
                AssertAnimation(PetLoader.CreatePreview(pet), pet.WalkLength);
                Assert.Equal(2, pet.I18Ns.Length);
                foreach (I18n translation in pet.I18Ns)
                {
                    Assert.False(string.IsNullOrWhiteSpace(translation.Info.Desc));
                    Assert.DoesNotContain("VS Code Pets", translation.Info.Desc, StringComparison.OrdinalIgnoreCase);
                }
                Assert.Null(pet.Icon);
                BitmapSource icon = PetLoader.LoadIcon(pet);
                Assert.Same(icon, PetLoader.LoadIcon(pet));
                Assert.True(icon.IsFrozen);
                Assert.Equal(48, icon.PixelWidth);
                Assert.True(pet.IdleLength > 0 && pet.WalkLength > 0 && pet.RunLength > 0 && pet.PetLength > 0);
                Pet instance = PetLoader.CreatePet(pet);
                AssertAnimation(instance.Sprite, pet.IdleLength);
                instance.Petanimator.PlayWalkAnimation();
                AssertAnimation(instance.Sprite, pet.WalkLength);
                instance.Petanimator.PlayRunAnimation();
                AssertAnimation(instance.Sprite, pet.RunLength);
                AssertAnimation(instance.Petanimator.PettingSprite, pet.PetLength);

                Assert.Null(pet.IdleSpriteSheet);
                Assert.Null(pet.WalkSpriteSheet);
                Assert.Null(pet.RunSpriteSheet);
                Assert.Null(pet.PetSpriteSheet);
                Assert.Null(pet.MenuSpriteSheet);
            }
        }

        [Fact]
        public void EveryBundledSheetDecodesWithItsDeclaredFrameCount()
        {
            foreach (string folder in Directory.GetDirectories(PetLoader.BundledFolder))
            {
                long id = long.Parse(Path.GetFileName(folder));
                PetInfo pet = PetLoader.LoadPetFolder(folder, id, null);
                Assert.True(pet != null, folder);
                foreach (string file in Directory.GetFiles(folder, "*.png"))
                {
                    string action = Path.GetFileNameWithoutExtension(file);
                    int frames = action switch
                    {
                        "icon" => pet.WorkshopIconLength,
                        "idle" => pet.IdleLength,
                        "walk" => pet.WalkLength,
                        "run" => pet.RunLength,
                        "pet" => pet.PetLength,
                        "drag" => pet.DragAnimation.Length,
                        "fall" => pet.FallAnimation.Length,
                        _ => 0
                    };
                    Assert.True(frames > 0 && PetLoader.TryLoadSheet(folder, action, frames) != null, file);
                }
            }
        }

        private static void AssertAnimation(Sprite sprite, int length)
        {
            CroppedBitmap frame = Assert.IsType<CroppedBitmap>(sprite.AdvanceFrame());
            Assert.True(frame.IsFrozen);
            Assert.Equal(frame.PixelWidth * length, frame.Source.PixelWidth);
        }

        /// <summary>
        /// 没有外部素材时默认选择四只随包宠物，并带上速度和大小
        /// </summary>
        [Fact]
        public void ReleaseSelectsTheFourPreferredPetsWithNoExternalAssets()
        {
            Dictionary<long, PetInfo> catalog = PetLoader.LoadPetCatalog();
            Assert.Equal(125, catalog.Count);
            Settings defaults = Settings.CreateDefaults(catalog);
            long[] preferred = [1000000001800L, 10, 1000000002115L, 3414166175L];
            Assert.Equal(preferred, defaults.Pets[..4]);
            Assert.Equal(12, defaults.Pets.Length);
            Assert.All(defaults.Pets[4..], id => Assert.Equal(-1, id));
            foreach (PetInfo pet in PetLoader.RestoreSelectedPets(defaults.Pets, catalog)[..4])
            {
                Assert.NotNull(pet);
                Assert.NotNull(PetLoader.CreatePet(pet).GetCurrentImage());
            }

            foreach (long id in new long[] { preferred[0], preferred[2], preferred[3] })
                catalog.Remove(id);
            Settings fallback = Settings.CreateDefaults(catalog);
            Assert.Equal(new long[] { 1000000000401L, 10, 1000000000302L, 1000000000301L }, fallback.Pets[..4]);

            Assert.False(defaults.PetSpeeds.ContainsKey(preferred[0]));
            Assert.False(fallback.PetSpeeds.ContainsKey(fallback.Pets[0]));
            int[] speeds = [3, 5, 4];
            for (int index = 0; index < speeds.Length; index++)
            {
                Assert.Equal(speeds[index], defaults.PetSpeeds[preferred[index + 1]]);
                Assert.Equal(speeds[index], fallback.PetSpeeds[fallback.Pets[index + 1]]);
            }

            float[] sizes = [1.6f, 2.5f, 2.5f, 1.8f];
            for (int index = 0; index < preferred.Length; index++)
            {
                Assert.Equal(sizes[index], defaults.ScaleFor(preferred[index]));
                Assert.Equal(sizes[index], fallback.ScaleFor(fallback.Pets[index]));
            }
        }

        /// <summary>
        /// 十二个槽位能恢复内置、创意工坊和 VS Code 宠物
        /// </summary>
        [Fact]
        public void TwelveSlotsRestoreBuiltInWorkshopAndVSCodePets()
        {
            long[] ids = [0, 1, 2, 3, 3463941294L, 1000000000000L, 4, 5, 6, 7, 8, 9];
            Dictionary<long, PetInfo> catalog = new Dictionary<long, PetInfo>();
            foreach (long id in ids)
                catalog.Add(id, new PetInfo { Id = id });

            PetInfo[] selection = PetLoader.RestoreSelectedPets(ids, catalog);
            Assert.Equal(12, selection.Length);
            for (int index = 0; index < selection.Length; index++)
                Assert.Equal(ids[index], selection[index].Id);
        }

        /// <summary>
        /// 创意工坊 ID 与内置 ID 共用一个槽位，但保留各自的宠物
        /// </summary>
        [Fact]
        public void WorkshopAndBuiltInIdsShareOneSlotAndKeepDistinctPets()
        {
            Dictionary<long, PetInfo> catalog = new Dictionary<long, PetInfo>
            {
                { 0, new PetInfo { Id = 0 } },
                { 4, new PetInfo { Id = 4 } },
                { 3463941294L, new PetInfo { Id = 3463941294L } }
            };
            long[] ids = { 3414380233L, 0, 3414408488L, 3463941294L };

            PetInfo[] selected = PetLoader.RestoreSelectedPets(ids, catalog);

            Assert.Same(catalog[0], selected[0]);
            Assert.Null(selected[1]);
            Assert.Same(catalog[4], selected[2]);
            Assert.Same(catalog[3463941294L], selected[3]);
        }

        /// <summary>
        /// 随包目录保留全部创意工坊宠物，且不重复基础宠物
        /// </summary>
        [Fact]
        public void BundledCatalogKeepsAllWorkshopPetsWithoutDuplicatingTheBasePets()
        {
            Dictionary<long, PetInfo> catalog = PetLoader.LoadPetCatalog();
            Assert.Equal(125, catalog.Count);
            Assert.False(catalog.ContainsKey(3414372584L));
            PetInfo capy = catalog[2];
            Pet capyInstance = PetLoader.CreatePet(capy);
            Assert.NotNull(capyInstance.Petanimator.DragSprite);
            Assert.NotNull(capyInstance.Petanimator.FallSprite);
            Assert.Contains(catalog[3463941294L].I18Ns, item => item.Name == "zh-CN");
            foreach (PetInfo pet in catalog.Values)
                Assert.NotNull(PetLoader.CreatePet(pet).GetCurrentImage());
        }

        /// <summary>
        /// 同 ID 的随包素材没有额外动作时保留本地动作
        /// </summary>
        [Fact]
        public void BundledPetWithoutExtraAnimationsKeepsLocalMotion()
        {
            PetInfo local = new PetInfo { Id = 1000000001802L, WorkshopMotionFolder = "local", DragAnimation = (3, 0.2f) };
            Dictionary<long, PetInfo> catalog = new Dictionary<long, PetInfo> { { local.Id, local } };

            PetLoader.AddPetFolder(catalog, PetLoader.BundledFolder, bundled: true);

            Assert.Same(local, catalog[local.Id]);
            Assert.Equal("local", local.WorkshopMotionFolder);
            Assert.Equal(3, local.DragAnimation.Length);
        }

        /// <summary>
        /// 本地素材按需加载，单帧预览回退到待机动作
        /// </summary>
        [Fact]
        public void LoadsLocalSheetsOnDemandAndUsesIdleForSingleFramePreviews()
        {
            string root = Path.Combine(Path.GetTempPath(), "CornerPaws-" + Guid.NewGuid().ToString("N"));
            Dictionary<long, PetInfo> catalog = new Dictionary<long, PetInfo>();
            try
            {
                string folder = Directory.CreateDirectory(Path.Combine(root, "5000000000")).FullName;
                string broken = Directory.CreateDirectory(Path.Combine(root, "4999999999")).FullName;
                File.WriteAllText(Path.Combine(broken, "data.json"), "{", Encoding.UTF8);
                File.WriteAllText(Path.Combine(folder, "data.json"),
                    "{\"name\":\"Pup\",\"iconLength\":1,\"idleLength\":2,\"walkLength\":2,\"runLength\":2,\"petLength\":2,\"dragLength\":3,\"fallLength\":2}",
                    Encoding.UTF8);
                SaveSheet(Path.Combine(folder, "icon.png"), 16);
                foreach (string action in new[] { "idle", "walk", "run", "pet" })
                    SaveSheet(Path.Combine(folder, action + ".png"), 32);
                SaveSheet(Path.Combine(folder, "drag.png"), 48);
                SaveSheet(Path.Combine(folder, "fall.png"), 33);

                PetLoader.AddPetFolder(catalog, root);
                PetLoader.AddPetFolder(catalog, root);

                Assert.Single(catalog);
                PetInfo pet = catalog[5000000000L];
                Assert.Equal("Pup", pet.Name);
                Assert.Equal(2, pet.MenuLenght);
                Assert.Null(pet.Icon);
                Assert.Null(pet.MenuSpriteSheet);
                Assert.Null(pet.IdleSpriteSheet);
                BitmapSource icon = PetLoader.LoadIcon(pet);
                Assert.True(icon.IsFrozen);
                Assert.Equal(16, icon.PixelWidth);
                CroppedBitmap preview = Assert.IsType<CroppedBitmap>(PetLoader.CreatePreview(pet).AdvanceFrame());
                Assert.Equal(32, preview.Source.PixelWidth);
                Assert.IsNotType<WriteableBitmap>(preview.Source);
                Assert.Equal(3, pet.DragAnimation.Length);
                Assert.Equal(0, pet.FallAnimation.Length);
                Pet active = PetLoader.CreatePet(pet);
                active.Petanimator.PlayFlightAnimation(true);
                Assert.Same(active.Petanimator.DragSprite, active.Sprite);
                active.Petanimator.PlayFlightAnimation(false);
                Assert.Same(active.Petanimator.DragSprite, active.Sprite);
                Assert.Null(pet.IdleSpriteSheet);

                File.Delete(Path.Combine(folder, "idle.png"));
                File.Delete(Path.Combine(folder, "icon.png"));
                Sprite fallback = PetLoader.CreatePreview(pet, icon);
                Assert.Same(icon, Assert.IsType<CroppedBitmap>(fallback.AdvanceFrame()).Source);
                Assert.NotNull(PetLoader.CreatePet(pet).GetCurrentImage());
                AssertAnimation(active.Sprite, 3);
            }
            finally
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
        }
    }
}