# 从 MasterData 生成 DebugBoard 用的物品清单（tools\items.tsv）
# 列：kind<TAB>id<TAB>名(中)<TAB>名(日)<TAB>名(英)<TAB>价格<TAB>数值<TAB>说明<TAB>分类
# kind: 0 人間武器 1 人間防具 2 人間其他 3 クルマ武器 4 エンジン 5 特性チップ
# 分类列给树的二级节点用：武器/防具/其他取 _type，引擎取 _engineTrait，芯片取 _useTiming

$root = Split-Path -Parent $PSScriptRoot
$md = Join-Path $root 'out\masterdata'
$out = Join-Path $PSScriptRoot 'items.tsv'

function Clean([string]$s) {
  if ($null -eq $s) { return '' }
  return ($s -replace "`r`n", ' ' -replace "`n", ' ' -replace "`r", ' ' -replace "`t", ' ').Trim()
}

function NameAt($arr, [int]$i) {
  if ($null -eq $arr -or $arr.Count -le $i) { return '' }
  return (Clean $arr[$i])
}

function PickName($arr) {
  $zh = NameAt $arr 2
  if ($zh -eq '') { $zh = NameAt $arr 1 }
  if ($zh -eq '') { $zh = NameAt $arr 0 }
  return $zh
}

function PickDesc($arr) {
  $d = NameAt $arr 2
  if ($d -eq '') { $d = NameAt $arr 1 }
  if ($d -eq '') { $d = NameAt $arr 0 }
  return $d
}

$lines = New-Object System.Collections.Generic.List[string]

function AddRows([string]$file, [int]$kind, [scriptblock]$statOf, [scriptblock]$typeOf) {
  $j = Get-Content (Join-Path $md $file) -Raw -Encoding UTF8 | ConvertFrom-Json
  foreach ($it in $j._list) {
    $id = Clean $it._itemId
    if ($id -eq '') { continue }
    $zh = PickName $it._publicNames
    $ja = NameAt $it._publicNames 0
    $en = NameAt $it._publicNames 1
    $stat = & $statOf $it
    $desc = PickDesc $it._descriptions
    $type = Clean (& $typeOf $it)
    if ($type -eq '') { $type = 'その他' }
    $lines.Add(($kind, $id, $zh, $ja, $en, [string]$it._price, (Clean $stat), $desc, $type) -join "`t")
  }
}

AddRows 'itemHumanWeapon.json' 0 {
  param($it)
  "ATK $($it._attack)｜射程 $($it._rangeDistance)｜精度 $($it._accuracy)｜CRIT $($it._criticalRate)｜$($it._attackAttribute)｜$($it._type)"
} {
  param($it) $it._type
}

AddRows 'itemHumanProtector.json' 1 {
  param($it)
  "DEF $($it._defence)｜回避 $($it._dodge)｜部位 $($it._type)"
} {
  param($it) $it._type
}

AddRows 'itemHumanOther.json' 2 {
  param($it)
  "$($it._type)｜$($it._targetType)/$($it._processType)"
} {
  param($it) $it._type
}

AddRows 'itemVehicleWeapon.json' 3 {
  param($it)
  "ATK $($it._attack)｜重量 $([math]::Round($it._weight,1))｜弹仓 $($it._magazine)｜射程 $($it._rangeDistance)｜稀有度 $($it._rarity)｜$($it._type)"
} {
  param($it) $it._type
}

AddRows 'itemVehicleEngine.json' 4 {
  param($it)
  "载重 $([math]::Round($it._loadCapability,1))｜DEF $($it._defence)｜$($it._engineTrait)"
} {
  param($it) $it._engineTrait
}

AddRows 'itemVehicleTraitChip.json' 5 {
  param($it)
  "时机 $($it._useTiming)｜$($it._processType)"
} {
  param($it) $it._useTiming
}

$header = "kind`tid`tnameZh`tnameJa`tnameEn`tprice`tstat`tdesc`tcategory"
$lines.Insert(0, $header)
[System.IO.File]::WriteAllLines($out, $lines, (New-Object System.Text.UTF8Encoding($true)))

"rows = $($lines.Count - 1) -> $out"
