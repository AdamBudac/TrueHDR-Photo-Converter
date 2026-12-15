# Bootstraps all C# (.NET 10 + WinUI 3) and C++23 (MSVC + LLVM/clang-cl + Win11 SDK + vcpkg + CMake + Ninja + NASM)
# developer dependencies locally inside <repo>/.tools/ without global Visual Studio installation.
# Automatically removes installer archives after extraction and prunes unused LLVM tools/dev-libs (~5 GB saved).
# Usage:
#   pwsh -File .\scripts\bootstrap-tools.ps1
#   pwsh -File .\scripts\bootstrap-tools.ps1 -CleanCaches   # Also removes vcpkg buildtrees/packages/downloads caches

param(
    [switch]$CleanCaches
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$toolsDir = Join-Path $repoRoot ".tools"
$dlDir = Join-Path $toolsDir "_downloads"
New-Item -ItemType Directory -Path $toolsDir -Force | Out-Null

function Ensure-DownloadDir {
    if (-not (Test-Path $dlDir)) {
        New-Item -ItemType Directory -Path $dlDir -Force | Out-Null
    }
}

function Get-PathSizeBytes([string]$path) {
    if (-not (Test-Path $path)) { return [int64]0 }
    $item = Get-Item $path -Force -ErrorAction SilentlyContinue
    if (-not $item) { return [int64]0 }
    if (-not $item.PSIsContainer) { return [int64]$item.Length }
    $sum = [int64]0
    foreach ($f in (Get-ChildItem $path -Recurse -File -Force -ErrorAction SilentlyContinue)) {
        $sum += $f.Length
    }
    return $sum
}

function Remove-PrunedPath([string]$path) {
    if (-not (Test-Path $path)) { return [int64]0 }
    $bytes = Get-PathSizeBytes $path
    Remove-Item $path -Recurse -Force -ErrorAction SilentlyContinue
    return $bytes
}

function Prune-PortableLlvm([string]$llvmRoot) {
    $binDir = Join-Path $llvmRoot "bin"
    if (-not (Test-Path (Join-Path $binDir "clang-cl.exe"))) { return [int64]0 }

    $reclaimed = [int64]0
    # Keep only the 8 compiler/linker/archiver/resource tools used by clang-cl + vcpkg + CMake builds
    $keepBins = @(
        "clang-cl.exe", "lld-link.exe", "llvm-lib.exe", "llvm-ar.exe",
        "llvm-rc.exe", "llvm-mt.exe", "llvm-ranlib.exe", "llvm-nm.exe"
    )
    foreach ($item in (Get-ChildItem $binDir -Force -ErrorAction SilentlyContinue)) {
        if ($keepBins -notcontains $item.Name.ToLowerInvariant()) {
            $reclaimed += Remove-PrunedPath $item.FullName
        }
    }

    # In lib/, keep only clang/ (compiler intrinsic headers like immintrin.h/avx512*.h and clang_rt builtins)
    $libDir = Join-Path $llvmRoot "lib"
    if (Test-Path $libDir) {
        foreach ($item in (Get-ChildItem $libDir -Force -ErrorAction SilentlyContinue)) {
            if ($item.Name.ToLowerInvariant() -ne "clang") {
                $reclaimed += Remove-PrunedPath $item.FullName
            }
        }
    }

    # Drop LLVM/Clang C++ compiler-development headers and unused helper folders
    foreach ($unused in @("include", "libexec", "share")) {
        $reclaimed += Remove-PrunedPath (Join-Path $llvmRoot $unused)
    }

    return $reclaimed
}

function Get-LatestReleaseAsset([string]$repo, [string]$pattern) {
    $rel = Invoke-RestMethod -Uri "https://api.github.com/repos/$repo/releases/latest" -Headers @{ "User-Agent" = "TrueHDR-Bootstrap" }
    $asset = $rel.assets | Where-Object { $_.name -match $pattern } | Select-Object -First 1
    if (-not $asset) { throw "No asset matching '$pattern' in $repo ($($rel.tag_name))" }
    return @{ tag = $rel.tag_name; name = $asset.name; url = $asset.browser_download_url }
}

# 1. .NET 10 SDK
$dotnetDir = Join-Path $toolsDir "dotnet"
if (-not (Test-Path (Join-Path $dotnetDir "dotnet.exe"))) {
    $installScript = Join-Path $toolsDir "dotnet-install.ps1"
    Invoke-WebRequest -Uri "https://dot.net/v1/dotnet-install.ps1" -OutFile $installScript -UseBasicParsing
    & $installScript -Channel 10.0 -InstallDir $dotnetDir -NoPath
}

# 2. CMake
if (-not (Test-Path (Join-Path $toolsDir "cmake\bin\cmake.exe"))) {
    Ensure-DownloadDir
    $a = Get-LatestReleaseAsset "Kitware/CMake" "cmake-.*-windows-x86_64\.zip$"
    $zip = Join-Path $dlDir $a.name
    Invoke-WebRequest -Uri $a.url -OutFile $zip -UseBasicParsing
    $tmp = Join-Path $dlDir "cmake_ext"
    if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
    Expand-Archive -Path $zip -DestinationPath $tmp -Force
    $inner = Get-ChildItem $tmp -Directory | Select-Object -First 1
    Move-Item $inner.FullName (Join-Path $toolsDir "cmake") -Force
}

# 3. Ninja
if (-not (Test-Path (Join-Path $toolsDir "ninja\ninja.exe"))) {
    Ensure-DownloadDir
    $a = Get-LatestReleaseAsset "ninja-build/ninja" "ninja-win\.zip$"
    $zip = Join-Path $dlDir $a.name
    Invoke-WebRequest -Uri $a.url -OutFile $zip -UseBasicParsing
    Expand-Archive -Path $zip -DestinationPath (Join-Path $toolsDir "ninja") -Force
}

# 4. NASM
if (-not (Test-Path (Join-Path $toolsDir "nasm\nasm.exe"))) {
    Ensure-DownloadDir
    $nasmVer = "2.16.03"
    $zip = Join-Path $dlDir "nasm-$nasmVer-win64.zip"
    Invoke-WebRequest -Uri "https://www.nasm.us/pub/nasm/releasebuilds/$nasmVer/win64/nasm-$nasmVer-win64.zip" -OutFile $zip -UseBasicParsing
    $tmp = Join-Path $dlDir "nasm_ext"
    if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
    Expand-Archive -Path $zip -DestinationPath $tmp -Force
    $inner = Get-ChildItem $tmp -Directory | Select-Object -First 1
    Move-Item $inner.FullName (Join-Path $toolsDir "nasm") -Force
}

# 5. Portable MSVC 14.44 + Windows 11 SDK 26100
$msvcDir = Join-Path $toolsDir "msvc"
if (-not (Test-Path (Join-Path $msvcDir "setup_x64.bat"))) {
    $scriptPath = Join-Path $toolsDir "portable-msvc.py"
    if (-not (Test-Path $scriptPath)) {
        Invoke-WebRequest -Uri "https://gist.githubusercontent.com/mmozeiko/7f3162ec2988e81e56d5c4e22cde9977/raw/portable-msvc.py" -OutFile $scriptPath -UseBasicParsing
    }
    Push-Location $toolsDir
    python $scriptPath --accept-license --msvc-version 14.44 --sdk-version 26100 --host x64 --target x64
    Pop-Location
}

# Ensure vcpkg-compatible VC/Auxiliary/Build & Common7/Tools shims exist
$auxDir = Join-Path $msvcDir "VC\Auxiliary\Build"
$commonToolsDir = Join-Path $msvcDir "Common7\Tools"
New-Item -ItemType Directory -Path $auxDir -Force | Out-Null
New-Item -ItemType Directory -Path $commonToolsDir -Force | Out-Null
$vcVer = (Get-ChildItem (Join-Path $msvcDir "VC\Tools\MSVC") -Directory | Select-Object -First 1).Name
Set-Content -Path (Join-Path $auxDir "Microsoft.VCToolsVersion.default.txt") -Value $vcVer -Encoding Ascii
Set-Content -Path (Join-Path $auxDir "vcvarsall.bat") -Encoding Ascii -Value @'
@echo off
call "%~dp0..\..\..\setup_x64.bat"
set "WindowsSdkDir=%~dp0..\..\..\Windows Kits\10\"
set "UniversalCRTSdkDir=%~dp0..\..\..\Windows Kits\10\"
set "UCRTVersion=10.0.26100.0"
set "VisualStudioVersion=17.0"
set "VSCMD_VER=17.14.0"
'@
Set-Content -Path (Join-Path $auxDir "vcvars64.bat") -Encoding Ascii -Value ("@echo off`r`ncall `"%~dp0vcvarsall.bat`" amd64 %*")
Set-Content -Path (Join-Path $commonToolsDir "VsDevCmd.bat") -Encoding Ascii -Value '@echo off'

# 6. Portable LLVM/Clang (clang-cl + lld-link + llvm-lib for Highway/SIMD codecs & TrueHDRCore.dll)
# Note: Use .tar.xz (not .tar.zst) because LLVM compresses .tar.zst with --long=31, exceeding Windows bsdtar's 128 MB zstd window limit.
$llvmDir = Join-Path $toolsDir "llvm"
if (-not (Test-Path (Join-Path $llvmDir "bin\clang-cl.exe"))) {
    Ensure-DownloadDir
    $a = Get-LatestReleaseAsset "llvm/llvm-project" "^clang\+llvm-.*-x86_64-pc-windows-msvc\.tar\.xz$"
    $archive = Join-Path $dlDir $a.name
    if (-not (Test-Path $archive)) {
        Write-Host "[TrueHDR] Downloading portable LLVM $($a.tag) ($($a.name))..." -ForegroundColor Cyan
        Invoke-WebRequest -Uri $a.url -OutFile $archive -UseBasicParsing
    }
    $tmp = Join-Path $dlDir "llvm_ext"
    if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
    New-Item -ItemType Directory -Path $tmp -Force | Out-Null
    Write-Host "[TrueHDR] Extracting portable LLVM to $llvmDir..." -ForegroundColor Cyan
    & tar.exe -xf $archive -C $tmp
    if ($LASTEXITCODE -ne 0) { throw "Failed to extract $archive via tar.exe (exit $LASTEXITCODE)" }
    if (Test-Path $llvmDir) { Remove-Item $llvmDir -Recurse -Force }
    if (Test-Path (Join-Path $tmp "bin\clang-cl.exe")) {
        Move-Item $tmp $llvmDir -Force
    } else {
        $inner = Get-ChildItem $tmp -Directory | Select-Object -First 1
        if (-not $inner -or -not (Test-Path (Join-Path $inner.FullName "bin\clang-cl.exe"))) {
            throw "Extracted LLVM archive did not contain bin\clang-cl.exe"
        }
        Move-Item $inner.FullName $llvmDir -Force
        Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
    }
}

# 7. vcpkg
$vcpkgDir = Join-Path $toolsDir "vcpkg"
if (-not (Test-Path (Join-Path $vcpkgDir "vcpkg.exe"))) {
    if (-not (Test-Path $vcpkgDir)) {
        git clone --depth 1 https://github.com/microsoft/vcpkg.git $vcpkgDir
    }
    & (Join-Path $vcpkgDir "bootstrap-vcpkg.bat") -disableMetrics
}

# 8. Always clean extracted installer archives and prune unused LLVM tools/dev-libs
$reclaimedBytes = [int64]0
$reclaimedBytes += Prune-PortableLlvm $llvmDir
$reclaimedBytes += Remove-PrunedPath $dlDir
$reclaimedBytes += Remove-PrunedPath (Join-Path $toolsDir "downloads")
$reclaimedBytes += Remove-PrunedPath (Join-Path $toolsDir "dotnet-install.ps1")

if ($CleanCaches) {
    $reclaimedBytes += Remove-PrunedPath (Join-Path $vcpkgDir "buildtrees")
    $reclaimedBytes += Remove-PrunedPath (Join-Path $vcpkgDir "packages")
    $reclaimedBytes += Remove-PrunedPath (Join-Path $vcpkgDir "downloads")
}

if ($reclaimedBytes -gt 0) {
    $reclaimedMb = [math]::Round($reclaimedBytes / 1MB, 1)
    Write-Host "[TrueHDR] Reclaimed $reclaimedMb MB of temporary toolchain archives/caches." -ForegroundColor Cyan
}
$toolsGb = [math]::Round((Get-PathSizeBytes $toolsDir) / 1GB, 2)
Write-Host "[TrueHDR] Bootstrap complete (.tools/ size: $toolsGb GB)! Run: . .\scripts\use-tools-env.ps1" -ForegroundColor Green
