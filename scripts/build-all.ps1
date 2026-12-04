# One-command build & test script for TrueHDR Photo Converter (Windows Native C++23 + .NET 10 WinUI 3).
# Usage: pwsh -File .\scripts\build-all.ps1 [-Publish]

param(
    [switch]$Publish
)

$ErrorActionPreference = "Stop"
$repo = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
. (Join-Path $PSScriptRoot "use-tools-env.ps1")

$nativeDir = Join-Path $repo "native"
$srcDir = Join-Path $nativeDir "TrueHDRCore"
$buildDir = Join-Path $nativeDir "build"
$vcpkgInstalled = Join-Path $nativeDir "vcpkg_installed"

# 1. Install vcpkg native codec dependencies if not yet present
if (-not (Test-Path (Join-Path $vcpkgInstalled "x64-windows-portable\lib\libpng16.lib"))) {
    Push-Location $nativeDir
    & vcpkg install `
        --triplet=x64-windows-portable `
        --host-triplet=x64-windows-portable `
        --overlay-triplets="$nativeDir\triplets" `
        --overlay-ports="$nativeDir\vcpkg-overlays" `
        --x-install-root="$vcpkgInstalled"
    $rc = $LASTEXITCODE
    Pop-Location
    if ($rc -ne 0) { exit $rc }
}

# 2. Configure & build C++23 TrueHDRCore.dll + smoke test
$vcpkgToolchain = (Join-Path $repo ".tools\vcpkg\scripts\buildsystems\vcpkg.cmake") -replace '\\', '/'
$installedCmake = $vcpkgInstalled -replace '\\', '/'
& cmake -S $srcDir -B $buildDir -G Ninja `
    -DCMAKE_BUILD_TYPE=Release `
    "-DCMAKE_TOOLCHAIN_FILE=$vcpkgToolchain" `
    -DVCPKG_MANIFEST_MODE=OFF `
    "-DVCPKG_INSTALLED_DIR=$installedCmake" `
    -DVCPKG_TARGET_TRIPLET=x64-windows-portable
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& cmake --build $buildDir --parallel
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

# 3. Run C++23 native smoke test
& (Join-Path $buildDir "truehdr_core_test.exe")
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

# 4. Build & test .NET 10 WinUI 3 app + xUnit suite
& dotnet build (Join-Path $repo "src\TrueHDRPhotoConverter\TrueHDRPhotoConverter.csproj") -c Release -p:Platform=x64
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& dotnet test (Join-Path $repo "tests\TrueHDR.Core.Tests\TrueHDR.Core.Tests.csproj") -c Release -p:Platform=x64 --verbosity normal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

if ($Publish) {
    $distRoot = Join-Path $repo "dist"
    $distDir = Join-Path $distRoot "TrueHDRPhotoConverter"
    $csprojPath = Join-Path $repo "src\TrueHDRPhotoConverter\TrueHDRPhotoConverter.csproj"

    if (Test-Path $distDir) { Remove-Item $distDir -Recurse -Force }
    & dotnet publish $csprojPath `
        -c Release -r win-x64 -p:Platform=x64 --self-contained true -o $distDir
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    # Prune unused WindowsAppSDK locale MUI directories (keep only EN/SK/CZ) and stray debug symbols
    $keepLocales = @("en-us", "sk-sk", "cs-cz")
    Get-ChildItem $distDir -Directory | Where-Object {
        $_.Name -match '^[a-z]{2,3}(-[A-Za-z0-9]+)*$' -and ($keepLocales -notcontains $_.Name.ToLowerInvariant())
    } | Remove-Item -Recurse -Force
    Get-ChildItem $distDir -Recurse -File -Include *.pdb,*.xml | Remove-Item -Force -ErrorAction SilentlyContinue

    # Read app version from csproj and package a clean portable win-x64 release ZIP (with top-level folder)
    [xml]$csprojXml = Get-Content $csprojPath -Raw
    $appVersion = ($csprojXml.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1)
    if (-not $appVersion) { $appVersion = "0.0.0" }

    Get-ChildItem $distRoot -File -Filter "TrueHDRPhotoConverter-v*-win-x64.zip" -ErrorAction SilentlyContinue | Remove-Item -Force
    $zipPath = Join-Path $distRoot "TrueHDRPhotoConverter-v$appVersion-win-x64.zip"

    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $compLevel = if ([Enum]::IsDefined([System.IO.Compression.CompressionLevel], "SmallestSize")) {
        [System.IO.Compression.CompressionLevel]::SmallestSize
    } else {
        [System.IO.Compression.CompressionLevel]::Optimal
    }
    [System.IO.Compression.ZipFile]::CreateFromDirectory($distDir, $zipPath, $compLevel, $true)

    $files = Get-ChildItem $distDir -Recurse -File
    $mb = [math]::Round(($files | Measure-Object Length -Sum).Sum / 1MB, 2)
    $zipMb = [math]::Round((Get-Item $zipPath).Length / 1MB, 2)
    Write-Host "[TrueHDR] Published slim native Windows app -> $distDir ($($files.Count) files, $mb MB)" -ForegroundColor Green
    Write-Host "[TrueHDR] Packaged win-x64 release ZIP     -> $zipPath ($zipMb MB)" -ForegroundColor Green
}
