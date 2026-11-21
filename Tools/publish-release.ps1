<#
  Builds a release download: a self-contained, single-file app plus the player template, sample
  players, user guide (with its screenshots) and a portable marker, so it runs without installing .NET
  and keeps its data beside the app.

    pwsh -File Tools/publish-release.ps1                          # Windows: .zip in <project>/dist
    pwsh -File Tools/publish-release.ps1 -Runtime linux-x64       # Linux: .tar.gz
    pwsh -File Tools/publish-release.ps1 -Runtime osx-arm64       # Mac (Apple silicon): .tar.gz
    pwsh -File Tools/publish-release.ps1 -Runtime osx-x64         # Mac (Intel): .tar.gz
    pwsh -File Tools/publish-release.ps1 -Runtime linux-x64 -NoZip   # stage only, e.g. for a smoke test

  Windows downloads are .zip; Mac and Linux downloads are .tar.gz, because a .zip made on Windows
  loses the "executable" permission those systems need. Build Mac downloads on a Mac (the .NET SDK
  then ad-hoc signs the app, which Apple silicon requires). Each download gets a .sha256 file.

  Works in Windows PowerShell 5.1 and PowerShell 7. Used by "Publish Release.bat" and the
  GitHub release workflow, so a local build and a CI build are identical.
#>
param(
    [string]$Runtime = "win-x64",
    [string]$OutDir = "",
    [switch]$NoZip,
    [switch]$ReadyToRun
)
$ErrorActionPreference = "Stop"

$projectDir = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $projectDir "eFootballProgressionPlanner.csproj"
if (-not $OutDir) { $OutDir = Join-Path $projectDir "dist" }

[xml]$xml = Get-Content -LiteralPath $csproj
$version = ($xml.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ } | Select-Object -First 1)
if (-not $version) { throw "No <Version> found in $csproj" }

$name = "ProgressionPlanner-$version-$Runtime"
$publishDir = Join-Path $OutDir "publish-$Runtime"
$stageRoot = Join-Path $OutDir "stage-$Runtime"
$stage = Join-Path $stageRoot "ProgressionPlanner"
$targetIsWindows = $Runtime -like "win-*"
# Windows PowerShell 5.1 has no $IsWindows (and only runs on Windows)
$hostIsWindows = ($PSVersionTable.PSVersion.Major -lt 6) -or $IsWindows
$zip = Join-Path $OutDir ($(if ($targetIsWindows) { "$name.zip" } else { "$name.tar.gz" }))

Write-Host "Publishing Progression Planner $version for $Runtime ..."
foreach ($d in @($publishDir, $stageRoot)) { if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force } }
New-Item -ItemType Directory -Force -Path $OutDir, $stage | Out-Null

$pubArgs = @(
    "publish", $csproj,
    "-c", "Release",
    "-r", $Runtime,
    "--self-contained", "true",
    "-o", $publishDir,
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-p:EnableCompressionInSingleFile=true",
    "-p:PublishTrimmed=false",
    "-p:DebugType=none",
    "-p:DebugSymbols=false",
    ("-p:PublishReadyToRun=" + ([bool]$ReadyToRun).ToString().ToLowerInvariant()),
    "-nologo"
)
& dotnet @pubArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }

# The app: one exe (Windows) or one binary (Linux/mac), renamed to a friendly name.
$built = Join-Path $publishDir ($(if ($targetIsWindows) { "eFootballProgressionPlanner.exe" } else { "eFootballProgressionPlanner" }))
$exeName = $(if ($targetIsWindows) { "ProgressionPlanner.exe" } else { "ProgressionPlanner" })
Copy-Item -LiteralPath $built -Destination (Join-Path $stage $exeName)
# Anything else publish left beside the exe (should be nothing but the templates) except .pdb
Get-ChildItem -LiteralPath $publishDir -File | Where-Object {
    $_.FullName -ne $built -and $_.Extension -ne ".pdb"
} | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $stage }

