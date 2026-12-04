# Builds a temporary STA runner that exercises the real WPF assembly without opening dialogs.
[CmdletBinding()]
param([ValidateSet('Debug', 'Release')][string]$Configuration = 'Release')
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$project = Join-Path $root 'PersonalTools.csproj'
$temp = Join-Path ([IO.Path]::GetTempPath()) ('PersonTools-UiWorkflows-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($temp)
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
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'fixtures/UiWorkflowRegression.cs.txt') -Destination (Join-Path $temp 'Program.cs')
dotnet run --project $runner -c $Configuration
if ($LASTEXITCODE -ne 0) { throw 'UI workflow checks failed.' }
