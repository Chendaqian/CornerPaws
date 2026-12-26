using CornerPaws.Core.Animation;
using CornerPaws.Core.Helpers;
using CornerPaws.Core.Models;
using CornerPaws.Properties;
using CornerPaws.ViewModels;
using CornerPaws.Views;
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Resources;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Imaging;
using Xunit;
using Rectangle = System.Drawing.Rectangle;

namespace CornerPaws.Tests;

/// <summary>
/// 验证宠物渲染、点击、拖拽、飞行和视图模型行为
/// </summary>
public sealed class WpfPetTests
{
    /// <summary>
    /// 限制关于页标识的原始尺寸，避免解码时分配大图缓冲
    /// </summary>
    [Fact]
    public void AboutBadgeUsesDisplaySizedEmbeddedImage()
    {
        using Stream resources = typeof(App).Assembly.GetManifestResourceStream("CornerPaws.g.resources");
        using ResourceReader reader = new ResourceReader(resources);
        DictionaryEntry badge = reader.Cast<DictionaryEntry>()
            .Single(entry => (string)entry.Key == "resources/eu-ai-generated-black.png");
        using Stream image = Assert.IsAssignableFrom<Stream>(badge.Value);
        PngBitmapDecoder decoder = new PngBitmapDecoder(image, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.None);

        Assert.InRange(decoder.Frames[0].PixelWidth, 1, 600);
        Assert.InRange(decoder.Frames[0].PixelHeight, 1, 200);
    }

    /// <summary>
    /// 已有版本持有互斥体时，重复启动在创建 WPF 应用之前退出
    /// </summary>
    [Fact]
    public void SecondInstanceExitsBeforeInitializingWpf()
    {
        using System.Threading.Mutex instance = new System.Threading.Mutex(false, "CornerPaws");
        Application current = Application.Current;

        Assert.Equal(0, Program.Main());
        Assert.Same(current, Application.Current);
    }

    /// <summary>
    /// 宠物区域对齐到任务栏底部
    /// </summary>
    /// <param name="workBottom">工作区底边</param>
    /// <param name="taskbarTop">任务栏顶边</param>
    [Theory]
    [InlineData(1032, 1032)]
    [InlineData(1080, 1078)]
    [InlineData(1080, 1032)]
    public void PetsAlignWithBottomOfTaskbar(int workBottom, int taskbarTop)
    {
        Rectangle screen = new Rectangle(0, 0, 1920, 1080);
        Rectangle work = new Rectangle(0, 0, 1920, workBottom);
        Rectangle taskbar = new Rectangle(0, taskbarTop, 1920, 48);

        Assert.Equal(screen, Desktop.AlignToTaskbar(screen, work, taskbar));
    }

    /// <summary>
    /// 侧边任务栏不会改变水平工作区
    /// </summary>
    [Fact]
    public void SideTaskbarPreservesHorizontalWorkArea()
    {
        Rectangle screen = new Rectangle(0, 0, 1920, 1080);
        Rectangle work = new Rectangle(48, 0, 1872, 1080);
        Rectangle taskbar = new Rectangle(0, 0, 48, 1080);

        Assert.Equal(work, Desktop.AlignToTaskbar(screen, work, taskbar));
    }

    /// <summary>
    /// 开始菜单只在必要时避让任务栏，关闭后恢复用户设置的位置
    /// </summary>
    /// <param name="areaBottom">宠物区域底边</param>
    /// <param name="workBottom">工作区底边</param>
    /// <param name="spaces">垂直间距</param>
    /// <param name="normalFloor">菜单关闭时的地面坐标</param>
    /// <param name="menuFloor">菜单打开时的地面坐标</param>
    [Theory]
    [InlineData(1080, 1032, 0, 1080, 1032)]
    [InlineData(1080, 1032, 3, 1077, 1032)]
    [InlineData(1080, 1032, 20, 1060, 1032)]
    [InlineData(1080, 1032, 48, 1032, 1032)]
    [InlineData(1080, 1032, 100, 980, 980)]
    [InlineData(1080, 1080, 100, 980, 980)]
    [InlineData(-462, -510, 3, -465, -510)]
    [InlineData(-462, -510, 100, -562, -562)]
    public void StartMenuOnlyRaisesPetsWhenTheirFloorOverlapsTaskbar(int areaBottom, int workBottom, int spaces, int normalFloor, int menuFloor)
    {
        Assert.Equal(normalFloor, PetOverlayWindow.CalculateFloor(areaBottom, workBottom, spaces, false, false));
        Assert.Equal(menuFloor, PetOverlayWindow.CalculateFloor(areaBottom, workBottom, spaces, false, true));
        Assert.Equal(normalFloor, PetOverlayWindow.CalculateFloor(areaBottom, workBottom, spaces, false, false));
    }

