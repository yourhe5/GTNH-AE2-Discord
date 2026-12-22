$ErrorActionPreference="Stop"
$a=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path ../full/METerminal.exe)))
$pix=$a.GetType('Pixels',$true)
$stock=$a.GetType('Stock',$true)
$dataset=$stock::Parse([Text.Encoding]::UTF8.GetBytes("ME1`nE`t122`t0`tAer`tessentia:aer`t0`nF`t300`t0`tAir`tair`t0`nI`t5`t0`tEssentia Tube`tThaumcraft:pipe`t0`nF`t3`t0`tIgnis`tgasessentia.ignis`t0`nEND`t4"))
if($dataset[0].Visible(0,0,$true) -or !$dataset[0].Visible(3,0,$false) -or !$dataset[1].Visible(2,0,$true) -or !$dataset[2].Visible(1,0,$true) -or $dataset[3].Visible(0,0,$true)){throw 'essentia filter'}
$tests=@('정렬 기준 · 수량','에센시아 표시 · 꺼짐','Hydrogen','저장량  312,000,000 mL','GregTech','Quantum Processor','저장량  13,931 개','Small Pile of Cosmic Neutronium Dust','저장량  9,223,372,036,854,775,807 개',('광'*520))
foreach($s in $tests){
 foreach($c in $s.ToCharArray()){if(!$pix::Known($c)){throw "missing $c"}}
 foreach($width in 440,675,906){
  $lines=$pix::Wrap($s,$width)
  if(($lines -join '') -cne $s){throw 'lost text'}
  foreach($line in $lines){
   $w=$pix::Width([string]$line)
   if($w -gt $width -or $pix::Ink($line,16777215).Length -ne ($w+2)*18){throw 'clipped'}
  }
 }
}
'PASS tooltips 10 x 3, all characters and widths, essentia vs fluid vs tube'
foreach($size in 32,48,64){
 foreach($name in 'Naquadah Ore','Diamond Ore','Copper Ore','Osmium Ore','Iron Ore'){
  $icon=$pix::Ore($name,$size)
  if($icon.Length -ne $size*$size){throw 'ore'}
 }
}
'PASS 15 ore renders'
if($args.Count){
 $names=@('Naquadah Ore','Diamond Ore','Copper Ore','Osmium Ore','Iron Ore','Monazite Ore','Nickel Ore','Platinum Ore','Quartzite Ore','Uranium 238 Ore')
 $out=@()
 foreach($s in $tests[0..8]+$names){
  $rgb=if($s -eq 'GregTech'){0x7777ff}elseif($s.StartsWith('저장')){0xcccccc}else{0xffffff}
  $pixels=$pix::Ink($s,$rgb)
  $bytes=New-Object byte[] ($pixels.Length*4)
  [Buffer]::BlockCopy($pixels,0,$bytes,0,$bytes.Length)
  $out+=@{text=$s;w=$pix::Width([string]$s)+2;data=[Convert]::ToBase64String($bytes)}
 }
 foreach($s in $names){
  $pixels=$pix::Ore($s,48)
  $bytes=New-Object byte[] ($pixels.Length*4)
  [Buffer]::BlockCopy($pixels,0,$bytes,0,$bytes.Length)
  $out+=@{text=$s;w=48;data=[Convert]::ToBase64String($bytes)}
 }
 $out|ConvertTo-Json|Set-Content -Encoding utf8 $args[0]
}
