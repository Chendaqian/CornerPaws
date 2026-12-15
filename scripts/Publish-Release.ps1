#requires -Version 7
<#
.SYNOPSIS
    构建、打包、提交并推送 CornerPaws，再由 GitHub Actions 发布。
.PARAMETER CommitMessage
    有待提交改动时使用的提交信息，默认是 chore: release v<版本>。
.PARAMETER WaitForRelease
    等待本次标签推送触发的 GitHub Actions，并检查 Release 中的 x64 自包含和框架依赖 ZIP。
.EXAMPLE
    pwsh -File scripts/Publish-Release.ps1 -WhatIf
.EXAMPLE
    pwsh -File scripts/Publish-Release.ps1 -CommitMessage 'feat: update pets' -WaitForRelease
#>
[CmdletBinding(SupportsShouldProcess, ConfirmImpact = 'High')]
param(
    [ValidateNotNullOrEmpty()]
    [string]$Remote = 'origin',
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string]$CommitMessage,
    [switch]$WaitForRelease
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot

function Invoke-ReleaseGit {
    param([string[]]$Arguments, [string]$InputText)

    if ($PSBoundParameters.ContainsKey('InputText')) {
        $result = @($InputText | & git --no-optional-locks -C $repoRoot @Arguments 2>&1)
    } else {
        $result = @(& git --no-optional-locks -C $repoRoot @Arguments 2>&1)
    }
    if ($LASTEXITCODE -ne 0) {
        throw "git $($Arguments[0]) 失败，退出码 $LASTEXITCODE。$([Environment]::NewLine)$($result -join [Environment]::NewLine)"
    }

    return $result | Where-Object { $_ -is [string] }
}

function Invoke-ReleaseGh {
    param([string[]]$Arguments)

    $repoOption = if ($Arguments[0] -eq 'repo' -and $Arguments[1] -eq 'view') {
        @()
    } else {
        @('--repo', $releaseRepository)
    }
    $result = @(& gh @Arguments @repoOption 2>&1)
    if ($LASTEXITCODE -ne 0) {
        throw "gh $($Arguments[0]) $($Arguments[1]) 失败。$([Environment]::NewLine)$($result -join [Environment]::NewLine)"
    }

    return ($result | Where-Object { $_ -is [string] }) -join [Environment]::NewLine
}

function Get-ReleaseRuns {
    $json = Invoke-ReleaseGh -Arguments @('run', 'list', '--branch', $tag, '--event', 'push',
        '--commit', $commit, '--limit', '20', '--json', 'databaseId,workflowName,status,conclusion,url')

    return $json | ConvertFrom-Json | Where-Object workflowName -CEQ 'Release'
}

function Wait-ForGitHubRelease {
    param([long[]]$PreviousRunIds)

    $deadline = [DateTime]::UtcNow.AddMinutes(20)
    $run = $null
    Write-Host "正在等待 $tag 对应的 GitHub Actions。"
    while ([DateTime]::UtcNow -lt $deadline) {
        if ($null -eq $run) {
            $run = Get-ReleaseRuns | Where-Object { $_.databaseId -notin $PreviousRunIds } | Select-Object -First 1
            if ($null -ne $run) {
                Write-Host $run.url
            }
        } else {
            $run = Invoke-ReleaseGh -Arguments @('run', 'view', "$($run.databaseId)", '--json',
                'databaseId,status,conclusion,url') | ConvertFrom-Json
        }
        if ($run.status -eq 'completed') {
            if ($run.conclusion -ne 'success') {
                throw "GitHub Actions 发布结果为 $($run.conclusion)。$([Environment]::NewLine)$($run.url)"
            }
            $release = Invoke-ReleaseGh -Arguments @('release', 'view', $tag, '--json', 'isDraft,assets,url') |
                ConvertFrom-Json
            $missingArchives = $archiveNames | Where-Object { $_ -notin $release.assets.name }
            if ($release.isDraft -or $missingArchives) {
                throw "Release 未公开或缺少制品 $($missingArchives -join ', ')。$([Environment]::NewLine)$($release.url)"
            }
            Write-Host "Release 已发布 $($release.url)"
            return
        }
        Start-Sleep -Seconds 5
    }

    throw "等待 $tag 发布超时。$($run.url)"
}

$branch = Invoke-ReleaseGit -Arguments @('branch', '--show-current')
if (-not $branch) {
    throw '请切换到要发布的分支。'
}
if ($Remote -notin @(Invoke-ReleaseGit -Arguments @('remote'))) {
    throw "找不到 Git 远程仓库 $Remote。"
}

$head = Invoke-ReleaseGit -Arguments @('rev-parse', 'HEAD')
$statusArguments = @('status', '--porcelain=v1', '--untracked-files=all')
$status = @(Invoke-ReleaseGit -Arguments $statusArguments)
$artifactsScript = Join-Path $PSScriptRoot 'Publish-Artifacts.ps1'
$version = & {
    $WhatIfPreference = $false
    $ConfirmPreference = 'None'
    & $artifactsScript -Configuration $Configuration -VersionOnly
}
$tag = "v$version"
$tagRef = "refs/tags/$tag"
$archiveNames = "CornerPaws-$tag-win-x64-self-contained.zip", "CornerPaws-$tag-win-x64-framework.zip"
$notes = & (Join-Path $PSScriptRoot 'Get-ReleaseNotes.ps1') -Version $version
[string]$localTagObject = Invoke-ReleaseGit -Arguments @('tag', '--list', $tag, '--format=%(objectname)')

