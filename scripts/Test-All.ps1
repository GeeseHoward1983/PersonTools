[CmdletBinding()]
param(
    [ValidateSet('Debug','Release')][string]$Configuration = 'Release',
    [switch]$WithWebView, [switch]$WithWord, [switch]$KeepArtifacts
)
$ErrorActionPreference = 'Stop'
$oldKeep = $env:PERSONTOOLS_KEEP_RUNNERS
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    if ($KeepArtifacts) { $env:PERSONTOOLS_KEEP_RUNNERS = '1' }
    & (Join-Path $PSScriptRoot 'Test-NuGetAssets.ps1')
    dotnet build PersonalTools.csproj -c $Configuration -v:minimal
    if ($LASTEXITCODE) { throw 'Application build failed.' }
    $checks = @('ProjectMetrics','PEParserMetrics','ELFAnalyzerMetrics','Utils','ConstString','UiWorkflows',
                'PEExportAndVersion','PEHeaderDescriptions','ELFUIHelper','MarkdownToWord','WordFieldUpdater')
    if ($WithWebView) { $checks += 'MarkdownToPdf' }
    foreach ($name in $checks) {
        $options = @{ Configuration = $Configuration }
        if ($WithWord -and $name -eq 'WordFieldUpdater') { $options.WithWord = $true }
        Write-Host "=== $name / $Configuration ==="
        & (Join-Path $PSScriptRoot "Test-$name.ps1") @options
        if ($LASTEXITCODE) { throw "$name failed ($LASTEXITCODE)" }
    }
} finally {
    $env:PERSONTOOLS_KEEP_RUNNERS = $oldKeep
    Pop-Location
}
