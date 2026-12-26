# Builds a temporary STA runner that exercises the real WPF assembly without opening dialogs.
[CmdletBinding()]
param([ValidateSet('Debug', 'Release')][string]$Configuration = 'Release')
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$project = Join-Path $root 'PersonalTools.csproj'
. (Join-Path $PSScriptRoot 'TestRunner.ps1')
$temp = New-TestRunner 'UiWorkflows'
$path = [Security.SecurityElement]::Escape($project)
$runner = Join-Path $temp 'Checks.csproj'
[IO.File]::WriteAllText($runner, @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0-windows7.0</TargetFramework>
    <UseWPF>true</UseWPF>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup><ProjectReference Include="$path" /></ItemGroup>
</Project>
"@)
Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'fixtures') -Filter 'Ui*Regression.cs.txt' -File | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $temp $_.BaseName)
}
dotnet run --project $runner -c $Configuration
if ($LASTEXITCODE -ne 0) { throw 'UI workflow checks failed.' }
Complete-TestRunner $temp
