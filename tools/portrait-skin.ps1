# 立绘套件工具：看规格表 / 建套件骨架 / 校验套件 / 导出原图底版 / 铺规格表
#
#   .\tools\portrait-skin.ps1 List                 看规格表（name 原尺寸 建议 2x）
#   .\tools\portrait-skin.ps1 List -Filter S_PC
#   .\tools\portrait-skin.ps1 New odanon_hd       建套件目录 + manifest.txt（不生成图片）
#   .\tools\portrait-skin.ps1 New odanon_hd -Scale 1 -Filter 'taris*'   顺带生成占位图
#   .\tools\portrait-skin.ps1 Check odanon_hd     校验尺寸/名字/格式，不合规退出码 1
#   .\tools\portrait-skin.ps1 Export 'S_PC000*' C:\temp\base   从游戏包里导出原图当底版
#   .\tools\portrait-skin.ps1 Deploy              把规格表铺到 BepInEx\portraits\sprite-spec.tsv
#
# 尺寸规则（插件端同一套守卫）：宽必须是原图宽的 1~8 整数倍，高 = 原图高 × 同一倍率。
# 名字 = 立绘资源名（不含扩展名），运行时带的 "(Clone)" 后缀不用写进文件名。

[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet('List', 'New', 'Check', 'Export', 'Deploy')]
    [string]$Action = 'List',

    [Parameter(Position = 1)]
    [string]$Name,

    [Parameter(Position = 2)]
    [string]$Out,

    [string]$Filter = '*',
    [int]$Scale = 0
)

$ErrorActionPreference = 'Stop'
$Repo = Split-Path -Parent $PSScriptRoot
$Game = 'C:\My\steamapps\common\Metal Max Xeno Reborn'
$Portraits = Join-Path $Game 'BepInEx\portraits'
$SpecPath = Join-Path $Repo 'data\portrait-spec.tsv'
$SpecName = 'sprite-spec.tsv'

function Read-Spec {
    if (-not (Test-Path -LiteralPath $SpecPath)) {
        throw "规格表不存在：$SpecPath（先跑 tools\portrait_spec_scan.py 生成）"
    }
    $rows = @()
    foreach ($line in Get-Content -LiteralPath $SpecPath -Encoding UTF8) {
        if (-not $line -or $line.StartsWith('#')) { continue }
        $a = $line.Split("`t")
        if ($a.Count -lt 3) { continue }
        if ($a[1] -notmatch '^\d+$' -or $a[2] -notmatch '^\d+$') { continue }
        $rows += [pscustomobject]@{
            Name = $a[0]; W = [int]$a[1]; H = [int]$a[2];
            Source = $(if ($a.Count -ge 4) { $a[3] } else { '' })
        }
    }
    return $rows
}

function Get-ImageSize([string]$path) {
    try {
        Add-Type -AssemblyName System.Drawing -ErrorAction SilentlyContinue
        $img = [System.Drawing.Image]::FromFile($path)
        $r = @($img.Width, $img.Height)
        $img.Dispose()
        return $r
    } catch {
        return $null
    }
}

$spec = Read-Spec

