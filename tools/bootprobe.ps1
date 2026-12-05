param([int]$TitleBgm = 1, [int]$Seconds = 24, [string]$Tag = 'a')

$ErrorActionPreference = 'Stop'
$root = 'C:\My\Modding Projects\Metal Max Xeno Reborn Modding'
$g = 'C:\My\steamapps\common\Metal Max Xeno Reborn'
$cfg = "$g\BepInEx\config\mmxr-tuning.json"
$log = "$g\BepInEx\LogOutput.log"

Get-Process | Where-Object { $_.ProcessName -like '*METAL*' } | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2

$j = Get-Content $cfg -Raw | ConvertFrom-Json
$j.TitleBgm = $TitleBgm
$j | ConvertTo-Json -Depth 5 | Set-Content $cfg -Encoding UTF8

Add-Type -AssemblyName System.Drawing
Add-Type -Namespace V2 -Name U -MemberDefinition @'
[DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
public struct RECT { public int L, T, R, B; }
'@

$sw = [System.Diagnostics.Stopwatch]::StartNew()
Start-Process -FilePath "$g\METAL MAX Xeno Reborn.exe" -WorkingDirectory $g | Out-Null
$lastLen = 0
$fs = $null
$marks = New-Object System.Collections.ArrayList
$lines = New-Object System.Collections.ArrayList
while ($sw.ElapsedMilliseconds -lt ($Seconds * 1000)) {
  Start-Sleep -Milliseconds 150
  $ms = [int]$sw.ElapsedMilliseconds
  if (Test-Path $log) {
    $len = (Get-Item $log).Length
    if ($len -lt $lastLen) { $lastLen = 0; if ($fs) { $fs.Close(); $fs = $null } }
    if ($len -gt $lastLen) {
      if ($null -eq $fs) { $fs = [System.IO.File]::Open($log, 'Open', 'Read', 'ReadWrite') }
      $fs.Position = $lastLen
      $buf = New-Object byte[] ($len - $lastLen)
      $null = $fs.Read($buf, 0, $buf.Length)
      $txt = [System.Text.Encoding]::UTF8.GetString($buf)
      $lastLen = $len
      foreach ($l in ($txt -split "`n")) {
        $t = $l.Trim()
        if ($t -and $t -notmatch 'Master Overrides') { [void]$lines.Add(("{0,6} {1}" -f $ms, $t)) }
      }
    }
  }
  $h = [V2.U]::FindWindow('UnityWndClass', 'METAL MAX Xeno Reborn')
  if ($h -eq [IntPtr]::Zero) { [void]$marks.Add(("{0,6} win=none" -f $ms)); continue }
  [void][V2.U]::SetForegroundWindow($h)
  $r = New-Object V2.U+RECT
  [void][V2.U]::GetWindowRect($h, [ref]$r)
  $w = $r.R - $r.L; $ht = $r.B - $r.T
  if ($w -lt 50 -or $ht -lt 50) { continue }
  $bmp = New-Object System.Drawing.Bitmap($w, $ht)
  $gr = [System.Drawing.Graphics]::FromImage($bmp)
  $gr.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size)
  $gr.Dispose()
  $sum = 0.0; $n = 0
  for ($y = 5; $y -lt $ht; $y += 24) { for ($x = 5; $x -lt $w; $x += 24) { $c = $bmp.GetPixel($x, $y); $sum += ($c.R + $c.G + $c.B) / 3.0; $n++ } }
  $bmp.Dispose()
  [void]$marks.Add(("{0,6} {1,5:0}" -f $ms, ($sum / $n)))
}
if ($fs) { $fs.Close() }

$outDir = 'C:\mxshot\bootprobe'
if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Path $outDir | Out-Null }
$marks | Set-Content "$outDir\$Tag-bright.txt" -Encoding UTF8
$lines | Set-Content "$outDir\$Tag-log.txt" -Encoding UTF8

# 压缩亮度序列：只保留变化点
$prev = -1
$comp = foreach ($m in $marks) {
  $v = ($m -split '\s+')[-1]
  if ($v -ne $prev) { $m; $prev = $v }
}
"=== $Tag 亮度拐点 ==="
$comp