Write-Host "程序集版本 $version，发布标签 $tag"
Write-Host $notes
if ($status.Count -gt 0) {
    if ([string]::IsNullOrWhiteSpace($CommitMessage)) {
        $CommitMessage = "chore: release $tag"
    }
    Write-Host "待提交改动 $($status.Count) 项，提交信息为 $CommitMessage"
    $status | Out-Host
}
if ($localTagObject) {
    Write-Host "已有本地标签 $tag，本次发布将更新它。"
}

if (-not $PSCmdlet.ShouldProcess("$Remote/$branch 和 $tag", '打包、提交并推送分支，创建或更新同名发布标签')) {
    return
}

$pushUrls = @(Invoke-ReleaseGit -Arguments @('remote', 'get-url', '--push', '--all', $Remote))
if ($pushUrls.Count -ne 1) {
    throw "发布需要为 $Remote 配置一个推送地址。"
}
$pushUrl = $pushUrls[0]
if ($WaitForRelease) {
    if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
        throw '-WaitForRelease 需要已登录的 GitHub CLI。'
    }
    if ($pushUrl -notmatch '^(?:(?:https?|ssh)://(?:[^/@]+@)?(?<host>[^:/]+)(?::\d+)?/|[^@]+@(?<host>[^:]+):)(?<path>[^/]+/[^/]+?)(?:\.git)?/?$') {
        throw '-WaitForRelease 需要 GitHub 的 HTTPS 或 SSH 仓库地址。'
    }
    $releaseHost = $Matches.host -replace '^ssh\.github\.com$', 'github.com'
    $releaseRepository = "$releaseHost/$($Matches.path)"
    Invoke-ReleaseGh -Arguments @('repo', 'view', $releaseRepository, '--json', 'nameWithOwner') | Out-Null
}

$remoteTag = Invoke-ReleaseGit -Arguments @('ls-remote', '--refs', '--', $pushUrl, $tagRef)
$remoteTagObject = ($remoteTag -split '\s+', 2)[0]
if ($remoteTagObject) {
    Write-Host "已有远程标签 $tag，本次推送将以当前提交更新它。"
}

& {
    $ConfirmPreference = 'None'
    & $artifactsScript -Configuration $Configuration -ExpectedVersion $version
} | Out-Null
if ($branch -ne (Invoke-ReleaseGit -Arguments @('branch', '--show-current')) -or
    $head -ne (Invoke-ReleaseGit -Arguments @('rev-parse', 'HEAD')) -or
    ($status -join [Environment]::NewLine) -cne ((Invoke-ReleaseGit -Arguments $statusArguments) -join [Environment]::NewLine)) {
    throw '构建期间分支、提交或工作区状态发生变化，请重新预览。'
}

if ($status.Count -gt 0) {
    Invoke-ReleaseGit -Arguments @('add', '--all') | Out-Null
    Invoke-ReleaseGit -Arguments @('commit', '-m', $CommitMessage) | Out-Null
}
if (Invoke-ReleaseGit -Arguments $statusArguments) {
    throw '提交后工作区仍有改动，请检查提交钩子并重试。'
}
$commit = Invoke-ReleaseGit -Arguments @('rev-parse', 'HEAD')

$previousRunIds = @()
if ($WaitForRelease) {
    $previousRunIds = @(Get-ReleaseRuns | ForEach-Object databaseId)
}

# 先创建标签对象，远程推送成功后再更新本地标签引用。
$tagger = Invoke-ReleaseGit -Arguments @('var', 'GIT_COMMITTER_IDENT')
$tagMessage = ("object $commit", 'type commit', "tag $tag", "tagger $tagger", '',
    "$tag $([DateTimeOffset]::UtcNow.ToString('O'))", '') -join [char]10
$tagObject = Invoke-ReleaseGit -Arguments @('mktag') -InputText $tagMessage
$tagLease = '--force-with-lease={0}:{1}' -f $tagRef, $remoteTagObject
$branchRefspec = '{0}:refs/heads/{1}' -f $commit, $branch
$tagRefspec = '{0}:{1}' -f $tagObject, $tagRef
Invoke-ReleaseGit -Arguments @('push', '--atomic', '--no-follow-tags', $tagLease,
    '--', $Remote, $branchRefspec, $tagRefspec) | Out-Null
Invoke-ReleaseGit -Arguments @('update-ref', $tagRef, $tagObject, $localTagObject) | Out-Null

Write-Host "已推送 $tag。GitHub Actions 将重新构建并发布 x64 的自包含和框架依赖版本。"
if ($WaitForRelease) {
    Wait-ForGitHubRelease -PreviousRunIds $previousRunIds
}
