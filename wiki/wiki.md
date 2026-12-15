# CornerPaws 使用手册

[项目首页](../README_zh.md) · [发布流程](releasing.md) · [更新日志](../CHANGELOG.md)

CornerPaws 是一款 Windows 桌面宠物工具。最多 12 只宠物可以沿一块或多块屏幕的任务栏活动。本文对应 1.0.0 当前功能，截图使用实际界面。

## 下载与启动

1. 从 [GitHub Releases](https://github.com/Chendaqian/CornerPaws/releases) 下载 Windows x64 ZIP。`self-contained` 版包含 .NET 8 桌面运行时，`framework` 版需要先安装 x64 版 .NET 8 桌面运行时。下载后完整解压。
2. 双击 `CornerPaws.exe`。首次启动时，应用自动加载六只宠物，并创建本机配置。
3. 左键单击通知区域里的 CornerPaws 图标直达设置中的 **宠物**。找不到图标时，点击任务栏的隐藏图标箭头。右键菜单可打开 **设置** 或 **退出**。

请完整解压后运行，保留同目录的 DLL 和语言文件。如果双击后没有出现新窗口，先查看通知区域，应用只运行一个实例。

## 首次启动的设置

| 项目 | 默认值 |
| --- | --- |
| 外观与语言 | 浅色主题、简体中文 |
| 交互 | 躲避模式，宠物会避开鼠标。左键可拖动或甩出，右键可抚摸。 |
| 显示 | 宠物置顶，垂直位置向上 3 像素。开启全屏隐藏。 |
| 活动屏幕 | 指定显示器。首次运行启用当前电脑的所有屏幕，六只宠物自动分配。 |
| 活动边界 | 左边界 5 像素，右边界 1631 像素。应用会根据主屏宽度限制实际范围，其他屏幕按比例调整。 |
| 行为 | 默认大小 3 倍，部分宠物保留单独的速度和大小。关闭强制活动边界，躲避距离设为 150 像素。 |
| 登录自启动 | 关闭 |

初始阵容依次为白兔子、希兰、斯派克、秋田犬、格雷格和三花猫，六只都随发布包提供。已有配置会继续按宠物 ID 恢复选择、顺序、速度和大小。

![宠物沿任务栏活动](https://raw.githubusercontent.com/Chendaqian/CornerPaws/refs/heads/master/wiki/Images/pets-taskbar.png)

## 选择宠物

上方的 **已选宠物** 分两排，每排 6 个槽位，最多同时显示 12 只宠物。下方可滚动浏览 **宠物列表**。鼠标停在槽位或列表里的宠物上即可预览动画和查看介绍。

![宠物选择页，包含已选槽位和宠物列表](https://raw.githubusercontent.com/Chendaqian/CornerPaws/refs/heads/master/wiki/Images/settings-pets.png)

- 点击宠物加入首个空位，或将图标拖到指定槽位。点击 **应用** 后，宠物会出现在桌面。
- 在 **已选宠物** 中拖动卡片可调整顺序。从下方列表拖入新宠物可替换原有宠物。
- 单击上方槽位，或双击下方列表中已选中的宠物，即可收回它。
- 带蓝色边框的卡片表示已选中。同一只宠物只能占一个槽位。
- 在 **行为 → 交互模式** 中选择 **友好模式** 或 **躲避模式**。按住左键可拖动宠物，移动时松开可把它甩出去，右键单击可抚摸。选择 **观赏模式** 时，鼠标可穿透宠物。

## 宠物素材

发布包共提供 125 款宠物，包括 11 只基础宠物、19 只额外的创意工坊宠物，以及 VS Code Pets 1.37.0 的全部 95 款。另有 11 份创意工坊素材与对应的基础宠物合并，补充拖拽和下落动作。解压后即可选择，支持离线运行。

在 **设置 → 宠物** 的「全部宠物」下拉框中，可按 **VS Code Pets** 或 **Steam 创意工坊** 筛选随包素材。切换筛选只影响列表。VS Code Pets 动画和许可位于发布目录的 `Data\VSCodePets`，[素材署名](../src/CornerPaws/Data/VSCodePets/CREDITS.md) 随包提供。应用启动时直接读取 `Data\Pets` 中的创意工坊素材。

可以把自己的兼容宠物包放到 `%LOCALAPPDATA%\CornerPaws\pets\<数字 ID>\`，然后重新打开设置。每个目录包含 `data.json` 和横向排列的 `icon.png`、`idle.png`、`walk.png`、`run.png`、`pet.png`。例如，`walkLength` 指定走路动画的帧数，`walkSpeed` 指定动画的播放速度。可选的 `drag.png` 和 `fall.png` 使用对应的 `dragLength`、`dragSpeed`、`fallLength`、`fallSpeed` 配置。图标为单帧时，预览会尝试播放待机或走路动画。

## 多显示器

打开 **设置 → 显示器**。布局图按 Windows 的屏幕位置排列，蓝色表示允许宠物活动。点击屏幕切换启用状态，至少保留一块。更改仅影响 CornerPaws。

![显示器设置，包含屏幕布局和宠物分配](https://raw.githubusercontent.com/Chendaqian/CornerPaws/refs/heads/master/wiki/Images/settings-displays.png)

- **仅主显示器** 将所有宠物放到 Windows 的主显示器。
- **指定显示器** 是首次启动的默认选项，将宠物分配到启用的屏幕。按住宠物拖动，松开后它会落到目标屏幕底边，移动中的松手会让它继续滑行一小段。需要长期固定位置时，在 **宠物所在屏幕** 中为它选择具体屏幕。
- **跨屏漫游** 允许自动分配的宠物在相邻屏幕间走动。固定到某块屏幕的宠物不会自动跨屏，也不能拖到其他屏幕。
- 宠物会跟随所在屏幕的 Windows 缩放比例。移到 200% 的屏幕时，宽高按两倍像素绘制，点击区域同步调整。
- 断开显示器后，受影响的宠物会临时转移到可用屏幕，重新连接时恢复固定分配。所有屏幕共用 12 个槽位。宠物大于屏幕时会临时缩小，回到足够大的屏幕后恢复原比例。

## 调整设置

右键单击托盘图标，选择 **设置**。左栏可切换 **常规**、**宠物**、**行为**、**显示器** 和 **关于**。点击 **应用** 保存并继续调整，点击 **保存** 保存并关闭窗口。速度、大小和交互模式即时生效并自动保存。其余选项在点击「应用」或「保存」后写入，直接关闭窗口会放弃这些选项的未应用更改。点击 **恢复默认** 后，在确认框中按 Esc 可取消。确认后，点击 **应用** 或 **保存** 使默认选项和宠物选择生效。

![常规设置，包含启动、语言和外观主题](https://raw.githubusercontent.com/Chendaqian/CornerPaws/refs/heads/master/wiki/Images/settings-general.png)

| 设置 | 操作 |
| --- | --- |
| 外观主题 | 在 **常规** 中选择浅色、深色或跟随系统。设置和托盘菜单会即时预览。 |
| 活动范围 | 点击 **调整** 显示左右手柄。拖动手柄后点击 **完成**。各屏幕按宽度等比例调整。关闭 **强制活动边界** 后，宠物被拖动或躲避时可暂时越界，然后自行返回。 |
| 垂直位置 | 开启置顶后，在 **显示器** 页设为 0，宠物与底部任务栏的下沿对齐。可向上微调 0～20 像素。 |
| 躲避距离 | 鼠标进入设定范围（50～250 像素）时，躲避模式下的宠物会跑开。 |
| 速度 | 在 **行为** 页为每只宠物设置行走速度（每帧 1～10 像素）。逃跑时速度为行走的 3 倍。 |
| 默认大小 | 在 **行为** 页设置默认大小或单独调整每只宠物，范围为 1～10 倍，步长为 0.1 倍。点击大小数值右侧的 **跟随默认** 可取消单独设置。 |
| 宠物置顶 | 保持宠物在其他窗口和任务栏前面。打开开始菜单时，宠物临时移到任务栏上沿，关闭菜单后回到原位。 |
| 全屏时隐藏宠物 | 在 **显示器** 页设置，默认开启。只隐藏全屏应用所在屏幕的宠物，切到其他屏幕操作时仍保持隐藏。退出全屏后自动恢复。 |
| 登录时自动启动 | 启用后，登录当前 Windows 帐户时启动 CornerPaws。 |
| 显示语言 | 选择简体中文或英文。设置和托盘菜单会使用新语言。 |

### 行为与大小

速度、大小和交互模式在 **行为** 页集中调整，修改后立即预览并自动保存。

![行为设置，包含交互模式、速度和单独大小](https://raw.githubusercontent.com/Chendaqian/CornerPaws/refs/heads/master/wiki/Images/settings-behavior.png)

### 深色主题

在 **常规 → 外观主题** 中选择深色或跟随系统。设置窗口、托盘菜单和宠物边界会一起切换。

![深色主题下的宠物选择页](https://raw.githubusercontent.com/Chendaqian/CornerPaws/refs/heads/master/wiki/Images/settings-dark.png)

## 检查更新

在 **关于** 页点击 **检查更新**。发现新版本后，确认打开 GitHub 下载页并选择对应的 x64 ZIP。退出当前程序后再替换文件。

![关于页，包含版本信息和检查更新](https://raw.githubusercontent.com/Chendaqian/CornerPaws/refs/heads/master/wiki/Images/settings-about.png)

## 设置保存与迁移

不同发布包共用 `%LOCALAPPDATA%\CornerPaws\settings.json`。应用优先读取已有设置。首次启动时，如果没有 JSON 设置或备份，会尝试从 `%LOCALAPPDATA%\lazarchee\CornerPaws.exe_Url_*\<版本>\user.config` 迁移最近保存的有效配置。再次保存时会将上一份 JSON 备份为 `settings.json.bak`。

`Pets` 依次记录 12 个槽位的宠物 ID，`-1` 表示空位。`PetScale` 保存默认大小，`PetScales` 按宠物 ID 保存单独设置的大小。更换槽位或重新选择宠物后，仍保留它的大小。移动程序目录后，关闭再开启登录自启动，以更新启动路径。

## 常见问题

- **宠物出现在不合适的位置**。先在 **显示器** 页检查活动屏幕、分配和垂直位置，再调整左右手柄。
- **找不到某只宠物**。把来源筛选切回「全部宠物」，确认发布包已完整解压。添加本地宠物后重新打开设置。
- **某块屏幕上的宠物消失**。先退出该屏幕的全屏应用。若仍无显示，检查「显示器」页中该屏幕是否启用，并查看宠物分配。
- **点不到桌面宠物**。检查「行为」页的交互模式。观赏模式开启鼠标穿透，切换为友好或躲避模式即可交互。

## 文档与图片

本手册和截图保存在当前仓库的 `wiki/https://raw.githubusercontent.com/Chendaqian/CornerPaws/refs/heads/master/wiki/Images/` 目录。

```text
wiki/
├── wiki.md
└── https://raw.githubusercontent.com/Chendaqian/CornerPaws/refs/heads/master/wiki/Images/
    ├── pets-taskbar.png
    ├── settings-general.png
    ├── settings-pets.png
    └── ...
```

正文使用 `https://raw.githubusercontent.com/Chendaqian/CornerPaws/refs/heads/master/wiki/Images/文件名.png` 相对引用。将整个 `wiki` 文件夹一起上传到 GitHub，打开仓库内的 `wiki/wiki.md` 即可显示图片，本地 Markdown 预览同样可用。
