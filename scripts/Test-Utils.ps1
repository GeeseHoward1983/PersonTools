# Gate all declared Utils types and members.
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [ValidateRange(0, 100)][int]$MinimumMaintainability = 85,
    [switch]$MetricsOnly
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$project = Join-Path $root 'PersonalTools.csproj'
$utf8 = [Text.UTF8Encoding]::new($false)
. (Join-Path $PSScriptRoot 'TestRunner.ps1')
$temp = New-TestRunner 'Utils'
dotnet restore $project -v:q
if ($LASTEXITCODE -ne 0) { throw 'Project restore failed.' }
$inputJson = dotnet msbuild $project '-t:GenerateGlobalUsings,ResolveReferences' "-p:Configuration=$Configuration" '-getItem:Compile,ReferencePath' '-getProperty:DefineConstants,LangVersion,MSBuildToolsPath' -v:q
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
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Utils.Metrics.cs.txt') -Destination (Join-Path $temp 'Program.cs')
$report = Join-Path $temp 'metrics.json'
dotnet run --project $runner -c $Configuration -- $inputFile (Join-Path $root 'Utils') "$MinimumMaintainability" $report
if ($LASTEXITCODE -ne 0) { throw "Metrics check failed." }

if ($MetricsOnly) { Complete-TestRunner $temp; return }
$regressionDir = Join-Path $temp 'regression'
New-Item -ItemType Directory -Path $regressionDir | Out-Null
$regression = Join-Path $regressionDir 'Regression.csproj'
$sourceRoot = [Security.SecurityElement]::Escape($root)
[IO.File]::WriteAllText($regression, @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0-windows7.0</TargetFramework><UseWPF>true</UseWPF>
    <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="$sourceRoot/Utils/**/*.cs" />
    <Compile Include="$sourceRoot/Enums/LanguageType.cs" />
  </ItemGroup>
</Project>
"@, $utf8)
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Utils.Regression.cs.txt') -Destination (Join-Path $regressionDir 'Program.cs')
dotnet run --project $regression -c $Configuration
if ($LASTEXITCODE -ne 0) { throw 'Utils regression failed.' }
Complete-TestRunner $temp
