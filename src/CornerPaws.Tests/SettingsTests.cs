using CornerPaws.Core;
using CornerPaws.Properties;
using System;
using System.IO;
using System.Text;
using Xunit;

namespace CornerPaws.Tests
{
    /// <summary>
    /// 验证设置读写、旧配置迁移和字段范围校验
    /// </summary>
    public sealed class SettingsTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "CornerPaws-" + Guid.NewGuid().ToString("N"));

        /// <summary>
        /// 只迁移最新的旧版配置，之后使用新的设置文件
        /// </summary>
        [Fact]
        public void MigratesLatestLegacySettingsOnlyOnce()
        {
            string path = Path.Combine(_root, "settings.json");
            string oldFolder = Directory.CreateDirectory(Path.Combine(_root, "CornerPaws.exe_Url_old", "1.0")).FullName;
            string newFolder = Directory.CreateDirectory(Path.Combine(_root, "CornerPaws.exe_Url_new", "1.0")).FullName;
            string slots = EncryptDecrypt.EncryptText("0,-1,1,4", "BAzEPU26e9HDKaJn");
            string content = "<configuration><userSettings><CornerPaws.Properties.Settings>" +
                "<setting name='Language'><value>zh-CN</value></setting>" +
                "<setting name='PetScale'><value>1.5</value></setting>" +
                $"<setting name='Pets'><value>{slots}</value></setting>" +
                "</CornerPaws.Properties.Settings></userSettings></configuration>";
            string oldFile = Path.Combine(oldFolder, "user.config");
            File.WriteAllText(oldFile, content.Replace("zh-CN", "en-US"), Encoding.UTF8);
            File.SetLastWriteTimeUtc(oldFile, DateTime.UtcNow.AddDays(-1));
            File.WriteAllText(Path.Combine(newFolder, "user.config"), content, Encoding.UTF8);

            Settings migrated = Settings.Load(path, _root);
            Assert.Equal("zh-CN", migrated.Language);
            Assert.Equal(1.5f, migrated.PetScale);
            Assert.Equal(new long[] { 0, -1, 1, 4 }, migrated.Pets[..4]);
            Assert.All(migrated.Pets[4..], id => Assert.Equal(-1, id));
            migrated.Language = "en-US";
            migrated.Pets = new long[] { 3463941294L, -1, 0, -1, 3, 2 };
            migrated.Write(path);

            Settings saved = Settings.Load(path, _root);
            Assert.Equal("en-US", saved.Language);
            Assert.Equal(12, saved.Pets.Length);
            Assert.Equal(migrated.Pets, saved.Pets[..6]);
            Assert.All(saved.Pets[6..], id => Assert.Equal(-1, id));
            saved.Pets[11] = 9;
            saved.Write(path);
            Assert.Equal(saved.Pets, Settings.Load(path, _root).Pets);
        }

        /// <summary>
        /// 新用户写入可移植默认值，升级后保留已保存的偏好
        /// </summary>
        [Fact]
        public void FreshProfileWritesPortableDefaultsAndUpgradeKeepsSavedPreferences()
        {
            string path = Path.Combine(_root, "settings.json");
            Settings first = Settings.Load(path, _root);
            Assert.True(File.Exists(path));
            Assert.Equal("zh-CN", first.Language);
            Assert.Equal("Light", first.Theme);
            Assert.Equal("Avoid", first.Interaction);
            Assert.False(first.ForceBoundary);
            Assert.False(first.BoundaryEnabled);
            Assert.Equal("Roam", first.DisplayMode);
            Assert.Empty(first.DisabledDisplays);
            Assert.Empty(first.PetDisplays);
            Assert.True(first.TopMost);
            Assert.True(first.HideFullscreen);
            Assert.False(first.Startup);
            Assert.False(first.AlignToTaskbarTop);
            Assert.Equal(0, first.Spaces);
            Assert.Equal(150, first.AvoidZone);
            Assert.Equal(3f, first.PetScale);
            Assert.Equal(5, first.MinX);
            Assert.Equal(1631, first.MaxX);

            File.WriteAllText(path, "{\"Theme\":\"Dark\",\"Pets\":[1,-1,-1,-1]}", Encoding.UTF8);
            Settings saved = Settings.Load(path, _root);
            Assert.Equal("Dark", saved.Theme);
            Assert.True(saved.BoundaryEnabled);
            Assert.Equal("en-US", saved.Language);
            Assert.Equal(1, saved.Pets[0]);
            Assert.All(saved.Pets[1..], id => Assert.Equal(-1, id));
        }

        /// <summary>
        /// 读取外观设置时不丢失创意工坊宠物 ID
        /// </summary>
        /// <param name="theme">保存的主题</param>
        /// <param name="expected">预期生效的主题</param>
        [Theory]
        [InlineData("Dark", "Dark")]
        [InlineData("Light", "Light")]
        [InlineData("unknown", "System")]
        public void LoadsAppearanceWithoutLosingWorkshopIds(string theme, string expected)
        {
            string path = Path.Combine(_root, "settings.json");
            Settings settings = new Settings { Theme = theme, Pets = new long[] { 3463941294L, 0, 4, -1 } };
            settings.Write(path);
            Settings loaded = Settings.Load(path, _root);

            Assert.Equal(expected, loaded.Theme);
            Assert.Equal(settings.Pets, loaded.Pets[..4]);
            Assert.All(loaded.Pets[4..], id => Assert.Equal(-1, id));
        }

        /// <summary>
        /// 垂直间距限制在屏幕允许的范围内
        /// </summary>
        /// <param name="saved">保存的间距</param>
        /// <param name="expected">预期生效的间距</param>
        [Theory]
        [InlineData(-20, 0)]
        [InlineData(0, 0)]
        [InlineData(1, 1)]
        [InlineData(20, 20)]
        [InlineData(30, 30)]
        [InlineData(100, 100)]
        [InlineData(101, 100)]
        public void KeepsVerticalGapWithinScreen(int saved, int expected)
        {
            string path = Path.Combine(_root, "settings.json");
            new Settings { Spaces = saved }.Write(path);

            Assert.Equal(expected, Settings.Load(path, _root).Spaces);
        }

        /// <summary>
        /// 互动模式和全屏隐藏分别迁移，不会互相覆盖
        /// </summary>
        /// <param name="petting">旧版抚摸开关</param>
        /// <param name="topMost">旧版置顶开关</param>
        /// <param name="mode">预期互动模式</param>
        [Theory]
        [InlineData(true, false, "Friendly")]
        [InlineData(false, true, "Avoid")]
        public void MigratesInteractionAndFullscreenIndependently(bool petting, bool topMost, string mode)
        {
            string path = Path.Combine(Directory.CreateDirectory(_root).FullName, "settings.json");
            File.WriteAllText(path, Newtonsoft.Json.JsonConvert.SerializeObject(new { Petting = petting, TopMost = topMost }), Encoding.UTF8);
            Settings saved = Settings.Load(path, _root);
            Assert.Equal(mode, saved.Interaction);
            Assert.True(saved.HideFullscreen);
            saved.TopMost = !topMost;
            Assert.True(saved.HideFullscreen);
        }

        /// <summary>
        /// 显式设置的互动模式优先于旧版抚摸开关，且不受字段顺序影响
        /// </summary>
        /// <param name="petting">旧版抚摸开关</param>
        /// <param name="mode">已保存的互动模式</param>
        [Theory]
        [InlineData(true, "Avoid")]
        [InlineData(false, "Friendly")]
        [InlineData(true, "Observe")]
        public void ExplicitInteractionOverridesLegacyPettingRegardlessOfPropertyOrder(bool petting, string mode)
        {
            string path = Path.Combine(Directory.CreateDirectory(_root).FullName, "settings.json");
            File.WriteAllText(path, Newtonsoft.Json.JsonConvert.SerializeObject(new { Petting = petting, Interaction = mode }), Encoding.UTF8);
            Assert.Equal(mode, Settings.Load(path, _root).Interaction);
            File.WriteAllText(path, Newtonsoft.Json.JsonConvert.SerializeObject(new { Interaction = mode, Petting = petting }), Encoding.UTF8);

            Assert.Equal(mode, Settings.Load(path, _root).Interaction);
        }

        /// <summary>
        /// 旧版 XML 配置的抚摸开关也能迁移，并在保存后保留互动模式
        /// </summary>
        /// <param name="petting">旧版抚摸开关</param>
        /// <param name="mode">预期互动模式</param>
        [Theory]
        [InlineData(true, "Friendly")]
        [InlineData(false, "Avoid")]
        public void MigratesLegacyXmlPettingAndKeepsInteractionAfterReload(bool petting, string mode)
        {
            string path = Path.Combine(_root, "settings.json");
            string folder = Directory.CreateDirectory(Path.Combine(_root, "CornerPaws.exe_Url_old", "1.0")).FullName;
            string content = "<configuration><userSettings><CornerPaws.Properties.Settings>" +
                $"<setting name='Petting'><value>{petting}</value></setting>" +
                "<setting name='TopMost'><value>False</value></setting>" +
                "</CornerPaws.Properties.Settings></userSettings></configuration>";
            File.WriteAllText(Path.Combine(folder, "user.config"), content, Encoding.UTF8);
            Settings migrated = Settings.Load(path, _root);
            Assert.Equal(mode, migrated.Interaction);
            Assert.False(migrated.TopMost);
            Assert.True(migrated.HideFullscreen);

            Assert.Equal(mode, Settings.Load(path, _root).Interaction);
        }

        /// <summary>
        /// 全屏隐藏默认开启，并尊重显式关闭
        /// </summary>
        /// <param name="topMost">是否置顶</param>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void FullscreenHidingDefaultsOnAndRespectsExplicitOptOut(bool topMost)
        {
            string path = Path.Combine(_root, "settings.json");
            Settings settings = Settings.Load(path, _root);
            Assert.True(settings.HideFullscreen);
            settings.TopMost = topMost;
            settings.HideFullscreen = false;
            settings.Write(path);

            Assert.False(Settings.Load(path, _root).Copy().HideFullscreen);
        }

        /// <summary>
        /// 显示和速度修改重启后保留，草稿集合与正式设置互不影响
        /// </summary>
        [Fact]
        public void DisplayAndSpeedChangesSurviveRestartWithoutSharingDraftCollections()
        {
            string path = Path.Combine(_root, "settings.json");
            Settings settings = new Settings { DisplayMode = "Roam", Interaction = "Observe", ForceBoundary = false, AvoidZone = 250 };
            settings.PetSpeeds[2] = 8;
            settings.PetSpeeds[3] = -2;
            settings.DisabledDisplays.Add("left");
            settings.PetDisplays[3414413443] = "main";
            settings.Write(path);
            Settings restored = Settings.Load(path, _root);
            Settings draft = restored.Copy();
            draft.DisabledDisplays.Clear();
            draft.PetSpeeds.Clear();
            draft.PetDisplays.Clear();

            Assert.False(restored.ForceBoundary);
            Assert.Equal(250, restored.AvoidZone);
            Assert.Equal("Roam", restored.DisplayMode);
            Assert.Equal("Observe", restored.Interaction);
            Assert.Equal("main", restored.PetDisplays[3414413443]);
            Assert.Equal(8, Assert.Single(restored.PetSpeeds).Value);
            Assert.Contains("left", restored.DisabledDisplays);
        }

        /// <summary>
        /// 关闭活动范围后保存开关并保留原来的边界和强制设置
        /// </summary>
        [Fact]
        public void DisabledBoundarySurvivesRestartAndKeepsCustomRange()
        {
            string path = Path.Combine(_root, "settings.json");
            Settings settings = new Settings { BoundaryEnabled = false, ForceBoundary = true, MinX = 300, MaxX = 800 };
            settings.Write(path);
            Settings restored = Settings.Load(path, _root);
            Settings draft = restored.Copy();
            Assert.False(restored.BoundaryEnabled);
            Assert.True(restored.ForceBoundary);
            Assert.Equal(300, restored.MinX);
            Assert.Equal(800, restored.MaxX);
            draft.BoundaryEnabled = true;
            Assert.False(restored.BoundaryEnabled);
            draft.Write(path);

            Assert.True(Settings.Load(path, _root).BoundaryEnabled);
        }

        /// <summary>
        /// 单独大小能往返保存，非法覆盖值回退默认
        /// </summary>
        [Fact]
        public void IndividualSizesRoundTripAndInvalidOverridesUseDefault()
        {
            string path = Path.Combine(_root, "settings.json");
            Settings settings = new Settings { PetScale = 7.5f };
            settings.PetScales[3414413443] = 10;
            settings.PetScales[3] = 1;
            settings.PetScales[2] = 11;
            settings.Write(path);
            Settings loaded = Settings.Load(path, _root);
            Assert.Equal(10, loaded.ScaleFor(3414413443));
            Assert.Equal(1, loaded.ScaleFor(3));
            Assert.Equal(7.5f, loaded.ScaleFor(2));
            Assert.Equal(7.5f, loaded.ScaleFor(10));
            Settings copy = loaded.Copy();
            copy.PetScales.Clear();
            Assert.Equal(10, loaded.ScaleFor(3414413443));
        }

        /// <summary>
        /// 旧版小于 1 的大小按最小正值处理
        /// </summary>
        [Fact]
        public void LegacySizesBelowOneUseTheMinimumPositiveMultiplier()
        {
            string path = Path.Combine(_root, "settings.json");
            Settings settings = new Settings { PetScale = -10 };
            settings.PetScales[1] = -2.5f;
            settings.PetScales[2] = 0;
            settings.PetScales[3] = -11;
            settings.PetScales[4] = 3;
            settings.Write(path);
            Settings loaded = Settings.Load(path, _root);
            Assert.Equal(1, loaded.PetScale);
            Assert.Equal(1, loaded.PetScales[1]);
            Assert.Equal(1, loaded.PetScales[2]);
            Assert.False(loaded.PetScales.ContainsKey(3));
            Assert.Equal(3, loaded.ScaleFor(4));
        }

        [Fact]
        public void FavoritesSurviveReloadWithoutSharingDraftOrDeletedPets()
        {
            string path = Path.Combine(_root, "settings.json");
            Settings settings = new Settings();
            settings.Favorites.Add(1000000002115L);
            Settings draft = settings.Copy();
            draft.RemovePet(1000000002115L);
            Assert.Empty(draft.Favorites);
            settings.Write(path);
            Assert.Equal(1000000002115L, Assert.Single(Settings.Load(path, _root).Favorites));
        }

        [Fact]
        public void AppearanceAndFavoritesKeepWindowsButChangingDisplayOrSelectionRepositions()
        {
            Settings original = Settings.CreateDefaults();
            Settings draft = original.Copy();
            draft.Language = "en-US";
            draft.Theme = "Dark";
            draft.Favorites.Add(10);
            Assert.False(draft.RequiresReposition(original));
            draft.PetDisplays[10] = "other";
            Assert.True(draft.RequiresReposition(original));
            draft.PetDisplays.Clear();
            draft.Pets[0] = 0;
            Assert.True(draft.RequiresReposition(original));
        }

        [Fact]
        public void LockedPrimaryStillUsesBackupAndDoesNotOverwriteItOnRetry()
        {
            string path = Path.Combine(_root, "settings.json");
            Settings settings = new Settings { Theme = "Dark" };
            settings.Write(path);
            settings.Write(path);
            File.WriteAllText(path, "{", Encoding.UTF8);
            using (FileStream locked = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                settings = Settings.Load(path, _root);
                Assert.Equal("Dark", settings.Theme);
                Assert.Equal("{", File.ReadAllText(path, Encoding.UTF8));
            }
            settings.Copy().Write(path);
            Assert.Equal("Dark", Settings.Load(path + ".bak", _root).Theme);
        }

        [Fact]
        public void RecoveryRepairsPrimaryAndPreservesLastGoodBackup()
        {
            string path = Path.Combine(_root, "settings.json");
            Settings settings = new Settings { Theme = "Dark" };
            settings.Write(path);
            settings.Write(path);
            File.WriteAllText(path, "{", Encoding.UTF8);

            Settings restored = Settings.Load(path, _root);
            Assert.Equal("Dark", restored.Theme);
            Assert.Equal(File.ReadAllText(path + ".bak", Encoding.UTF8), File.ReadAllText(path, Encoding.UTF8));
            restored.Theme = "Light";
            restored.Write(path);
            File.WriteAllText(path, "{", Encoding.UTF8);
            Assert.Equal("Dark", Settings.Load(path, _root).Theme);
        }

        /// <summary>
        /// JSON 损坏时回退到上次保存的空选择
        /// </summary>
        [Fact]
        public void DamagedJsonFallsBackToLastSavedEmptySelection()
        {
            string path = Path.Combine(_root, "settings.json");
            Settings empty = new Settings { Pets = new long[] { -1, -1, -1, -1 } };
            empty.Write(path);
            new Settings().Write(path);
            File.WriteAllText(path, "{", Encoding.UTF8);

            long[] slots = Settings.Load(path, _root).Pets;
            Assert.Equal(12, slots.Length);
            Assert.All(slots, id => Assert.Equal(-1, id));
        }

        /// <summary>
        /// 删除测试使用的临时目录
        /// </summary>
        public void Dispose()
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }
    }
}