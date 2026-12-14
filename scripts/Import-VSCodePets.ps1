#requires -Version 7
[CmdletBinding()]
param(
    [string]$PackagePath
)

$ErrorActionPreference = 'Stop'
$version = '1.37.0'
$expectedHash = 'fad33737fb4a3b0d1f4267eb4ba4141dc3eade0e7d3d29349798aec9f3fd4caf'
$destination = Join-Path $env:LOCALAPPDATA "CornerPaws/vscode-pets/$version"
$index = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $PSScriptRoot '../src/CornerPaws/Data/VSCodePets/index.json') | ConvertFrom-Json

$downloaded = -not $PackagePath
if ($downloaded) {
    $PackagePath = Join-Path ([System.IO.Path]::GetTempPath()) "vscode-pets-$([guid]::NewGuid()).vsix"
}

try {
    if ($downloaded) {
        $url = "https://open-vsx.org/api/tonybaloney/vscode-pets/$version/file/tonybaloney.vscode-pets-$version.vsix"
        Invoke-WebRequest -Uri $url -OutFile $PackagePath -TimeoutSec 120
    }
    if ((Get-FileHash -LiteralPath $PackagePath -Algorithm SHA256).Hash -ne $expectedHash) {
        throw "VS Code Pets $version 扩展包校验失败。"
    }

    $archive = [System.IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $PackagePath).Path)
    try {
        $files = foreach ($pet in $index) {
            if ($pet.file -cnotmatch '^[a-z-]+/[a-z_]+$') {
                throw "无效的宠物路径 $($pet.file)"
            }
            foreach ($action in 'idle', 'walk', 'run', 'swipe') {
                "$($pet.file)_${action}_8fps.gif"
            }
        }
        $files += 'dog/license.txt', 'finley/LICENSE'
        foreach ($name in $files) {
            $entry = $archive.GetEntry("extension/media/$name")
            if (-not $entry) {
                throw "扩展包缺少 $name"
            }
            $target = Join-Path $destination $name
            [System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($target)) | Out-Null
            [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target, $true)
        }
    } finally {
        $archive.Dispose()
    }
    Write-Host "已导入 $($index.Count) 款 VS Code Pets 至 $destination。重启 CornerPaws 后生效。"
} finally {
    if ($downloaded -and (Test-Path -LiteralPath $PackagePath)) {
        Remove-Item -LiteralPath $PackagePath
    }
}
