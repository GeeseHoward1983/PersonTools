# Build the real WPF application, test error-code lookups, then gate every declared ConstString member.
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [ValidateRange(0, 100)][int]$MinimumMaintainability = 85
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$project = Join-Path $root 'PersonalTools.csproj'
$temp = Join-Path ([IO.Path]::GetTempPath()) ('PersonTools-ConstString-' + [Guid]::NewGuid().ToString('N'))
$utf8 = [Text.UTF8Encoding]::new($false)
New-Item -ItemType Directory -Path $temp | Out-Null

# Do not overwrite an application executable that the user may be running.
$outDir = '-p:OutDir=' + (Join-Path $temp 'app')
dotnet build $project -c $Configuration $outDir -v:q
if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
$inputJson = dotnet msbuild $project '-t:GenerateGlobalUsings,ResolveReferences' "-p:Configuration=$Configuration" $outDir '-getItem:Compile,ReferencePath' '-getProperty:DefineConstants,MSBuildToolsPath,TargetFramework,TargetPath,ProjectAssetsFile' -v:q
if ($LASTEXITCODE -ne 0) { throw 'Cannot read project inputs.' }
$inputFile = Join-Path $temp 'inputs.json'
[IO.File]::WriteAllLines($inputFile, [string[]]$inputJson, $utf8)
$properties = ($inputJson -join "`n" | ConvertFrom-Json).Properties
$roslyn = Join-Path $properties.MSBuildToolsPath 'Roslyn/bincore'
$assets = Get-Content -LiteralPath $properties.ProjectAssetsFile -Raw | ConvertFrom-Json
$package = $assets.libraries.PSObject.Properties | Where-Object { $_.Name -like 'Microsoft.CodeAnalysis.NetAnalyzers/*' } | Select-Object -First 1
if (!$package) { throw 'Microsoft.CodeAnalysis.NetAnalyzers is not restored.' }
$analyzer = foreach ($folder in $assets.packageFolders.PSObject.Properties.Name) {
    $candidate = Join-Path $folder ($package.Value.path + '/analyzers/dotnet/Microsoft.CodeAnalysis.NetAnalyzers.dll')
    if (Test-Path -LiteralPath $candidate) { $candidate; break }
}
if (!$analyzer) { throw 'Cannot find the .NET code metrics assembly.' }
$roslyn = [Security.SecurityElement]::Escape($roslyn)
$analyzer = [Security.SecurityElement]::Escape($analyzer)
$target = [Security.SecurityElement]::Escape($properties.TargetPath)
$runner = Join-Path $temp 'Checks.csproj'
[IO.File]::WriteAllText($runner, @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>$($properties.TargetFramework)</TargetFramework>
    <UseWPF>true</UseWPF>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="PersonalTools"><HintPath>$target</HintPath></Reference>
    <Reference Include="Microsoft.CodeAnalysis"><HintPath>$roslyn/Microsoft.CodeAnalysis.dll</HintPath></Reference>
    <Reference Include="Microsoft.CodeAnalysis.CSharp"><HintPath>$roslyn/Microsoft.CodeAnalysis.CSharp.dll</HintPath></Reference>
    <Reference Include="Microsoft.CodeAnalysis.NetAnalyzers"><HintPath>$analyzer</HintPath></Reference>
  </ItemGroup>
</Project>
"@, $utf8)
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'fixtures/ConstStringChecks.cs.txt') -Destination (Join-Path $temp 'Program.cs')
$report = Join-Path $temp 'metrics.json'
dotnet run --project $runner -c $Configuration -- $inputFile (Join-Path $root 'ConstString') "$MinimumMaintainability" $report
$result = $LASTEXITCODE
if (Test-Path -LiteralPath $report) { Write-Host "Report: $report" }
if ($result -ne 0) { throw 'ConstString checks failed.' }