switch ($Action) {
    'List' {
        $picked = $spec | Where-Object { $_.Name -like $Filter }
        "{0} 条（全部 {1} 条）  规格表：{2}" -f $picked.Count, $spec.Count, $SpecPath
        $picked | Select-Object Name,
            @{ n = '原图'; e = { "$($_.W)x$($_.H)" } },
            @{ n = '1x'; e = { "$($_.W)x$($_.H)" } },
            @{ n = '2x'; e = { "$($_.W * 2)x$($_.H * 2)" } },
            @{ n = '3x'; e = { "$($_.W * 3)x$($_.H * 3)" } } |
            Format-Table -AutoSize
    }

    'New' {
        if (-not $Name) { throw 'New 需要套件名，例如：New odanon_hd' }
        $dir = Join-Path $Portraits $Name
        New-Item -ItemType Directory -Force -Path $dir | Out-Null
        $lines = @(
            "# 立绘套件 $Name",
            "# 文件名（去扩展名）= 立绘资源名；宽必须是原图宽的 1~8 整数倍、高同倍率。",
            "# sprite-spec.tsv 里没有的名字也认，但不校验尺寸。",
            "",
            "name`t原图`t2x`t3x"
        )
        foreach ($s in $spec) {
            $lines += "{0}`t{1}x{2}`t{3}x{4}`t{5}x{6}" -f $s.Name, $s.W, $s.H, ($s.W * 2), ($s.H * 2), ($s.W * 3), ($s.H * 3)
        }
        $lines | Set-Content -LiteralPath (Join-Path $dir 'manifest.txt') -Encoding UTF8
        "套件目录：$dir"
        "manifest.txt 已写（$($spec.Count) 条规格）"

        if ($Scale -gt 0) {
            Add-Type -AssemblyName System.Drawing
            $made = 0
            foreach ($s in ($spec | Where-Object { $_.Name -like $Filter })) {
                $w = $s.W * $Scale
                $h = $s.H * $Scale
                $outFile = Join-Path $dir ($s.Name + '.png')
                if (Test-Path -LiteralPath $outFile) { continue }
                $bmp = New-Object System.Drawing.Bitmap $w, $h
                $g = [System.Drawing.Graphics]::FromImage($bmp)
                $g.Clear([System.Drawing.Color]::FromArgb(255, 32, 32, 32))
                $font = New-Object System.Drawing.Font 'Arial', ([Math]::Max(10, $w / 32))
                $sf = New-Object System.Drawing.StringFormat
                $sf.Alignment = 'Center'
                $sf.LineAlignment = 'Center'
                $g.DrawString(("{0}`n{1}x{2} ({3}x)" -f $s.Name, $w, $h, $Scale), $font, [System.Drawing.Brushes]::White,
                    (New-Object System.Drawing.RectangleF 0, 0, $w, $h), $sf)
                $bmp.Save($outFile, [System.Drawing.Imaging.ImageFormat]::Png)
                $g.Dispose(); $bmp.Dispose()
                $made++
            }
            "占位图 $made 张（-Filter '$Filter'，倍率 $Scale x）"
        } else {
            "未生成图片（要占位图加 -Scale 1 -Filter '名字'）"
        }
    }

    'Check' {
        if (-not $Name) { throw 'Check 需要套件名，例如：Check odanon_hd' }
        $dir = Join-Path $Portraits $Name
        if (-not (Test-Path -LiteralPath $dir)) {
            "套件目录不存在：$dir"
            exit 2
        }
        $map = @{}
        foreach ($s in $spec) { $map[$s.Name] = $s }

        $rows = @()
        $fail = 0
        $ok = 0
        $unknown = 0
        $files = Get-ChildItem -LiteralPath $dir -File | Sort-Object Name
        $seen = @{}
        foreach ($f in $files) {
            if ($f.Extension.ToLowerInvariant() -notin @('.png', '.jpg', '.jpeg')) {
                $rows += [pscustomobject]@{ 文件 = $f.Name; 规格 = '-'; 尺寸 = '-'; 结论 = '跳过（非图片）' }
                continue
            }
            $key = $f.BaseName
            $lower = $key.ToLowerInvariant()
            if ($seen.ContainsKey($lower)) {
                $rows += [pscustomobject]@{ 文件 = $f.Name; 规格 = '-'; 尺寸 = '-'; 结论 = "FAIL 与 $($seen[$lower]) 同名（大小写不同）" }
                $fail++
                continue
            }
            $seen[$lower] = $f.Name

            if ($key -like '*(Clone)*') {
                $rows += [pscustomobject]@{ 文件 = $f.Name; 规格 = '-'; 尺寸 = '-'; 结论 = 'FAIL 名字带 (Clone)，改成资源名' }
                $fail++
                continue
            }

            $size = Get-ImageSize $f.FullName
            if ($null -eq $size) {
                $rows += [pscustomobject]@{ 文件 = $f.Name; 规格 = '-'; 尺寸 = '-'; 结论 = 'FAIL 读不出宽高（图损坏/格式不支持）' }
                $fail++
                continue
            }
            $w = $size[0]; $h = $size[1]
            $s = $map[$key]
            if (-not $s) {
                $unknown++
                $rows += [pscustomobject]@{ 文件 = $f.Name; 规格 = '未登记'; 尺寸 = "$($w)x$($h)"; 结论 = '通过（规格表没有，不校验尺寸）' }
                $ok++
                continue
            }
            $specTxt = "$($s.W)x$($s.H)"
            if ($w % $s.W -ne 0) {
                $rows += [pscustomobject]@{ 文件 = $f.Name; 规格 = $specTxt; 尺寸 = "$($w)x$($h)"; 结论 = "FAIL 宽须为 $($s.W) 的整数倍" }
                $fail++
                continue
            }
            $k = [int]($w / $s.W)
            if ($k -lt 1 -or $k -gt 8) {
                $rows += [pscustomobject]@{ 文件 = $f.Name; 规格 = $specTxt; 尺寸 = "$($w)x$($h)"; 结论 = "FAIL 倍率 $k 超出 1~8" }
                $fail++
                continue
            }
            if ($h -ne $s.H * $k) {
                $rows += [pscustomobject]@{ 文件 = $f.Name; 规格 = $specTxt; 尺寸 = "$($w)x$($h)"; 结论 = "FAIL 高应为 $($s.H * $k)" }
                $fail++
                continue
            }
            $rows += [pscustomobject]@{ 文件 = $f.Name; 规格 = $specTxt; 尺寸 = "$($w)x$($h)"; 结论 = "通过 ${k}x" }
            $ok++
        }

        "套件 $Name ：$dir"
        "规格表 $($spec.Count) 条；本套件 通过 $ok / 不合规 $fail / 未登记 $unknown"
        if ($rows.Count -gt 0) { $rows | Format-Table -AutoSize | Out-String -Width 200 | Write-Host }
        if ($fail -gt 0) {
            "结论：不通过（游戏里这些图会被守卫拒掉并回退原版）"
            exit 1
        }
        if ($ok -eq 0) {
            "结论：目录里没有可用的图"
            exit 2
        }
        "结论：通过"
    }

    'Export' {
        if (-not $Filter) { throw 'Export 需要名字通配，例如：Export ''S_PC000*''' }
        $outDir = if ($Out) { $Out } else { Join-Path $Repo 'out\portrait-base' }
        New-Item -ItemType Directory -Force -Path $outDir | Out-Null
        $py = Join-Path $Repo 'tools\portrait_export.py'
        & python $py $Filter $outDir
        exit $LASTEXITCODE
    }

    'Deploy' {
        New-Item -ItemType Directory -Force -Path $Portraits | Out-Null
        Copy-Item -LiteralPath $SpecPath -Destination (Join-Path $Portraits $SpecName) -Force
        "规格表已铺到 $(Join-Path $Portraits $SpecName)（$($spec.Count) 条）"
    }
}
