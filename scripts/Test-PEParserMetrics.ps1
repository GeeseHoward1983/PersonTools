# Gate all declared PEAnalyzer types and members, including private fields and accessors.
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [ValidateRange(0, 100)][int]$MinimumMaintainability = 85
)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'Test-AnalyzerMetrics.ps1') -SourceDirectory PEAnalyzer -IncludeFieldsAndTypes @PSBoundParameters
