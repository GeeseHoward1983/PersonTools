# Gate hand-written declarations across the actual WPF build (all access levels).
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [ValidateRange(0, 100)][int]$MinimumMaintainability = 85,
    [string]$ReportPath
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$project = Join-Path $root 'PersonalTools.csproj'
$utf8 = [Text.UTF8Encoding]::new($false)
. (Join-Path $PSScriptRoot 'TestRunner.ps1')
$temp = New-TestRunner 'ProjectMetrics'

# Build (not just ResolveReferences) to include generated XAML partial declarations.
$inputJson = dotnet msbuild $project '-restore' '-t:Build' "-p:Configuration=$Configuration" `
    '-getItem:Compile,ReferencePath,Analyzer' `
    '-getProperty:DefineConstants,LangVersion,Nullable,OutputType,AllowUnsafeBlocks,MSBuildToolsPath,MSBuildProjectExtensionsPath' -v:q
if ($LASTEXITCODE -ne 0) { throw ($inputJson -join [Environment]::NewLine) }
$inputFile = Join-Path $temp 'inputs.json'
[IO.File]::WriteAllLines($inputFile, [string[]]$inputJson, $utf8)
$inputs = Get-Content -LiteralPath $inputFile -Raw -Encoding UTF8 | ConvertFrom-Json
$roslyn = Join-Path $inputs.Properties.MSBuildToolsPath 'Roslyn/bincore'
$analyzer = Get-MetricsAnalyzerPath (Join-Path $inputs.Properties.MSBuildProjectExtensionsPath 'project.assets.json')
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
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Project.Metrics.cs.txt') -Destination (Join-Path $temp 'Program.cs')
if (!$ReportPath) { $ReportPath = Join-Path $temp 'metrics.json' }
$ReportPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ReportPath)
dotnet run --project $runner -c $Configuration -- $inputFile $root "$MinimumMaintainability" $ReportPath
$exitCode = $LASTEXITCODE
if ((Split-Path -Parent $ReportPath) -ne $temp) { Write-Host "Report: $ReportPath" }
if ($exitCode -ne 0) { throw 'Metrics check failed.' }
Complete-TestRunner $temp
