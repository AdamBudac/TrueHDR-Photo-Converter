# Dot-source this script to activate the project-local developer toolchain (.tools/).
# Usage:  . .\scripts\use-tools-env.ps1

$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$toolsDir = Join-Path $repoRoot ".tools"
$dotnetDir = Join-Path $toolsDir "dotnet"
$cmakeBin = Join-Path $toolsDir "cmake\bin"
$ninjaDir = Join-Path $toolsDir "ninja"
$nasmDir = Join-Path $toolsDir "nasm"
$vcpkgDir = Join-Path $toolsDir "vcpkg"
$msvcDir = Join-Path $toolsDir "msvc"
$llvmDir = Join-Path $toolsDir "llvm"
$llvmBin = Join-Path $llvmDir "bin"

if (-not (Test-Path (Join-Path $dotnetDir "dotnet.exe"))) {
    throw "Local .NET 10 SDK not found at $dotnetDir. Run scripts/bootstrap-tools.ps1 first."
}
if (-not (Test-Path (Join-Path $msvcDir "setup_x64.bat"))) {
    throw "Local portable MSVC toolchain not found at $msvcDir. Run scripts/bootstrap-tools.ps1 first."
}

# Import MSVC + Windows 11 SDK environment from setup_x64.bat into this PowerShell session
$envDump = cmd /c "`"$msvcDir\VC\Auxiliary\Build\vcvarsall.bat`" amd64 && set"
foreach ($line in $envDump) {
    $eq = $line.IndexOf('=')
    if ($eq -gt 0) {
        $k = $line.Substring(0, $eq)
        $v = $line.Substring($eq + 1)
        if ($k -in @("PATH", "INCLUDE", "LIB", "LIBPATH", "VCToolsInstallDir", "VCToolsVersion",
                     "WindowsSdkDir", "WindowsSDKVersion", "WindowsSdkBinPath", "UniversalCRTSdkDir",
                     "UCRTVersion", "VisualStudioVersion", "VSCMD_VER")) {
            [Environment]::SetEnvironmentVariable($k, $v, "Process")
        }
    }
}

$env:DOTNET_ROOT = $dotnetDir
$env:DOTNET_MULTILEVEL_LOOKUP = "0"
$env:NUGET_PACKAGES = Join-Path $toolsDir "nuget"
$env:VCPKG_ROOT = $vcpkgDir
$env:VCPKG_DISABLE_METRICS = "1"
$env:VS170COMNTOOLS = (Join-Path $msvcDir "Common7\Tools") + "\"

$hasLlvm = Test-Path (Join-Path $llvmBin "clang-cl.exe")
if ($hasLlvm) {
    $env:LLVM_ROOT = $llvmDir
    $prepend = @($dotnetDir, $llvmBin, $cmakeBin, $ninjaDir, $nasmDir, $vcpkgDir) -join ";"
} else {
    $prepend = @($dotnetDir, $cmakeBin, $ninjaDir, $nasmDir, $vcpkgDir) -join ";"
}
$env:PATH = "$prepend;$env:PATH"

Write-Host "[TrueHDR] Local toolchain active:" -ForegroundColor Green
Write-Host "  dotnet   : $(& (Join-Path $dotnetDir 'dotnet.exe') --version)"
Write-Host "  cmake    : $((& (Join-Path $cmakeBin 'cmake.exe') --version | Select-Object -First 1))"
Write-Host "  vcpkg    : $vcpkgDir"
Write-Host "  msvc     : $msvcDir"
if ($hasLlvm) {
    Write-Host "  clang-cl : $((& (Join-Path $llvmBin 'clang-cl.exe') --version | Select-Object -First 1))"
} else {
    Write-Host "  clang-cl : (not bootstrapped - run scripts/bootstrap-tools.ps1 for hybrid LLVM builds)" -ForegroundColor Yellow
}