    /// <summary>
    /// 自动对齐使用各屏工作区的底边，忽略保存的手动偏移
    /// </summary>
    [Theory]
    [InlineData(1800, 1705)]
    [InlineData(1440, 1392)]
    [InlineData(-462, -522)]
    [InlineData(1080, 1080)]
    public void AutomaticAlignmentUsesEachDisplaysWorkArea(int areaBottom, int workBottom)
    {
        Assert.Equal(workBottom, PetOverlayWindow.CalculateFloor(areaBottom, workBottom, 95, true, false));
        Assert.Equal(workBottom, PetOverlayWindow.CalculateFloor(areaBottom, workBottom, 95, true, true));
    }

    /// <summary>
    /// 冻结帧保留透明通道，循环播放且不复制图像
    /// </summary>
    [Fact]
    public void FrozenFramesKeepAlphaAndLoopWithoutCloning()
    {
        BitmapSource sheet = BitmapSource.Create(2, 1, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, new int[] { unchecked((int)0xff123456), 0 }, 8);
        Sprite sprite = new Sprite(sheet, 2, 1);
        int completed = 0;
        sprite.AnimationEnd += () => completed++;
        BitmapSource transparent = sprite.AdvanceFrame();
        BitmapSource colored = sprite.AdvanceFrame();
        Assert.True(colored.IsFrozen);
        Assert.Same(transparent, sprite.AdvanceFrame());
        Assert.Equal(1, completed);
        int[] pixel = new int[1];
        colored.CopyPixels(pixel, 4, 0);
        Assert.Equal(unchecked((int)0xff123456), pixel[0]);
        transparent.CopyPixels(pixel, 4, 0);
        Assert.Equal(0, pixel[0]);
    }

    /// <summary>
    /// 点击坐标按 DPI 和缩放换算后仍落在宠物区域内
    /// </summary>
    /// <param name="dpi">显示器 DPI 缩放</param>
    /// <param name="scale">宠物缩放</param>
    [Theory]
    [InlineData(1.0, 1)]
    [InlineData(1.25, 1.5)]
    [InlineData(1.5, 2)]
    [InlineData(2.0, 3)]
    [InlineData(1.25, 10)]
    public void ClickCoordinatesMatchScaledPet(double dpi, float scale)
    {
        BitmapSource frame = BitmapSource.Create(2, 2, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, new int[4], 8);
        Pet pet = new Pet { Position = new System.Drawing.Point(90, 0), Scale = 1 };
        pet.RefreshHitArea(frame, 100, scale);
        Point pointer = PetOverlayWindow.ToPixels(new Point(90 / dpi, 99 / dpi), new DpiScale(dpi, dpi));
        Assert.Equal((int)(2 * scale), pet.Collider.Width);
        Assert.True(pet.Collider.Contains((int)pointer.X, (int)pointer.Y));
        Assert.False(pet.Collider.Contains(90, 100));
    }

    /// <summary>
    /// 快速移动会产生抛出速度，按住不动则不产生
    /// </summary>
    [Fact]
    public void RecentMouseMotionProducesAThrowButHoldingStillDoesNot()
    {
        PetThrowGesture gesture = new PetThrowGesture();
        gesture.Reset(new System.Drawing.Point(100, 100), 0);
        gesture.AddSample(new System.Drawing.Point(130, 70), 50);
        System.Drawing.PointF velocity = gesture.Release(new System.Drawing.Point(160, 40), 100);
        Assert.Equal(new System.Drawing.PointF(20, -20), velocity);
        Assert.Equal(System.Drawing.PointF.Empty, gesture.Release(new System.Drawing.Point(160, 40), 220));
    }

