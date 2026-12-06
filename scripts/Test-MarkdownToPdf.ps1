# Exercises the real WPF preview, WebView2 PDF export and Windows PDF renderer.
[CmdletBinding()]
param([ValidateSet('Release', 'Debug')][string]$Configuration = 'Release')
$ErrorActionPreference = 'Stop'
$project = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../PersonalTools.csproj'))
$temp = Join-Path ([IO.Path]::GetTempPath()) ('MarkdownPdfChecks-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($temp)
$path = [Security.SecurityElement]::Escape($project)
$runner = Join-Path $temp 'Checks.csproj'
[IO.File]::WriteAllText($runner, @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0-windows10.0.19041.0</TargetFramework>
    <UseWPF>true</UseWPF><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup><ProjectReference Include="$path" /></ItemGroup>
</Project>
"@)
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'fixtures/MarkdownPdfRegression.cs.txt') -Destination (Join-Path $temp 'Program.cs')
dotnet run --project $runner -c $Configuration -- $temp
if ($LASTEXITCODE -ne 0) { throw "Markdown PDF regression failed. Artifacts: $temp" }
Write-Host "Artifacts: $temp"