# Templates, user guide, start notes, empty Imports, portable marker
Copy-Item -LiteralPath (Join-Path $projectDir "Templates") -Destination (Join-Path $stage "Templates") -Recurse
Remove-Item -LiteralPath (Join-Path $stage "Templates/make_player_template.py") -ErrorAction SilentlyContinue
# Markdown for users (UTF-8, no BOM)
function Copy-UserMarkdown([string]$src, [string]$dest) {
    $text = [System.IO.File]::ReadAllText($src)
    [System.IO.File]::WriteAllText($dest, $text, (New-Object System.Text.UTF8Encoding($false)))
}
Copy-UserMarkdown (Join-Path $projectDir "README.md") (Join-Path $stage "README.md")
# README screenshots, at the same relative path, so the guide shows its pictures offline in any
# Markdown viewer (about 0.3 MB of PNGs; the developer docs in Docs/ stay out).
$readmeImages = Join-Path $projectDir "Docs/images"
if (Test-Path -LiteralPath $readmeImages) {
    New-Item -ItemType Directory -Force -Path (Join-Path $stage "Docs") | Out-Null
    Copy-Item -LiteralPath $readmeImages -Destination (Join-Path $stage "Docs/images") -Recurse
}
# The plain-English guide the README links to, plus the two pages it cites for its evidence
foreach ($doc in @("HOW_IT_WORKS.md", "SOURCES_LEDGER.md", "TEAM_PLAYSTYLES.md")) {
    $src = Join-Path $projectDir "Docs/$doc"
    if (Test-Path -LiteralPath $src) {
        New-Item -ItemType Directory -Force -Path (Join-Path $stage "Docs") | Out-Null
        Copy-UserMarkdown $src (Join-Path $stage "Docs/$doc")
    }
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "HOW TO START.txt") -Destination (Join-Path $stage "HOW TO START.txt")
New-Item -ItemType Directory -Force -Path (Join-Path $stage "Imports") | Out-Null
Set-Content -LiteralPath (Join-Path $stage "Imports/Put your player files here.txt") -Encoding UTF8 -Value @(
    "Save your player file(s) here (.xlsx, .ods, .xls or .csv).",
    "The newest one loads when the app starts. Start from Templates/Player template.xlsx.")
Set-Content -LiteralPath (Join-Path $stage "portable.txt") -Encoding UTF8 -Value @(
    "This file tells Progression Planner it is a released (portable) copy:",
    "it keeps Imports, Exports, Settings and PlannerData in this folder, next to the app.",
    "Delete it only if you want the app to look for an 'efp' data folder instead.")
if (Test-Path -LiteralPath (Join-Path $projectDir "LICENSE")) {
    Copy-Item -LiteralPath (Join-Path $projectDir "LICENSE") -Destination (Join-Path $stage "LICENSE.txt")
}

if (-not $targetIsWindows -and -not $hostIsWindows) {
    # Make sure the app is executable inside the archive (tar keeps the permission)
    & chmod +x (Join-Path $stage $exeName)
    if ($LASTEXITCODE -ne 0) { throw "chmod failed ($LASTEXITCODE)" }
}

if (-not $NoZip) {
    if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
    if ($targetIsWindows) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [System.IO.Compression.ZipFile]::CreateFromDirectory($stageRoot, $zip,
            [System.IO.Compression.CompressionLevel]::Optimal, $false)
    } else {
        if ($hostIsWindows) {
            throw "Build Mac/Linux downloads on Mac or Linux, so the app keeps its executable permission."
        }
        & tar -czf $zip -C $stageRoot "ProgressionPlanner"
        if ($LASTEXITCODE -ne 0) { throw "tar failed ($LASTEXITCODE)" }
    }
    # Checksum file next to the download ("<hash>  <file name>", the format sha256sum -c expects)
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$zip.sha256" -Encoding ascii -Value "$hash  $(Split-Path -Leaf $zip)"
    $mb = [math]::Round((Get-Item -LiteralPath $zip).Length / 1MB, 1)
    Write-Host "Created $zip ($mb MB), SHA-256 $hash"
} else {
    Write-Host "Staged in $stage"
}
