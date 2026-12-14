#requires -Version 7
<#
.SYNOPSIS
    校验并提取 CHANGELOG.md 中指定版本的发布说明。
.EXAMPLE
    pwsh -File scripts/Get-ReleaseNotes.ps1 -Version 1.0.0
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version,
    [string]$ChangelogPath = (Join-Path $PSScriptRoot '../CHANGELOG.md')
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $ChangelogPath -PathType Leaf)) {
    throw "找不到更新日志 $ChangelogPath。请先添加 $Version 版的发布说明。"
}

[string]$content = Get-Content -LiteralPath $ChangelogPath -Raw -Encoding UTF8
$pattern = '(?m)^##[ \t]+v?' + [regex]::Escape($Version) + '(?=[ \t]|\r?$)[^\r\n]*'
$headings = [regex]::Matches($content, $pattern)
if ($headings.Count -ne 1) {
    throw "CHANGELOG.md 需要且仅能有一个 $Version 版本章节，当前有 $($headings.Count) 个。"
}

$heading = $headings[0]
if ($heading.Value -notmatch '^##[ \t]+v?\d+\.\d+\.\d+[ \t]+-[ \t]+(?<date>\d{4}-\d{2}-\d{2})[ \t]*$') {
    throw "版本标题应为 ## $Version - YYYY-MM-DD。"
}

$date = [DateTime]::MinValue
if (-not [DateTime]::TryParseExact($Matches.date, 'yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture,
    [Globalization.DateTimeStyles]::None, [ref]$date)) {
    throw "版本 $Version 的发布日期无效。"
}

$body = $content.Substring($heading.Index + $heading.Length) -split '(?m)^#{1,2}[ \t]+', 2 |
    Select-Object -First 1
if ([string]::IsNullOrWhiteSpace(($body -replace '(?m)^#{1,6}[ \t]+[^\r\n]*', ''))) {
    throw "版本 $Version 的发布说明为空。"
}

return ($heading.Value.TrimEnd() + $body.TrimEnd())
