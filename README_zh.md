# CornerPaws


![宠物沿任务栏活动](https://raw.githubusercontent.com/Chendaqian/CornerPaws/refs/heads/master/wiki/Images/pets-taskbar.png)

[![.NET 8](https://img.shields.io/badge/.NET-8-blue)](https://dotnet.microsoft.com/)
[![WPF](https://img.shields.io/badge/UI-WPF-purple)](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/)
[![Windows](https://img.shields.io/badge/Platform-Windows-0078d4)](https://www.microsoft.com/windows)
[![GitHub Release](https://img.shields.io/github/v/release/Chendaqian/CornerPaws?label=Release)](https://github.com/Chendaqian/CornerPaws/releases/latest)
[![Build Status](https://img.shields.io/github/actions/workflow/status/Chendaqian/CornerPaws/ci.yml?label=Build)](https://github.com/Chendaqian/CornerPaws/actions/workflows/ci.yml)
[![License](https://img.shields.io/badge/license-MIT-blue)](LICENSE.txt)
[![GitHub Stars](https://img.shields.io/github/stars/Chendaqian/CornerPaws?style=flat)](https://github.com/Chendaqian/CornerPaws/stargazers)
[![GitHub Downloads](https://img.shields.io/github/downloads/Chendaqian/CornerPaws/total?style=flat)](https://github.com/Chendaqian/CornerPaws/releases/latest)
[![GitHub Last Commit](https://img.shields.io/github/last-commit/Chendaqian/CornerPaws?style=flat)](https://github.com/Chendaqian/CornerPaws/commits)

[English](README.md) · [使用手册](wiki/wiki.md) · [更新日志](CHANGELOG.md)

CornerPaws 是一款 Windows 桌面宠物工具。最多 12 只宠物可以沿一块或多块屏幕的任务栏活动。

## 下载与运行

1. 下载 `CornerPaws-v<版本>-win-x64-self-contained.zip`（包含 .NET 8 桌面运行时）或 `CornerPaws-v<版本>-win-x64-framework.zip`（需要安装 x64 版 .NET 8 桌面运行时）。[GitHub Releases](https://github.com/Chendaqian/CornerPaws/releases)
2. 完整解压 ZIP，运行 `CornerPaws.exe`。
3. 左键单击托盘图标进入「宠物」，右键可打开设置或退出。找不到图标时，展开任务栏的隐藏图标。

首次启动时，四只宠物会在相邻屏幕间漫游。默认使用浅色主题、简体中文和躲避模式，宠物会避开鼠标。宠物置顶，并在对应屏幕全屏时自动隐藏。登录自启动默认关闭。

## 设置

![宠物选择页，包含已选槽位和宠物图鉴](https://raw.githubusercontent.com/Chendaqian/CornerPaws/refs/heads/master/wiki/Images/settings-pets.png)

- **常规**切换浅色、深色或跟随系统主题，选择简体中文或英文，设置登录自启动。
- **宠物**支持中英文名称搜索、右键收藏、筛选收藏或已选宠物，以及悬停预览。收藏更改在点击「应用」或「保存」后写入。已选宠物分两排显示，共 12 个槽位。拖动已选宠物可排序，双击列表中的已选宠物可移除。
- **[编辑器](wiki/wiki.md#编辑器)** 输入名称并导入一张待机 PNG 或 GIF 即可创建宠物。支持复制随包宠物、编辑本地宠物和导入导出 ZIP。右键点击图鉴中的本地宠物可删除它。
- **行为**调整每只宠物的速度和大小（1～10 倍）、交互模式、活动边界及躲避距离。速度、大小和交互模式即时生效并自动保存。友好或躲避模式下，左键可拖动或甩出宠物，右键可抚摸。宠物会自动适应所在屏幕的系统缩放。
- **显示器**选择活动屏幕、为宠物固定屏幕、开启跨屏漫游或全屏隐藏。
- **关于**查看素材来源和开源库，或检查 GitHub Releases 上的新版本。

点击「应用」保存并继续调整，点击「保存」同时关闭窗口。不同发布包共用 `%LOCALAPPDATA%\CornerPaws\settings.json`。升级时读取已有设置，也可在设置窗口选择「恢复默认」再应用。

发布包自带 125 款宠物，解压后即可使用。包含 11 只基础宠物、19 只额外的创意工坊宠物和 95 款 VS Code Pets。其余 11 份创意工坊素材与基础宠物共用卡片，并补充拖拽和下落动作。[宠物素材与本地目录](wiki/wiki.md#宠物素材)

## 从源码构建

在 Windows 上使用 PowerShell 7 和支持 .NET 8 桌面项目的 .NET SDK。首次还原依赖需要访问 NuGet。

```powershell
$ErrorActionPreference = 'Stop'
dotnet build src/CornerPaws.sln -c Debug
if ($LASTEXITCODE -ne 0) { throw '构建失败。' }
dotnet test src/CornerPaws.Tests/CornerPaws.Tests.csproj -c Debug --no-build
if ($LASTEXITCODE -ne 0) { throw '测试失败。' }
dotnet run --project src/CornerPaws/CornerPaws.csproj
```

用 Visual Studio 调试时，将 **CornerPaws** 设为启动项目，按 **F5**。

## 打包与发布

运行 `pwsh -File scripts/Publish-Artifacts.ps1`，在 `release/` 生成自包含和框架依赖的 x64 文件夹。脚本替换文件夹前会关闭当前程序。交互终端倒计时 3 秒后可自动启动自包含版本，传入 `-NoLaunch` 跳过启动。推送版本标签会触发 GitHub Actions，测试项目并发布两个 ZIP。[发布流程](wiki/releasing.md)

## 项目结构

| 路径 | 内容 |
| --- | --- |
| `src/CornerPaws/Views/`、`src/CornerPaws/ViewModels/` | WPF 窗口、控件、主题与设置 |
| `src/CornerPaws/Core/`、`src/CornerPaws/Data/` | 宠物选择、行为、渲染辅助与素材 |
| `src/CornerPaws.Tests/` | xUnit 自动化测试 |
| `scripts/`、`wiki/` | 导入与发布脚本、项目文档 |

## 成员

<a href="https://github.com/Chendaqian/CornerPaws/graphs/contributors">
  <img src="https://contrib.rocks/image?repo=Chendaqian/CornerPaws" />
</a>

## 星标历史

<a href="https://www.star-history.com/?repos=chendaqian%2Fcornerpaws&type=timeline&logscale=&releases=&legend=bottom-right">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=chendaqian/cornerpaws&type=timeline&theme=dark&logscale&legend=bottom-right" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=chendaqian/cornerpaws&type=timeline&logscale&legend=bottom-right" />
   <img alt="Star History Chart" src="https://api.star-history.com/chart?repos=chendaqian/cornerpaws&type=timeline&logscale&legend=bottom-right" />
 </picture>
</a>
