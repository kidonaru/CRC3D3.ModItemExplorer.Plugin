param(
    [Parameter(Mandatory = $true)][string]$Action,
    [string]$Keys = "",
    [int]$X = 0,
    [int]$Y = 0,
    [int]$HoldMs = 80,
    [int]$Count = 1
)
# CRC 3D 3 のウィンドウへ OS のキーとマウスの入力を送る (JIS 配列)。座標はクライアント領域の左上原点
#   focus                          ゲームのウィンドウを前に出す
#   key -Keys "alt+i"              組み合わせを押す
#   hold -Keys "w" -HoldMs 800     キーを押し続ける
#   type -Keys 'W:\COM3D2_5\Mod'   1 文字ずつ打つ (英数字、_ - . : \)
#   click -X -Y [-Count 2]         左クリック (Count 回)
#   rclick -X -Y                   右クリック
#   move -X -Y                     カーソルを動かす
#   wheel -X -Y -Count n           ホイール (正で奥、負で手前)
#   drag -X -Y -Keys "x2,y2" [-Count 2]  左ドラッグ (Count 2 で右ドラッグ)
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class W {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
  [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint type);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr pid);
  [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
  [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool attach);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
}
"@
[W]::SetProcessDPIAware() | Out-Null
$proc = Get-Process 'CRC 3D 3' -ErrorAction Stop | Select-Object -First 1
$h = $proc.MainWindowHandle

function Focus {
    if ([W]::GetForegroundWindow() -eq $h) { return }
    $fg = [W]::GetForegroundWindow()
    $fgThread = [W]::GetWindowThreadProcessId($fg, [IntPtr]::Zero)
    $me = [W]::GetCurrentThreadId()
    [W]::AttachThreadInput($me, $fgThread, $true) | Out-Null
    [W]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero)
    [W]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
    [W]::SetForegroundWindow($h) | Out-Null
    [W]::AttachThreadInput($me, $fgThread, $false) | Out-Null
    Start-Sleep -Milliseconds 300
    if ([W]::GetForegroundWindow() -ne $h) { throw "focus failed" }
}

function Vk([string]$k) {
    switch ($k.ToLower()) {
        "alt" { 0x12 } "ctrl" { 0x11 } "shift" { 0x10 } "enter" { 0x0D } "esc" { 0x1B }
        "backspace" { 0x08 } "space" { 0x20 } "tab" { 0x09 }
        default { [int][char]$k.ToUpper() }
    }
}
function Down([int]$vk) { [W]::keybd_event($vk, [byte][W]::MapVirtualKey($vk, 0), 0, [UIntPtr]::Zero) }
function Up([int]$vk) { [W]::keybd_event($vk, [byte][W]::MapVirtualKey($vk, 0), 2, [UIntPtr]::Zero) }

function ToScreen([int]$cx, [int]$cy) {
    $p = New-Object W+POINT
    $p.X = $cx; $p.Y = $cy
    [W]::ClientToScreen($h, [ref]$p) | Out-Null
    return $p
}

Focus
switch ($Action) {
    "focus" { }
    "key" {
        $parts = $Keys.Split('+') | ForEach-Object { Vk $_ }
        foreach ($k in $parts) { Down $k; Start-Sleep -Milliseconds 30 }
        Start-Sleep -Milliseconds $HoldMs
        [array]::Reverse($parts)
        foreach ($k in $parts) { Up $k; Start-Sleep -Milliseconds 30 }
    }
    "hold" { $k = Vk $Keys; Down $k; Start-Sleep -Milliseconds $HoldMs; Up $k }
    "type" { foreach ($c in $Keys.ToCharArray()) {
        if ($c -eq '_') { Down 0x10; Down 0xE2; Start-Sleep -Milliseconds 40; Up 0xE2; Up 0x10 }
        elseif ($c -eq '-') { Down 0xBD; Start-Sleep -Milliseconds 40; Up 0xBD }
        elseif ($c -eq '.') { Down 0xBE; Start-Sleep -Milliseconds 40; Up 0xBE }
        elseif ($c -eq ':') { Down 0xBA; Start-Sleep -Milliseconds 40; Up 0xBA }
        elseif ($c -eq [char]92) { Down 0xE2; Start-Sleep -Milliseconds 40; Up 0xE2 }
        elseif ([char]::IsUpper($c)) { $k = Vk ([string]$c); Down 0x10; Down $k; Start-Sleep -Milliseconds 40; Up $k; Up 0x10 }
        else { $k = Vk ([string]$c); Down $k; Start-Sleep -Milliseconds 40; Up $k }
        Start-Sleep -Milliseconds 60 } }
    "wheel" { $p = ToScreen $X $Y; [W]::SetCursorPos($p.X, $p.Y) | Out-Null; Start-Sleep -Milliseconds 120
        for ($i = 0; $i -lt [Math]::Abs($Count); $i++) { [W]::mouse_event(0x800, 0, 0, [BitConverter]::ToUInt32([BitConverter]::GetBytes([int](120 * [Math]::Sign($Count))), 0), [UIntPtr]::Zero); Start-Sleep -Milliseconds 60 } }
    "move" { $p = ToScreen $X $Y; [W]::SetCursorPos($p.X, $p.Y) | Out-Null }
    "click" {
        $p = ToScreen $X $Y; [W]::SetCursorPos($p.X, $p.Y) | Out-Null; Start-Sleep -Milliseconds 120
        for ($i = 0; $i -lt $Count; $i++) {
            [W]::mouse_event(0x2, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 50
            [W]::mouse_event(0x4, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 90
        }
    }
    "rclick" {
        $p = ToScreen $X $Y; [W]::SetCursorPos($p.X, $p.Y) | Out-Null; Start-Sleep -Milliseconds 120
        [W]::mouse_event(0x8, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 50
        [W]::mouse_event(0x10, 0, 0, 0, [UIntPtr]::Zero)
    }
    "drag" {
        $to = $Keys.Split(',')
        $p = ToScreen $X $Y; [W]::SetCursorPos($p.X, $p.Y) | Out-Null; Start-Sleep -Milliseconds 150
        $dn = if ($Count -eq 2) { 0x8 } else { 0x2 }; $upf = if ($Count -eq 2) { 0x10 } else { 0x4 }
        [W]::mouse_event($dn, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 100
        $q = ToScreen ([int]$to[0]) ([int]$to[1])
        for ($i = 1; $i -le 20; $i++) {
            [W]::SetCursorPos([int]($p.X + ($q.X - $p.X) * $i / 20), [int]($p.Y + ($q.Y - $p.Y) * $i / 20)) | Out-Null
            Start-Sleep -Milliseconds 30
        }
        Start-Sleep -Milliseconds 100
        [W]::mouse_event($upf, 0, 0, 0, [UIntPtr]::Zero)
    }
}
"ok"
