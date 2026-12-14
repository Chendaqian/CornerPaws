# Repository Guidelines

## 项目结构

- `src/CornerPaws.sln` 包含 WPF 应用和 xUnit 测试。应用入口为 `src/CornerPaws/App.xaml.cs`，目标框架为 `net8.0-windows`。
- `src/CornerPaws/Views/` 存放设置、宠物窗口和主题，`ViewModels/` 管理设置和选择。宠物加载、动画、移动和显示器检测在 `Core/`，素材在 `Data/` 和 `Resources/`。
- `src/CornerPaws/Properties/Settings.cs` 管理首次启动默认值、旧配置迁移与 JSON 保存。两个架构共用 `%LOCALAPPDATA%\CornerPaws\settings.json`。
- `src/CornerPaws.Tests/` 存放测试，`scripts/` 管理导入和发布。

## 构建与验证

在 Windows 上使用 PowerShell 7 和支持 .NET 8 的 SDK。脚本以 `$ErrorActionPreference = 'Stop'` 开始，读写文本指定 UTF-8，调用构建等外部程序后检查退出码。

- `dotnet build src/CornerPaws.sln -c Debug -p:Platform=x64` 还原并构建解决方案。
- `dotnet test src/CornerPaws.Tests/CornerPaws.Tests.csproj -c Debug --arch x64 -p:Platform=x64 --no-build` 运行已构建的测试。验证 32 位版本时，将两条命令中的 `x64` 都改为 `x86`。
- `dotnet run --project src/CornerPaws/CornerPaws.csproj` 启动应用。
- `pwsh -File scripts/Publish-Artifacts.ps1 -NoLaunch` 生成本地 x86、x64 发布目录。脚本替换目录前会关闭应用。版本取自 `src/CornerPaws/CornerPaws.csproj` 的 `<Version>`。完整流程见 [发布指南](wiki/releasing.md)。

## 代码和测试

C# 使用四空格和 CRLF。类型、方法和属性用 PascalCase，局部变量和参数用 camelCase，私有字段以下划线开头，变量显式声明类型。界面文案同时维护 `SettingsMenu.resx` 和 `SettingsMenu.zh-CN.resx`。

将回归测试放在对应的 `*Tests.cs`，用能说明行为的方法名。涉及界面时实测托盘、设置保存及语言切换。涉及默认设置时验证新用户只用随包素材即可启动，升级后仍读取已有配置。涉及显示器时检查全屏隐藏和退出后的恢复。

## 提交与拉取请求

历史提交使用简短主题。写清具体改动，例如「修复全屏时宠物遮挡视频」。PR 说明用户可见变化和验证结果，关联 issue 时附链接，界面改动附截图。
