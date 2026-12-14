#requires -Version 7
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$AssemblyPath
)

$ErrorActionPreference = 'Stop'

$path = (Resolve-Path -LiteralPath $AssemblyPath).ProviderPath
$version = [Reflection.AssemblyName]::GetAssemblyName($path).Version
if ($version.Revision -ne 0) {
    throw "程序集版本 $version 的第四段必须为 0。"
}

return $version.ToString(3)
