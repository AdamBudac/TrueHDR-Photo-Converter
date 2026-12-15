<#
.SYNOPSIS
    Captures authentic Windows 11 screenshots of TrueHDRPhotoConverter.exe
    for EN / SK / CZ languages in both Dark and Light themes into web/assets/.

.DESCRIPTION
    Temporarily uses a portable data/ folder inside dist/TrueHDRPhotoConverter/
    (backing up and restoring any existing data/ folder automatically) so user
    %APPDATA% settings are never touched and no personal paths appear in screenshots.

.EXAMPLE
    pwsh -File .\scripts\capture-web-screenshots.ps1
#>
[CmdletBinding()]
param(
    [string[]]$Languages = @("en", "sk", "cs"),
    [string[]]$Themes = @("dark", "light"),
    [int]$RenderWaitMs = 2200
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$distDir  = Join-Path $repoRoot "dist\TrueHDRPhotoConverter"
$exePath  = Join-Path $distDir "TrueHDRPhotoConverter.exe"
$outDir   = Join-Path $repoRoot "web\assets"

if (-not (Test-Path $exePath)) {
    throw "Executable not found at '$exePath'. Run 'pwsh -File .\scripts\build-all.ps1 -Publish' first."
}

$running = Get-Process -Name "TrueHDRPhotoConverter" -ErrorAction SilentlyContinue
if ($running) {
    throw "TrueHDRPhotoConverter.exe is currently running. Please close it before capturing screenshots."
}

New-Item -ItemType Directory -Path $outDir -Force | Out-Null

Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;

public static class WinCapture {
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
    public const uint PW_RENDERFULLCONTENT = 0x00000002;
    public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_SHOWWINDOW = 0x0040;

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
}
"@

# Enable Per-Monitor-V2 DPI awareness so physical screen coordinates match DwmGetWindowAttribute
[void][WinCapture]::SetProcessDpiAwarenessContext([IntPtr](-4))

$dataDir   = Join-Path $distDir "data"
$backupDir = Join-Path $distDir ("data_backup_" + [Guid]::NewGuid().ToString("N"))
$hadData   = Test-Path $dataDir

if ($hadData) {
    Move-Item -Path $dataDir -Destination $backupDir -Force
}

try {
    New-Item -ItemType Directory -Path $dataDir -Force | Out-Null

    $cfgContent = @"
[General]
last_input_dir=

[Renaming]
rename_enabled=true
prefix=Image
space_after_prefix=true
counter_enabled=true
start_counter=1
zero_fill_enabled=true
zero_fill_mode=auto
zero_fill_digits=1

[Processing]
sdr_enabled=true
sdr_suffix_enabled=false
hdr_pq_enabled=true
hdr_gm_enabled=true
hdr_gm_hf_enabled=false

[Codecs]
jpeg_enabled=true
jpeg_quality=95
jpeg_encoder=libjpeg-turbo
jpegxl_enabled=true
jpegxl_quality=90
heic_enabled=true
heic_quality=85
avif_enabled=true
avif_quality=85
exr_enabled=true
exr_compression=lj2k
exr_dwa_level=45
"@
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText((Join-Path $dataDir "settings_data.cfg"), $cfgContent, $utf8NoBom)

    foreach ($lang in $Languages) {
        foreach ($theme in $Themes) {
            $iniContent = @"
[App]
Language=$lang
Theme=$theme
"@
            [System.IO.File]::WriteAllText((Join-Path $dataDir "settings_app.ini"), $iniContent, $utf8NoBom)

            Write-Host "Capturing screenshot-$lang-$theme.png ..."
            $proc = Start-Process -FilePath $exePath -WorkingDirectory $distDir -PassThru
            try {
                $deadline = (Get-Date).AddSeconds(15)
                while ($proc.MainWindowHandle -eq 0 -and (Get-Date) -lt $deadline) {
                    Start-Sleep -Milliseconds 120
                    $proc.Refresh()
                }
                if ($proc.MainWindowHandle -eq 0) {
                    throw "MainWindowHandle did not appear for $lang/$theme."
                }

                [void][WinCapture]::ShowWindow($proc.MainWindowHandle, 9) # SW_RESTORE
                [void][WinCapture]::SetWindowPos($proc.MainWindowHandle, [WinCapture]::HWND_TOPMOST, 0, 0, 0, 0,
                    [WinCapture]::SWP_NOMOVE -bor [WinCapture]::SWP_NOSIZE -bor [WinCapture]::SWP_SHOWWINDOW)
                [void][WinCapture]::SetForegroundWindow($proc.MainWindowHandle)
                Start-Sleep -Milliseconds $RenderWaitMs

                $winRect = New-Object WinCapture+RECT
                [void][WinCapture]::GetWindowRect($proc.MainWindowHandle, [ref]$winRect)

                $extRect = New-Object WinCapture+RECT
                $hr = [WinCapture]::DwmGetWindowAttribute(
                    $proc.MainWindowHandle,
                    [WinCapture]::DWMWA_EXTENDED_FRAME_BOUNDS,
                    [ref]$extRect,
                    [System.Runtime.InteropServices.Marshal]::SizeOf($extRect)
                )
                if ($hr -ne 0) {
                    $extRect = $winRect
                }

                $fullW = $winRect.Right - $winRect.Left
                $fullH = $winRect.Bottom - $winRect.Top
                $w = $extRect.Right - $extRect.Left
                $h = $extRect.Bottom - $extRect.Top
                if ($w -le 100 -or $h -le 100 -or $fullW -le 100 -or $fullH -le 100) {
                    throw "Invalid window bounds (${w}x${h}) for $lang/$theme."
                }

                $cropX = [Math]::Max(0, $extRect.Left - $winRect.Left)
                $cropY = [Math]::Max(0, $extRect.Top - $winRect.Top)
                $cropW = [Math]::Min($w, $fullW - $cropX)
                $cropH = [Math]::Min($h, $fullH - $cropY)

                $fullBmp = New-Object System.Drawing.Bitmap($fullW, $fullH)
                try {
                    $gFull = [System.Drawing.Graphics]::FromImage($fullBmp)
                    try {
                        $hdc = $gFull.GetHdc()
                        try {
                            $printed = [WinCapture]::PrintWindow($proc.MainWindowHandle, $hdc, [WinCapture]::PW_RENDERFULLCONTENT)
                        } finally {
                            $gFull.ReleaseHdc($hdc)
                        }
                    } finally {
                        $gFull.Dispose()
                    }

                    $bmp = New-Object System.Drawing.Bitmap($cropW, $cropH)
                    try {
                        $g = [System.Drawing.Graphics]::FromImage($bmp)
                        try {
                            if ($printed) {
                                $srcRect = New-Object System.Drawing.Rectangle($cropX, $cropY, $cropW, $cropH)
                                $dstRect = New-Object System.Drawing.Rectangle(0, 0, $cropW, $cropH)
                                $g.DrawImage($fullBmp, $dstRect, $srcRect, [System.Drawing.GraphicsUnit]::Pixel)
                            } else {
                                $g.CopyFromScreen($extRect.Left, $extRect.Top, 0, 0, $bmp.Size, [System.Drawing.CopyPixelOperation]::SourceCopy)
                            }
                        } finally {
                            $g.Dispose()
                        }
                        $outFile = Join-Path $outDir "screenshot-$lang-$theme.png"
                        $bmp.Save($outFile, [System.Drawing.Imaging.ImageFormat]::Png)
                        Write-Host "  Saved $outFile (${cropW}x${cropH}, PrintWindow=$printed)"
                    } finally {
                        $bmp.Dispose()
                    }
                } finally {
                    $fullBmp.Dispose()
                }
            } finally {
                if (-not $proc.HasExited) {
                    [void]$proc.CloseMainWindow()
                    if (-not $proc.WaitForExit(3000)) {
                        $proc.Kill()
                    }
                }
            }

            Start-Sleep -Milliseconds 350
        }
    }
} finally {
    if (Test-Path $dataDir) {
        Remove-Item -Path $dataDir -Recurse -Force
    }
    if ($hadData -and (Test-Path $backupDir)) {
        Move-Item -Path $backupDir -Destination $dataDir -Force
    }
}

Write-Host "Done! Real screenshots saved to $outDir"
