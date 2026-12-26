# Gate declared analyzer members; optionally include fields and aggregate type scores.
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [ValidateRange(0, 100)][int]$MinimumMaintainability = 85,
    [Parameter(Mandatory)][ValidateSet('PEAnalyzer', 'ELFAnalyzer')][string]$SourceDirectory,
    [switch]$IncludeFieldsAndTypes
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$project = Join-Path $root 'PersonalTools.csproj'
$utf8 = [Text.UTF8Encoding]::new($false)
. (Join-Path $PSScriptRoot 'TestRunner.ps1')
$temp = New-TestRunner "$SourceDirectory-Metrics"
dotnet restore $project -v:q
if ($LASTEXITCODE -ne 0) { throw 'Project restore failed.' }
$inputJson = dotnet msbuild $project '-t:GenerateGlobalUsings,ResolveReferences' "-p:Configuration=$Configuration" '-getItem:Compile,ReferencePath' '-getProperty:DefineConstants,MSBuildToolsPath' -v:q
if ($LASTEXITCODE -ne 0) { throw 'Cannot read project inputs.' }
$inputFile = Join-Path $temp 'inputs.json'
[IO.File]::WriteAllLines($inputFile, [string[]]$inputJson, $utf8)
$inputs = Get-Content -LiteralPath $inputFile -Raw -Encoding UTF8 | ConvertFrom-Json
$roslyn = Join-Path $inputs.Properties.MSBuildToolsPath 'Roslyn/bincore'
$analyzer = Get-MetricsAnalyzerPath (Join-Path $root 'obj/project.assets.json')
$roslyn = [Security.SecurityElement]::Escape($roslyn)
$analyzer = [Security.SecurityElement]::Escape($analyzer)
$runner = Join-Path $temp 'Metrics.csproj'
[IO.File]::WriteAllText($runner, @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="Microsoft.CodeAnalysis"><HintPath>$roslyn/Microsoft.CodeAnalysis.dll</HintPath></Reference>
    <Reference Include="Microsoft.CodeAnalysis.CSharp"><HintPath>$roslyn/Microsoft.CodeAnalysis.CSharp.dll</HintPath></Reference>
    <Reference Include="Microsoft.CodeAnalysis.NetAnalyzers"><HintPath>$analyzer</HintPath></Reference>
  </ItemGroup>
</Project>
"@, $utf8)
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Analyzer.Metrics.cs.txt') -Destination (Join-Path $temp 'Program.cs')
$report = Join-Path $temp 'metrics.json'
$metricOptions = @()
if ($IncludeFieldsAndTypes) { $metricOptions += '--include-fields-and-types' }
dotnet run --project $runner -c $Configuration -- $inputFile (Join-Path $root $SourceDirectory) "$MinimumMaintainability" $report @metricOptions
if ($LASTEXITCODE -ne 0) { throw "Metrics check failed." }
Complete-TestRunner $temp
