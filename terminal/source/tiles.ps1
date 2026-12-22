$ErrorActionPreference='Stop'
$asm=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path ../full/METerminal.exe)))
$t=$asm.GetType('NativeTiles',$true)
$s=$asm.GetType('Stock',$true)
$d=$s::Parse([IO.File]::ReadAllBytes((Resolve-Path ../assets/demo.tsv)))
$out=@()
foreach($a in $d){
 $k=$t::Resolve($a)
 if(!$k){continue}
 foreach($w in @(16,48,96)){
  $p=$t::Render($k,$w)
  if(!$p){continue}
  if($p.Length -ne $w*$w -or !($p -ne 0).Length){throw $k}
  $b=New-Object byte[] ($p.Length*4)
  [Buffer]::BlockCopy($p,0,$b,0,$b.Length)
  $out+=@{name=$a.name;key=$k;size=$w;data=[Convert]::ToBase64String($b)}
 }
}
if($out.Count -lt 90){throw 'incomplete tiles'}
if($args.Count){$out|ConvertTo-Json|Set-Content -Encoding utf8 $args[0]}
$a=$d[0];$a.name='Same';$a.registry='gregtech:gt.metaitem.03';$a.meta='32026'
if($t::Resolve($a) -ne '03_26'){throw 'transistor'}
$a.meta='32027'
if($t::Resolve($a) -ne '03_27'){throw 'capacitor'}
$a.registry='appliedenergistics2:item.ItemMultiMaterial';$a.meta='22'
if($t::Resolve($a) -ne 'ItemMaterial.LogicProcessor'){throw 'logic'}
$a.registry='appliedenergistics2:item.ItemMultiPart';$a.name='ME Interface';$a.meta='0'
if($t::Resolve($a)){throw 'part'}
$a.registry='appliedenergistics2:tile.BlockInterface'
if($t::Resolve($a) -ne 'BlockInterface'){throw 'block'}
$a.type='F'
if($t::Resolve($a)){throw 'fluid'}
"PASS $($out.Count/3) tiles at 16,48,96 and metadata"