    /// <summary>
    /// 飞行保持动量，并在地面和左右边界停下
    /// </summary>
    [Fact]
    public void FlightKeepsMomentumAndStopsAtTheFloorAndBoundary()
    {
        PetFlight flight = new PetFlight(new System.Drawing.Point(50, -30), new System.Drawing.PointF(18, -12), 1);
        Assert.False(flight.Advance(0, 100, -60, 1, out System.Drawing.Point position));
        Assert.True(position.X > 50 && position.Y < -30);
        bool finished = false;
        for (int index = 0; index < 60 && !finished; index++)
        {
            finished = flight.Advance(0, 100, -60, 1, out position);
            Assert.InRange(position.X, 0, 100);
            Assert.InRange(position.Y, -60, 0);
        }
        Assert.True(finished);
        Assert.Equal(new System.Drawing.Point(100, 0), position);
    }

    /// <summary>
    /// 实时行为更新只修改对应字段，不保存无关的草稿改动
    /// </summary>
    [Fact]
    public void LiveBehaviorUpdatesCanBeAppliedWithoutSavingUnrelatedDraftChanges()
    {
        PetInfo pet = new PetInfo { Id = 42, Speed = 1 };
        SettingsViewModel model = new SettingsViewModel([pet], [pet]);
        Settings live = Settings.Default.Copy();
        int originalOffset = live.Spaces;
        model.BehaviorChanged += change => change(live);
        model.Draft.Spaces = originalOffset + 1;
        model.DefaultSize = 7;
        model.Slots[0].Size = 4;
        model.Slots[0].Speed = 10;
        model.Interaction = "Friendly";
        model.BoundaryEnabled = true;
        Assert.Equal(4, live.ScaleFor(pet.Id));
        Assert.Equal(10, live.PetSpeeds[pet.Id]);
        Assert.Equal("Friendly", live.Interaction);
        Assert.True(live.BoundaryEnabled);
        model.BoundaryEnabled = false;
        Assert.False(live.BoundaryEnabled);
        Assert.Equal(originalOffset, live.Spaces);
        model.Slots[0].UseDefaultSize();
        Assert.Equal(7, live.ScaleFor(pet.Id));
    }

    /// <summary>
    /// 最小尺寸下微小精灵仍保持可见和可点击
    /// </summary>
    [Fact]
    public void SmallestSizeKeepsTinySpritesVisibleAndClickable()
    {
        BitmapSource frame = SinglePixel();
        Pet pet = new Pet { Position = new System.Drawing.Point(50, 0), Scale = 0.5f };
        Settings settings = new Settings { PetScale = 1 };
        pet.RefreshHitArea(frame, 100, settings.ScaleFor(1));

        Assert.Equal(new Rectangle(50, 99, 1, 1), pet.Collider);
    }

    /// <summary>
    /// 选择器支持替换、清空和去重，且不会修改已保存设置
    /// </summary>
    [Fact]
    public void PickerReplacesClearsAndRejectsDuplicatesWithoutChangingSavedSettings()
    {
        PetInfo dog = new PetInfo { Id = 1 };
        PetInfo fox = new PetInfo { Id = 3463941294 };
        SettingsViewModel model = new SettingsViewModel([dog, fox], [dog, null, null, null, null, null]);
        model.Select(dog, 1);
        Assert.Null(model.Slots[1].Pet);
        model.Select(fox, 0);
        Assert.Same(fox, model.Slots[0].Pet);
        Assert.False(model.Catalog[0].Selected);
        Assert.True(model.Catalog[1].Selected);
        model.Select(null, 0);
        model.Select(dog);
        Assert.Same(dog, model.Slots[0].Pet);
        string savedTheme = Settings.Default.Theme;
        long savedFirstPet = Settings.Default.Pets[0];
        model.Draft.Theme = "Dark";
        model.Draft.Pets[0] = fox.Id;
        Assert.Equal(savedTheme, Settings.Default.Theme);
        Assert.Equal(savedFirstPet, Settings.Default.Pets[0]);
    }

