param(
    [string]$ProcessName = "CheckLore.App",
    [string]$Output = "S:\CheckLore\_reference\capture.png",
    [string]$Exe = "S:\CheckLore\CheckLore.App\bin\Debug\net9.0\CheckLore.App.exe",
    [int]$WaitSeconds = 6,
    [switch]$NoLaunch
)

Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public class WinCap {
  public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr lParam);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
  [DllImport("user32.dll")] public static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int cmd);
  public struct RECT { public int Left, Top, Right, Bottom; }
}
"@

if (-not $NoLaunch) {
    Get-Process $ProcessName -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 500
    $proc = Start-Process -FilePath $Exe -PassThru
    Start-Sleep -Seconds $WaitSeconds
} else {
    $proc = Get-Process $ProcessName -ErrorAction Stop | Select-Object -First 1
}

$target = $proc.Id
$script:hwnd = [IntPtr]::Zero
$cb = [WinCap+EnumProc]{
    param($h, $l)
    $pid2 = 0
    [WinCap]::GetWindowThreadProcessId($h, [ref]$pid2) | Out-Null
    if ($pid2 -eq $target) {
        $sb = New-Object System.Text.StringBuilder 512
        [WinCap]::GetWindowText($h, $sb, 512) | Out-Null
        if ($sb.ToString() -eq 'CheckLore' -and [WinCap]::IsWindowVisible($h)) {
            $script:hwnd = $h
        }
    }
    return $true
}
[WinCap]::EnumWindows($cb, [IntPtr]::Zero) | Out-Null

if ($script:hwnd -eq [IntPtr]::Zero) {
    Write-Error "CheckLore window not found"
    exit 1
}

[WinCap]::ShowWindow($script:hwnd, 9) | Out-Null
[WinCap]::SetForegroundWindow($script:hwnd) | Out-Null
Start-Sleep -Seconds 1

$r = New-Object WinCap+RECT
[WinCap]::GetWindowRect($script:hwnd, [ref]$r) | Out-Null
$w = $r.Right - $r.Left
$h = $r.Bottom - $r.Top

Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap $w, $h
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($r.Left, $r.Top, 0, 0, $bmp.Size)
$bmp.Save($Output, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$bmp.Dispose()

Write-Output "Saved $Output ($w x $h) hwnd=$script:hwnd"
