# 构建与发布

[项目首页](../README_zh.md) · [使用手册](wiki.md) · [更新日志](../CHANGELOG.md)

## 构建本地发布包

在 Windows 上用 PowerShell 7 从仓库根目录运行本地打包脚本。

```powershell
$ErrorActionPreference = 'Stop'
./scripts/Publish-Artifacts.ps1 -NoLaunch
```

脚本在 `release/` 生成 `CornerPaws-v<版本>-win-x64-self-contained` 和 `CornerPaws-v<版本>-win-x64-framework` 两个文件夹。两者都包含随包宠物素材；自包含版本还包含 .NET 8 桌面运行时，框架依赖版本需要用户安装 x64 版 .NET 8 桌面运行时。

替换发布目录前，脚本会关闭运行中的 CornerPaws。去掉 `-NoLaunch` 后，交互终端会等待 3 秒并启动对应版本。按 `N` 或 Esc 取消。

## 发布到 GitHub

1. 更新 `src/CornerPaws/CornerPaws.csproj` 的 `<Version>`。在 `CHANGELOG.md` 增加 `## <版本> - YYYY-MM-DD` 小节及对应的发布说明。
2. 运行 `git remote -v`，核对将接收版本标签的仓库。脚本默认使用 `origin`，可用 `-Remote` 指定其他已配置的远程仓库。
3. 运行 `pwsh -File scripts/Publish-Release.ps1 -WhatIf`，预览版本、发布说明和待提交文件。
4. 运行 `pwsh -File scripts/Publish-Release.ps1` 并确认。脚本打包 x64 的自包含和框架依赖版本，提交待提交改动，将当前分支和 `v<版本>` 标签一起推送。同名标签会更新到当前提交。
5. GitHub Actions 校验标签和程序集版本，运行测试，再分别打包为 ZIP 并上传到对应 Release。需要在终端等待流程并核对两个文件时，先用 GitHub CLI 登录，再为发布脚本加 `-WaitForRelease`。

发布前可用干净的 Windows 用户配置解压试运行，确认四只默认宠物直接可用、托盘可打开设置、全屏时按屏幕隐藏。
