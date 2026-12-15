#requires -Version 7
<#
.SYNOPSIS
    构建 CornerPaws 并输出 Windows x64 的自包含和框架依赖文件夹。
.PARAMETER VersionOnly
    构建临时程序集并返回版本号。
.PARAMETER NoLaunch
    打包完成后跳过启动询问。
.EXAMPLE
    pwsh -File scripts/Publish-Artifacts.ps1
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string]$OutputRoot = (Join-Path $PSScriptRoot '../release'),
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$ExpectedVersion,
    [switch]$VersionOnly,
    [switch]$NoLaunch
)

$ErrorActionPreference = 'Stop'

function Stop-RunningCornerPaws {
    foreach ($process in Get-Process -Name 'CornerPaws' -ErrorAction SilentlyContinue) {
        try {
            if ($process.HasExited) {
                continue
            }

            Write-Host "正在关闭 CornerPaws，PID $($process.Id)。"
            if ($process.CloseMainWindow() -and $process.WaitForExit(1500)) {
                continue
            }

            Stop-Process -InputObject $process -Force -ErrorAction Stop
            if (-not $process.WaitForExit(5000)) {
                throw "无法关闭 CornerPaws，PID $($process.Id)。"
            }
        } catch {
            if (-not $process.HasExited) {
                throw
            }
        } finally {
            $process.Dispose()
        }
    }
}

function Confirm-ArtifactLaunch {
    param([string]$Target)

    if ($NoLaunch -or $env:CI -or $env:GITHUB_ACTIONS -or [Console]::IsInputRedirected -or [Console]::IsOutputRedirected) {
        return $false
    }

    Write-Host "是否启动 CornerPaws $Target？3 秒后自动启动，按 N 或 Esc 取消，按 Y 或 Enter 立即启动。"
    $elapsed = [Diagnostics.Stopwatch]::StartNew()
    while ($elapsed.Elapsed.TotalSeconds -lt 3) {
        if ([Console]::KeyAvailable) {
            switch ([Console]::ReadKey($true).Key) {
                'N' { return $false }
                'Escape' { return $false }
                'Y' { return $true }
                'Enter' { return $true }
            }
        }
        Start-Sleep -Milliseconds 50
    }

    return $true
}

$project = Join-Path $PSScriptRoot '../src/CornerPaws/CornerPaws.csproj'
$outputDirectory = New-Item -ItemType Directory -Path $OutputRoot -Force
$stage = New-Item -ItemType Directory -Path (Join-Path $outputDirectory.FullName ".pack-$([Guid]::NewGuid().ToString('N'))")
$variants = if ($VersionOnly) {
    @('framework')
} else {
    @('self-contained', 'framework')
}
$requiredFiles = 'CornerPaws.exe', 'CornerPaws.dll', 'CornerPaws.runtimeconfig.json', 'CornerPaws.deps.json', 'Hardcodet.NotifyIcon.Wpf.dll', 'CommunityToolkit.Mvvm.dll', 'BouncyCastle.Cryptography.dll', 'Newtonsoft.Json.dll', 'zh-CN/CornerPaws.resources.dll'
$artifacts = [System.Collections.Generic.List[object]]::new()
$version = $ExpectedVersion
$keepStage = $false
try {
    foreach ($variant in $variants) {
        $selfContained = $variant -eq 'self-contained'
        $selfContainedValue = if ($selfContained) {
            'true'
        } else {
            'false'
        }
        $buildDirectory = Join-Path $stage.FullName "build-$variant"
        & dotnet publish $project -c $Configuration -r 'win-x64' --self-contained $selfContainedValue -o $buildDirectory -p:DebugType=None -p:DebugSymbols=false --nologo -v:minimal | Out-Host
        if ($LASTEXITCODE -ne 0) {
            throw "CornerPaws $variant 构建失败，退出码 $LASTEXITCODE。"
        }
        $variantRequiredFiles = @($requiredFiles)
        if ($selfContained) {
            $variantRequiredFiles += 'coreclr.dll', 'PresentationFramework.dll'
        }
        foreach ($file in $variantRequiredFiles) {
            if (-not (Test-Path -LiteralPath (Join-Path $buildDirectory $file) -PathType Leaf)) {
                throw "$variant 构建产物缺少 $file。"
            }
        }

        $builtVersion = & (Join-Path $PSScriptRoot 'Get-ReleaseVersion.ps1') -AssemblyPath (Join-Path $buildDirectory 'CornerPaws.dll')
        if ($version -and $version -ne $builtVersion) {
            throw "$variant 的程序集版本 $builtVersion 与预期版本 $version 不一致。"
        }
        $version = $builtVersion
        if ($VersionOnly) {
            continue
        }

        $path = Join-Path $outputDirectory.FullName "CornerPaws-v$version-win-x64-$variant"
        $existing = Get-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
        if ($existing -and (-not $existing.PSIsContainer -or
            $existing.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -or
            $existing.Parent.FullName -ne $outputDirectory.FullName)) {
            throw "发布目录无法替换 $path。"
        }
        $artifacts.Add([pscustomobject]@{
            Architecture = 'x64'
            Variant = $variant
            Path = $path
            Build = $buildDirectory
            Backup = Join-Path $stage.FullName "previous-$variant"
            Existing = $null -ne $existing
        })
    }

    if ($VersionOnly) {
        return $version
    }

    Stop-RunningCornerPaws
    $backedUp = [System.Collections.Generic.List[object]]::new()
    $installed = [System.Collections.Generic.List[object]]::new()
    try {
        foreach ($artifact in $artifacts) {
            if ($artifact.Existing) {
                [IO.Directory]::Move($artifact.Path, $artifact.Backup)
                $backedUp.Add($artifact)
            }
        }
        foreach ($artifact in $artifacts) {
            [IO.Directory]::Move($artifact.Build, $artifact.Path)
            $installed.Add($artifact)
        }
    } catch {
        $keepStage = $true
        foreach ($artifact in $installed) {
            [IO.Directory]::Move($artifact.Path, $artifact.Build)
        }
        foreach ($artifact in $backedUp) {
            [IO.Directory]::Move($artifact.Backup, $artifact.Path)
        }
        $keepStage = $false
        throw
    }
}
finally {
    $stagePath = (Resolve-Path -LiteralPath $stage.FullName).ProviderPath
    if ((Split-Path -Parent $stagePath) -ne $outputDirectory.FullName -or $stage.Name -notmatch '^\.pack-[a-f0-9]{32}$') {
        throw "暂存目录超出发布输出范围 $stagePath。"
    }
    if ($keepStage) {
        Write-Warning "未能还原所有发布目录，备份仍保留在 $stagePath。"
    } else {
        Remove-Item -LiteralPath $stagePath -Recurse -Force
    }
}

foreach ($artifact in $artifacts) {
    Write-Host "已生成 $($artifact.Path)"
    [pscustomobject]@{ Version = $version; Architecture = $artifact.Architecture; Variant = $artifact.Variant; Path = $artifact.Path }
}

$launchArtifact = $artifacts | Where-Object Variant -EQ 'self-contained' | Select-Object -First 1
if ($launchArtifact -and (Confirm-ArtifactLaunch -Target 'x64')) {
    Start-Process -FilePath (Join-Path $launchArtifact.Path 'CornerPaws.exe') -WorkingDirectory $launchArtifact.Path
}