    /// <summary>
    /// 最多选择十二只宠物，第十三只必须替换已有槽位
    /// </summary>
    [Fact]
    public void TwelvePetsCanBeSelectedAndThirteenthRequiresReplacement()
    {
        PetInfo[] pets = new PetInfo[13];
        for (int index = 0; index < pets.Length; index++)
            pets[index] = new PetInfo { Id = index };

        SettingsViewModel model = new SettingsViewModel(pets, new PetInfo[Settings.PetLimit]);
        foreach (PetInfo pet in pets)
            model.Select(pet);
        Assert.Equal(12, model.Slots.Count);
        Assert.Same(pets[11], model.Slots[11].Pet);
        Assert.False(model.Catalog[12].Selected);
        Assert.False(string.IsNullOrEmpty(model.Message));
        model.Select(pets[12], 11);
        Assert.Same(pets[12], model.Slots[11].Pet);
        model.Drop(model.Slots[11], 0);
        Assert.Same(pets[12], model.Slots[0].Pet);
        Assert.Same(pets[10], model.Slots[11].Pet);
    }

    /// <summary>
    /// 移动宠物时保留顺序和单独大小，移除时只清空对应槽位
    /// </summary>
    [Fact]
    public void MovingSelectedPetsPreservesOrderAndOverridesAndCatalogRemovalClearsOnlyThatSlot()
    {
        PetInfo dog = new PetInfo { Id = 42 };
        PetInfo cat = new PetInfo { Id = 43 };
        PetInfo fox = new PetInfo { Id = 44 };
        SettingsViewModel model = new SettingsViewModel([dog, cat, fox], [dog, cat, fox, null, null, null]);
        model.Slots[0].Size = 5;
        model.Drop(model.Slots[0], 2);
        Assert.Equal(new[] { cat, fox, dog }, model.Slots.Take(3).Select(slot => slot.Pet));
        Assert.Equal(5, model.Slots[2].Size);
        model.Drop(model.Slots[2], 5);
        Assert.Same(dog, model.Slots[5].Pet);
        model.Remove(dog);
        Assert.Null(model.Slots[5].Pet);
        Assert.False(model.Catalog[0].Selected);
        Assert.True(model.Catalog[1].Selected);
        model.Drop(model.Catalog[0], 1);
        Assert.Equal(5, model.Slots[1].Size);
        Assert.False(model.Catalog[2].Selected);
    }

    /// <summary>
    /// 统一目录中不同来源的宠物可以同时选中
    /// </summary>
    [Fact]
    public void UnifiedCatalogSelectsPetsFromAllSources()
    {
        PetInfo dog = new PetInfo { Id = 1 };
        PetInfo cat = new PetInfo { Id = 1000000002100 };
        PetInfo fox = new PetInfo { Id = 3463941294L };
        SettingsViewModel model = new SettingsViewModel([dog, cat, fox], [dog, null, null, null, null, null]);
        model.Select(model.Catalog[1].Pet);
        Assert.Same(dog, model.Slots[0].Pet);
        Assert.Same(cat, model.Slots[1].Pet);
        model.Select(model.Catalog[2].Pet);
        Assert.Same(fox, model.Slots[2].Pet);
        Assert.Equal(3, model.Catalog.Length);
        Assert.All(model.Catalog, tile => Assert.True(tile.Selected));
    }

