# Keep test builds outside the WPF project's default Compile glob (including generated obj/*.cs).
param([ValidateSet('Release','Debug')][string]$Configuration='Release')
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project=Join-Path $root PersonalTools.csproj
$td=Join-Path ([IO.Path]::GetTempPath()) ('MarkdownChecks-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $td | Out-Null
dotnet build $project -c $Configuration -v:q
if ($LASTEXITCODE) { throw 'Main project build failed.' }
$inputs=dotnet msbuild $project -t:Compile "-p:Configuration=$Configuration" '-getItem:Compile,ReferencePath,Analyzer' '-getProperty:DefineConstants' -v:q
if ($LASTEXITCODE) { throw 'Cannot read project compilation inputs.' }
[IO.File]::WriteAllText("$td/inputs.json", ($inputs -join "`n"))
$probe=Join-Path $PSScriptRoot 'MarkdownToWord.Checks/Checks.csproj'
dotnet run --project $probe -c $Configuration "-p:BaseIntermediateOutputPath=$td/obj/" "-p:BaseOutputPath=$td/bin/" -- "$td/inputs.json" "$root/MarkdownToWord" "$td/metrics.json"
if ($LASTEXITCODE) { throw "Regression or metrics failed. Report: $td/metrics.json" }
Write-Host "Report: $td/metrics.json"