# CornerPaws

![宠物沿任务栏活动](https://raw.githubusercontent.com/Chendaqian/CornerPaws/refs/heads/master/wiki/Images/pets-taskbar.png)

[![.NET 8](https://img.shields.io/badge/.NET-8-blue)](https://dotnet.microsoft.com/)
[![WPF](https://img.shields.io/badge/UI-WPF-purple)](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/)
[![Windows](https://img.shields.io/badge/Platform-Windows-0078d4)](https://www.microsoft.com/windows)
[![GitHub Release](https://img.shields.io/github/v/release/Chendaqian/CornerPaws?label=Release)](https://github.com/Chendaqian/CornerPaws/releases/latest)
[![Build Status](https://img.shields.io/github/actions/workflow/status/Chendaqian/CornerPaws/release.yml?label=Build)](https://github.com/Chendaqian/CornerPaws/actions/workflows/release.yml)
[![License](https://img.shields.io/badge/license-MIT-blue)](LICENSE.txt)
[![GitHub Stars](https://img.shields.io/github/stars/Chendaqian/CornerPaws?style=flat)](https://github.com/Chendaqian/CornerPaws/stargazers)
[![GitHub Downloads](https://img.shields.io/github/downloads/Chendaqian/CornerPaws/total?style=flat)](https://github.com/Chendaqian/CornerPaws/releases/latest)
[![GitHub Last Commit](https://img.shields.io/github/last-commit/Chendaqian/CornerPaws?style=flat)](https://github.com/Chendaqian/CornerPaws/commits)

[简体中文](README_zh.md) · [User guide](wiki/wiki.md) · [Changelog](CHANGELOG.md)

CornerPaws is a Windows desktop companion. Up to 12 animated pets can roam along the taskbar on one or more displays.

## Download and run

1. Download `CornerPaws-v<version>-win-x64.zip` for x64 Windows or `CornerPaws-v<version>-win-x86.zip` for 32-bit Windows. [GitHub Releases](https://github.com/Chendaqian/CornerPaws/releases)
2. Extract the entire archive and run `CornerPaws.exe`. Both builds include the .NET 8 desktop runtime.
3. Left-click the notification area icon to open **Pets**, or right-click it for **Settings** and **Exit**. Check the hidden icons menu if needed.

On first launch, six pets are ready to use. The initial profile uses Simplified Chinese, the light theme, and **Shy** mode, in which pets move away from the pointer. Pets stay on top and hide on any display running a full-screen app. Start with Windows is off by default.

## Settings

![宠物选择页，包含已选槽位和宠物列表](https://raw.githubusercontent.com/Chendaqian/CornerPaws/refs/heads/master/wiki/Images/settings-pets.png)

- **General (常规)** changes the display language, theme, and startup behavior. Choose **English** here to switch from Simplified Chinese.
- **Pets (宠物)** lets you add, remove, and preview pets. Filter by source, drag selected pets between the two rows of six slots, or double-click a selected pet in the catalog to remove it.
- **Behavior (行为)** sets speed and size (1× to 10×) for each pet, interaction mode, roaming boundaries, and pointer avoidance distance. Speed, size, and interaction changes take effect and save automatically. In interactive modes, left-drag to pick up or throw a pet and right-click to pet it. Pets follow the Windows scaling for each display.
- **Displays (显示器)** lets you enable individual screens, pin pets to a screen, allow roaming between adjacent displays, and control full-screen hiding.
- **About (关于)** shows credits and checks for updates on GitHub Releases.

Click **Apply** to save and keep adjusting, or **Save** to save and close. Both builds use `%LOCALAPPDATA%\CornerPaws\settings.json`. Upgrades load existing settings. **Restore defaults** lets you apply the first-launch profile to an existing installation.

The release includes 11 base pets, 19 additional Workshop pets, and all 95 VS Code Pets variants. All 125 pets are ready to use after extraction. Eleven more Workshop entries share their base pet cards and add their drag and fall animations. [Pet sources and local pet folders](wiki/wiki.md#宠物素材)

## Build and test

Use Windows, PowerShell 7, and a .NET SDK with support for .NET 8 desktop apps. NuGet access is required for the initial restore.

```powershell
$ErrorActionPreference = 'Stop'
dotnet build src/CornerPaws.sln -c Debug -p:Platform=x64
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
dotnet test src/CornerPaws.Tests/CornerPaws.Tests.csproj -c Debug --arch x64 -p:Platform=x64 --no-build
if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
dotnet run --project src/CornerPaws/CornerPaws.csproj
```

Use `x86` in the build and test commands to verify the 32-bit build. To debug in Visual Studio, select **CornerPaws** as the startup project and press **F5**.

## Packaging

Run `pwsh -File scripts/Publish-Artifacts.ps1` to build self-contained x86 and x64 folders under `release/`. The script closes CornerPaws before replacing the output folders and offers to launch the matching build after three seconds. Use `-NoLaunch` to skip launch. A Git tag triggers the GitHub release workflow, which tests both architectures and publishes two ZIPs. [Release procedure](wiki/releasing.md)

## Project layout

| Path | Contents |
| --- | --- |
| `src/CornerPaws/Views/`, `src/CornerPaws/ViewModels/` | WPF windows, controls, themes, and settings |
| `src/CornerPaws/Core/`, `src/CornerPaws/Data/` | Pet selection, motion, rendering helpers, and assets |
| `src/CornerPaws.Tests/` | xUnit tests |
| `scripts/`, `wiki/` | Import and release scripts, and project documentation |


## Contributors

<a href="https://github.com/Chendaqian/CornerPaws/graphs/contributors">
  <img src="https://contrib.rocks/image?repo=Chendaqian/CornerPaws" />
</a>

## Star History

<a href="https://www.star-history.com/?repos=chendaqian%2Fcornerpaws&type=timeline&logscale=&releases=&legend=bottom-right">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=chendaqian/cornerpaws&type=timeline&theme=dark&logscale&legend=bottom-right" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=chendaqian/cornerpaws&type=timeline&logscale&legend=bottom-right" />
   <img alt="Star History Chart" src="https://api.star-history.com/chart?repos=chendaqian/cornerpaws&type=timeline&logscale&legend=bottom-right" />
 </picture>
</a>