    /// <summary>
    /// 单独大小跟随宠物 ID 跨槽位保留，并可恢复默认
    /// </summary>
    [Fact]
    public void IndividualSizesFollowPetIdsAcrossSlotsAndCanReturnToDefault()
    {
        PetInfo ghost = new PetInfo { Id = 3414413443 };
        PetInfo capy = new PetInfo { Id = 2 };
        SettingsViewModel model = new SettingsViewModel([ghost, capy], [ghost, capy, null, null, null, null]);
        model.Slots[0].Size = 10;
        model.DefaultSize = 4.5f;
        Assert.Equal(10, model.Slots[0].Size);
        Assert.Equal(4.5f, model.Slots[1].Size);
        model.Select(null, 0);
        model.Select(ghost, 3);
        Assert.Equal(10, model.Slots[3].Size);
        Assert.True(model.Slots[3].HasCustomSize);
        Assert.False(Settings.Default.PetScales.ContainsKey(ghost.Id));
        model.Slots[3].UseDefaultSize();
        Assert.False(model.Slots[3].HasCustomSize);
        Assert.Equal(4.5f, model.Slots[3].Size);
    }

    private static BitmapSource SinglePixel()
    {
        return BitmapSource.Create(1, 1, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, new int[] { -1 }, 4);
    }

    /// <summary>
    /// 创建用于移动和交互测试的宠物实例
    /// </summary>
    /// <param name="x">初始横坐标</param>
    /// <returns>已初始化动作的宠物</returns>
    private static Pet CreateGhost(int x)
    {
        BitmapSource frame = SinglePixel();
        Sprite sprite = new Sprite(frame, 1, 1);
        Pet ghost = new Pet(3414413443, "Spooks", sprite, sprite, sprite, sprite)
        {
            Speed = 4,
            Position = new System.Drawing.Point(x, 0)
        };
        ghost.InitializeMotion();

        return ghost;
    }

    /// <summary>
    /// 与目标的距离不足一步时，宠物也能准确停在目标而不是越过
    /// </summary>
    /// <param name="start">初始横坐标</param>
    [Theory]
    [InlineData(502)]
    [InlineData(498)]
    public void GhostStopsAtTargetEvenWhenDistanceIsLessThanOneStep(int start)
    {
        Pet ghost = CreateGhost(500);
        ghost.Position.X = start;
        ghost.Petcontroler.AdvanceMotion(null, 250, 1250, new Settings());
        ghost.Petcontroler.AdvanceMotion(null, 250, 1250, new Settings());
        Assert.Equal(500, ghost.Position.X);
        Assert.Equal(PetStates.idle, ghost.Petcontroler.state);
    }

    /// <summary>
    /// 被逼到角落的宠物会绕过指针，而不是继续顶着边界
    /// </summary>
    /// <param name="direction">逃跑方向，1 向右，-1 向左</param>
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void CorneredGhostRunsPastPointerInsteadOfPushingAgainstEdge(int direction)
    {
        Settings settings = new Settings { Interaction = "Avoid" };
        int edge = direction == 1 ? 250 : 1250;
        Pet ghost = CreateGhost(edge + (direction * 6));
        System.Drawing.Point pointer = new System.Drawing.Point(edge + (direction * 45), 0);
        ghost.Petcontroler.AdvanceMotion(pointer, 250, 1250, settings);
        Assert.Equal(edge, ghost.Position.X);
        for (int index = 0; index < 8; index++)
        {
            int last = ghost.Position.X;
            ghost.Petcontroler.AdvanceMotion(pointer, 250, 1250, settings);
            Assert.True((ghost.Position.X - last) * direction > 0);
        }
        Assert.True((ghost.Position.X - pointer.X) * direction > 0);
    }

    /// <summary>
    /// 友好和观察模式忽略附近的指针，不触发躲避
    /// </summary>
    /// <param name="mode">互动模式</param>
    [Theory]
    [InlineData("Friendly")]
    [InlineData("Observe")]
    public void FriendlyAndWatchModesIgnoreNearbyPointer(string mode)
    {
        Pet ghost = CreateGhost(500);
        ghost.Petcontroler.AdvanceMotion(new System.Drawing.Point(499, 0), 200, 900, new Settings { Interaction = mode });
        Assert.Equal(PetStates.idle, ghost.Petcontroler.state);
    }

