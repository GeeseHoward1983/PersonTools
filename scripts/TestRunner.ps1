# Only a successful invocation may remove its own freshly created runner. On failure the
# printed directory is kept for diagnosis. Reports are outside the throwaway build tree.
function New-TestRunner([string]$Name) {
    $leaf = 'PersonTools-' + $Name + '-' + [Guid]::NewGuid().ToString('N')
    $path = Join-Path ([IO.Path]::GetTempPath()) $leaf
    $directory = New-Item -ItemType Directory -Path $path -ErrorAction Stop
    $script:ownedRunner = $directory.FullName
    Write-Host "Runner (retained on failure): $script:ownedRunner"
    return $script:ownedRunner
}

function Get-OwnedRunner([string]$Directory) {
    $root = (Get-Item -LiteralPath ([IO.Path]::GetTempPath())).FullName.TrimEnd('\','/')
    $item = Get-Item -LiteralPath $Directory -Force -ErrorAction Stop
    if (!$item.PSIsContainer -or $item.FullName -cne $script:ownedRunner -or
        $item.Parent.FullName.TrimEnd('\','/') -ne $root -or
        $item.Name -notmatch '^PersonTools-[a-zA-Z0-9-]+-[0-9a-f]{32}$' -or
        ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "Unowned test directory: $Directory" }
    return $item
}

function Test-RunnerContents([IO.DirectoryInfo]$Directory) {
    # Do not follow links, even on PowerShell versions that traverse directory junctions.
    $pending = [Collections.Generic.Stack[string]]::new()
    $pending.Push($Directory.FullName)
    while ($pending.Count) {
        foreach ($entry in (Get-ChildItem -LiteralPath $pending.Pop() -Force -ErrorAction Stop)) {
            if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) { Write-Warning "Runner contains a link: $entry"; return $false }
            if ($entry.PSIsContainer) { $pending.Push($entry.FullName) }
        }
    }
    return $true
}

function Complete-TestRunner([string]$Directory) {
    if ($env:PERSONTOOLS_KEEP_RUNNERS -eq '1') { return }
    $item = Get-OwnedRunner $Directory
    foreach ($file in (Get-ChildItem -LiteralPath $item.FullName -File -Filter '*metrics.json')) {
        if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected report link: $file" }
        $report = Join-Path $item.Parent.FullName ($item.Name + '-' + $file.Name)
        [IO.File]::Copy($file.FullName, $report, $false)
        Write-Host "Report: $report"
    }
    # WebView2 can release its profile lock shortly after the WPF runner exits. Retry
    # only transient I/O failures; never kill a browser process or broaden the target.
    for ($attempt = 0; ; $attempt++) {
        $item = Get-OwnedRunner $Directory
        try {
            if (!(Test-RunnerContents $item)) { return }
            Remove-Item -LiteralPath $item.FullName -Recurse -Force -ErrorAction Stop
            $script:ownedRunner = $null
            return
        } catch {
            if ($attempt -ge 10 -or $_.CategoryInfo.Reason -ne 'IOException') { throw }
            Start-Sleep -Milliseconds 300
        }
    }
}

function Get-MetricsAnalyzerPath([string]$AssetsFile) {
    # NuGet writes BOM-less UTF-8; Windows PowerShell otherwise uses the system ANSI code page.
    $assets = Get-Content -LiteralPath $AssetsFile -Raw -Encoding UTF8 | ConvertFrom-Json
    $package = $assets.libraries.PSObject.Properties | Where-Object { $_.Name -like 'Microsoft.CodeAnalysis.NetAnalyzers/*' } | Select-Object -First 1
    if (!$package) { throw "Microsoft.CodeAnalysis.NetAnalyzers is not restored in $AssetsFile." }
    foreach ($folder in $assets.packageFolders.PSObject.Properties.Name) {
        $candidate = Join-Path $folder ($package.Value.path + '/analyzers/dotnet/Microsoft.CodeAnalysis.NetAnalyzers.dll')
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return $candidate }
    }
    throw "Cannot find the .NET code metrics assembly in the package folders from $AssetsFile."
}
