# MetaBloom Installer Build Script (no rename; keep default Setup.exe)

param(
    [switch]$Deploy = $false,
    [switch]$SkipBuild = $false,
    [switch]$WebInstaller = $false
)

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "MetaBloom Installer Build" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# -------------------------
# Configuration
# -------------------------
$Version     = "2.0.0"
$SourceDir   = "..\MetaBloom.AI.ArenaOverlay\bin\Release"
$NuspecFile  = "MetaBloom.nuspec"
$ReleasesDir = "Releases"

$BucketName  = "<YOUR_S3_BUCKET>"
$S3Path      = "s3://$BucketName/installers/"
$BaseUrl     = "https://$BucketName.s3.amazonaws.com/installers/"

# -------------------------
# Build (NuGet + Squirrel)
# -------------------------
if (-not $SkipBuild) {

    # Validate source dir
    if (!(Test-Path $SourceDir)) {
        Write-Host "ERROR: Build Release mode first:" -ForegroundColor Red
        Write-Host "  msbuild ..\MetaBloom-AI.sln /p:Configuration=Release" -ForegroundColor Yellow
        exit 1
    }

    # nuget.exe path (assume in PATH if not local)
    $nugetPath = if (Test-Path ".\nuget.exe") { ".\nuget.exe" } else { "nuget" }

    # Clean old artifacts
    Write-Host "Cleaning old files..." -ForegroundColor Yellow
    if (Test-Path $ReleasesDir) {
        Remove-Item "$ReleasesDir\*" -Force -Recurse -ErrorAction SilentlyContinue
    } else {
        New-Item -ItemType Directory -Path $ReleasesDir | Out-Null
    }
    Remove-Item "*.nupkg" -Force -ErrorAction SilentlyContinue

    # Create NuGet package
    Write-Host "Creating NuGet package..." -ForegroundColor Green
    & $nugetPath pack $NuspecFile -Version $Version -Properties Configuration=Release
    if ($LASTEXITCODE -ne 0) {
        Write-Host "ERROR: NuGet pack failed" -ForegroundColor Red
        exit 1
    }

    $nupkgFile = "MetaBloom.$Version.nupkg"
    if (!(Test-Path $nupkgFile)) {
        Write-Host "ERROR: NuGet package not found: $nupkgFile" -ForegroundColor Red
        exit 1
    }

    # Find Squirrel.exe
    Write-Host "Locating Squirrel.exe..." -ForegroundColor Gray
    $squirrelPath = Get-ChildItem -Path "$env:USERPROFILE\.nuget\packages\squirrel.windows" -Recurse -Filter "Squirrel.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $squirrelPath) {
        Write-Host "ERROR: Squirrel.exe not found. Install Squirrel.Windows NuGet package:" -ForegroundColor Red
        Write-Host "  dotnet add package Squirrel.Windows --version 2.0.1" -ForegroundColor Yellow
        exit 1
    }
    Write-Host "Found Squirrel at: $($squirrelPath.FullName)" -ForegroundColor Gray

    # Run Squirrel --releasify
    Write-Host "Creating Squirrel installer..." -ForegroundColor Green
    if ($WebInstaller) {
        Write-Host "  Mode: Web installer (downloads from S3)" -ForegroundColor Cyan
        & $squirrelPath.FullName --releasify $nupkgFile `
            --releaseDir $ReleasesDir `
            --no-msi `
            --baseUrl $BaseUrl
    } else {
        Write-Host "  Mode: Full installer (self-contained)" -ForegroundColor Cyan
        & $squirrelPath.FullName --releasify $nupkgFile `
            --releaseDir $ReleasesDir `
            --no-msi
    }

    if ($LASTEXITCODE -ne 0) {
        Write-Host "ERROR: Squirrel failed to create installer" -ForegroundColor Red
        Write-Host "Hints:" -ForegroundColor Yellow
        Write-Host "  - Antivirus may be locking files" -ForegroundColor Yellow
        Write-Host "  - Run PowerShell as Administrator" -ForegroundColor Yellow
        exit 1
    }

    # Wait for Setup.exe to be fully written and readable
    $defaultSetup = Join-Path $ReleasesDir "Setup.exe"
    $attempts = 0
    while ($attempts -lt 40) {
        if (Test-Path $defaultSetup) {
            try {
                $fs = [System.IO.File]::Open($defaultSetup, 'Open', 'Read', 'Read')
                $fs.Close()
                break
            } catch {
                Start-Sleep -Milliseconds 250
            }
        } else {
            Start-Sleep -Milliseconds 250
        }
        $attempts++
    }
    if (!(Test-Path $defaultSetup)) {
        Write-Host "ERROR: Setup.exe was not created" -ForegroundColor Red
        exit 1
    }

    # Unblock (if Windows marked as downloaded)
    try { Unblock-File -LiteralPath $defaultSetup -ErrorAction SilentlyContinue } catch {}

    # Report sizes
    $setupSize = [math]::Round((Get-Item $defaultSetup).Length / 1MB, 2)
    $fullPkg   = Get-ChildItem -Path $ReleasesDir -Filter "*-full.nupkg" | Select-Object -First 1
    if (-not $fullPkg) {
        # Fallback to any .nupkg in Releases
        $fullPkg = Get-ChildItem -Path $ReleasesDir -Filter "*.nupkg" | Select-Object -First 1
    }
    $nupkgSize = if ($fullPkg) { [math]::Round($fullPkg.Length / 1MB, 2) } else { 0 }

    Write-Host ""
    Write-Host "Build Complete!" -ForegroundColor Green
    Write-Host "  Setup: Setup.exe ($setupSize MB)" -ForegroundColor White
    if ($fullPkg) {
        Write-Host "  Package: $($fullPkg.Name) ($nupkgSize MB)" -ForegroundColor White
    }
    Write-Host ""
}

# -------------------------
# Deploy to S3
# -------------------------
if ($Deploy) {
    Write-Host "Deploying to S3..." -ForegroundColor Cyan

    $awsCli = Get-Command aws -ErrorAction SilentlyContinue
    if (-not $awsCli) {
        Write-Host "ERROR: AWS CLI not found" -ForegroundColor Red
        exit 1
    }

    # Re-check readability in case AV grabbed it again
    $defaultSetup = Join-Path $ReleasesDir "Setup.exe"
    $attempts = 0
    while ($attempts -lt 40) {
        try {
            $fs = [System.IO.File]::Open($defaultSetup, 'Open', 'Read', 'Read')
            $fs.Close()
            break
        } catch {
            Start-Sleep -Milliseconds 250
            $attempts++
        }
    }
    if ($attempts -ge 40) {
        Write-Host "WARNING: Setup.exe still appears locked; attempting upload anyway..." -ForegroundColor Yellow
    }

    Write-Host "  Uploading all artifacts from Releases folder..." -ForegroundColor Gray

    # Upload Setup.exe
    if (Test-Path "$ReleasesDir\Setup.exe") {
        Write-Host "    - Setup.exe" -ForegroundColor Gray
        aws s3 cp "$ReleasesDir\Setup.exe" "$S3Path" --only-show-errors
    } else {
        Write-Host "WARNING: Setup.exe not found; skipping" -ForegroundColor Yellow
    }

    # Upload all nupkgs (full and deltas if present)
    $nupkgs = Get-ChildItem -Path $ReleasesDir -Filter "*.nupkg" -ErrorAction SilentlyContinue
    foreach ($pkg in $nupkgs) {
        Write-Host "    - $($pkg.Name)" -ForegroundColor Gray
        aws s3 cp $pkg.FullName "$S3Path" --only-show-errors
    }

    # Upload RELEASES
    if (Test-Path "$ReleasesDir\RELEASES") {
        Write-Host "    - RELEASES" -ForegroundColor Gray
        aws s3 cp "$ReleasesDir\RELEASES" "$S3Path" --only-show-errors
    } else {
        Write-Host "WARNING: RELEASES not found; web installer clients may fail" -ForegroundColor Yellow
    }

    Write-Host ""
    Write-Host "Deployment Complete!" -ForegroundColor Green
    Write-Host "  Download URL: $($BaseUrl)Setup.exe" -ForegroundColor Cyan
    Write-Host ""
}

Write-Host "Done!" -ForegroundColor Green