    /// <summary>
    /// 关闭强制边界时宠物可越界躲避，并按单独速度返回活动区
    /// </summary>
    [Fact]
    public void LooseBoundaryPermitsEscapeThenReturnsAtIndividualSpeed()
    {
        Settings settings = new Settings { ForceBoundary = false, AvoidZone = 250 };
        Pet ghost = CreateGhost(501);
        settings.PetSpeeds[ghost.id] = 7;
        ghost.Petcontroler.AdvanceMotion(new System.Drawing.Point(720, 0), 500, 800, settings);
        Assert.Equal(480, ghost.Position.X);
        ghost.Petcontroler.AdvanceMotion(null, 500, 800, settings);
        Assert.Equal(487, ghost.Position.X);
        for (int i = 0; i < 3; i++)
            ghost.Petcontroler.AdvanceMotion(null, 500, 800, settings);
        Assert.Equal(500, ghost.Position.X);
    }

    /// <summary>
    /// 关闭活动范围时可走到范围外，重新开启后按原设置返回
    /// </summary>
    /// <param name="forced">是否强制边界</param>
    /// <param name="target">原活动范围之外的目标</param>
    [Theory]
    [InlineData(true, 100)]
    [InlineData(false, 100)]
    [InlineData(true, 1100)]
    [InlineData(false, 1100)]
    public void DisabledBoundaryAllowsWalkingOutsideCustomRangeAndCanBeRestored(bool forced, int target)
    {
        Settings settings = new Settings { BoundaryEnabled = false, ForceBoundary = forced };
        Pet ghost = CreateGhost(650);
        ghost.FitToDisplay(1200, 100, 1);
        ghost.Petcontroler.WalkTo(target);
        for (int frame = 0; frame < 200 && ghost.Position.X != target; frame++)
            ghost.Petcontroler.AdvanceMotion(null, 500, 800, settings);
        Assert.Equal(target, ghost.Position.X);
        ghost.Petcontroler.AdvanceMotion(null, 500, 800, settings);
        Assert.Equal(target, ghost.Position.X);

        settings.BoundaryEnabled = true;
        ghost.Petcontroler.AdvanceMotion(null, 500, 800, settings);

        Assert.Equal(forced ? Math.Clamp(target, 500, 800) : target + (target < 500 ? 4 : -4), ghost.Position.X);
    }

    /// <summary>
    /// 关闭活动范围后仍限制在屏幕内
    /// </summary>
    /// <param name="forced">是否强制边界</param>
    /// <param name="target">屏幕之外的目标</param>
    [Theory]
    [InlineData(true, -100)]
    [InlineData(false, -100)]
    [InlineData(true, 1300)]
    [InlineData(false, 1300)]
    public void DisabledBoundaryStillKeepsPetsOnScreen(bool forced, int target)
    {
        Pet ghost = CreateGhost(650);
        ghost.FitToDisplay(1200, 100, 1);
        Settings settings = new Settings { BoundaryEnabled = false, ForceBoundary = forced };
        ghost.Position.X = target;
        ghost.Petcontroler.WalkTo(target);
        ghost.Petcontroler.AdvanceMotion(null, 500, 800, settings);

        Assert.Equal(target < 0 ? ghost.EdgeMargin : ghost.RightLimit, ghost.Position.X);
    }

    /// <summary>
    /// 大型宠物适配矮屏，回到大屏后恢复原来的缩放
    /// </summary>
    [Fact]
    public void LargePetFitsShortDisplayAndRestoresScaleOnReturn()
    {
        Pet ghost = CreateGhost(500);
        ghost.FrameSize = new System.Drawing.Size(32, 32);
        ghost.FitToDisplay(1424, 280, 10);
        Assert.Equal(8.75f, ghost.DisplayScale);
        Assert.Equal(140, ghost.EdgeMargin);
        ghost.FitToDisplay(3072, 1920, 10);
        Assert.Equal(10, ghost.DisplayScale);
        Assert.Equal(160, ghost.EdgeMargin);
    }

