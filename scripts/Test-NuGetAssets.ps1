# Offline regression for Windows PowerShell 5.1 and PowerShell 7.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'TestRunner.ps1')
$temp = New-TestRunner 'NuGetAssets'
$cache = Join-Path $temp 'NuGet 缓存'
$package = 'microsoft.codeanalysis.netanalyzers/1.0.0'
$directory = Join-Path $cache "$package/analyzers/dotnet"
[void][IO.Directory]::CreateDirectory($directory)
$expected = Join-Path $directory 'Microsoft.CodeAnalysis.NetAnalyzers.dll'
[IO.File]::WriteAllText($expected, '')

$folders = [ordered]@{}
$folders[(Join-Path $temp 'empty')] = @{}
$folders[$cache] = @{}
$json = @{
    libraries = @{ 'Microsoft.CodeAnalysis.NetAnalyzers/1.0.0' = @{ path = $package } }
    packageFolders = $folders
} | ConvertTo-Json -Depth 4
$assetsFile = Join-Path $temp 'project.assets.json'
[IO.File]::WriteAllText($assetsFile, $json, [Text.UTF8Encoding]::new($false))
$actual = Get-MetricsAnalyzerPath $assetsFile
if ($actual -cne $expected) { throw "Expected analyzer at '$expected', got '$actual'." }
Write-Host "PASS: UTF-8 NuGet package folders (PowerShell $($PSVersionTable.PSVersion))."
Complete-TestRunner $temp