    [Fact]
    public void CatalogCombinesTranslatedSearchFavoritesAndSelection()
    {
        PetInfo cat = new PetInfo
        {
            Id = 901,
            I18Ns = [new I18n { Name = "en-US", Info = new Info { Name = "Ginger" } },
                new I18n { Name = "zh-CN", Info = new Info { Name = "橘猫" } }]
        };
        PetInfo dog = new PetInfo { Id = 902, I18Ns = [new I18n { Name = "en-US", Info = new Info { Name = "Dog" } }] };
        SettingsViewModel model = new SettingsViewModel([cat, dog], [dog, null]);
        model.ToggleFavorite(model.Catalog[0]);
        model.Search = " GINGER ";
        Assert.Same(cat, Assert.Single(model.VisibleCatalog).Pet);
        model.Search = "橘";
        model.FavoritesOnly = true;
        Assert.Same(cat, Assert.Single(model.VisibleCatalog).Pet);
        model.SelectedOnly = true;
        Assert.Empty(model.VisibleCatalog);
        model.Select(cat);
        Assert.Same(cat, Assert.Single(model.VisibleCatalog).Pet);
        model.ToggleFavorite(model.Catalog[0]);
        Assert.Empty(model.VisibleCatalog);
        Assert.Equal(2, model.Catalog.Length);
    }

    [Fact]
    public void StaticPettingReturnsToIdleAfterHalfASecond()
    {
        BitmapSource frame = SinglePixel();
        Sprite idle = new Sprite(frame, 1, 0);
        Pet pet = new Pet(1, "Test", idle, idle, idle, new Sprite(frame, 1, 0));
        Settings settings = new Settings();
        pet.InitializeMotion();
        pet.Petcontroler.OnPetClicked();
        for (int index = 0; index < Settings.FramesPerSecond / 2; index++)
        {
            pet.Petcontroler.AdvanceMotion(null, 250, 1250, settings);
            Assert.Equal(PetStates.pet, pet.Petcontroler.state);
            pet.GetCurrentImage();
        }
        Assert.Equal(PetStates.idle, pet.Petcontroler.state);
    }

    /// <summary>
    /// 抚摸动画结束一次后回到待机状态
    /// </summary>
    [Fact]
    public void PettingEndsOnceAndReturnsToIdle()
    {
        BitmapSource frame = SinglePixel();
        Sprite idle = new Sprite(frame, 1, 1);
        Pet pet = new Pet(1, "Test", idle, idle, idle, new Sprite(frame, 1, 1));
        pet.InitializeMotion();
        pet.Petcontroler.OnPetClicked();
        pet.Petcontroler.AdvanceMotion(null, 250, 1250, new Settings());
        Assert.Equal(PetStates.pet, pet.Petcontroler.state);
        pet.GetCurrentImage();
        Assert.Equal(PetStates.idle, pet.Petcontroler.state);
    }

    /// <summary>
    /// 交互模式下拉列表按右边缘对齐，并在下方空间不足时向上展开
    /// </summary>
    [Fact]
    public void InteractionPopupAlignsWithRightEdgeOfComboBox()
    {
        CustomPopupPlacement[] placements = SettingsWindow.AlignInteractionPopup(
            new Size(320, 96),
            new Size(180, 32),
            new Point(0, 0));

        Assert.Equal(2, placements.Length);
        Assert.Equal(new Point(-140, 32), placements[0].Point);
        Assert.Equal(new Point(-140, -96), placements[1].Point);
    }

    /// <summary>
    /// 中英文资源均包含交互模式的名称和下拉说明
    /// </summary>
    /// <param name="cultureName">语言代码</param>
    [Theory]
    [InlineData("en-US")]
    [InlineData("zh-CN")]
    public void InteractionModesProvideLocalizedLabelsAndDescriptions(string cultureName)
    {
        ResourceManager manager = new ResourceManager("CornerPaws.SettingsMenu", typeof(App).Assembly);
        CultureInfo culture = CultureInfo.GetCultureInfo(cultureName);
        string[] keys = ["Friendly", "FriendlyHint", "Avoid", "AvoidHint", "Observe", "ObserveHint"];

        foreach (string key in keys)
            Assert.False(string.IsNullOrWhiteSpace(manager.GetString(key, culture)), key);
    }
}