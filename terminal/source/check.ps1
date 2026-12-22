$ErrorActionPreference="Stop"
$s=Get-Content Terminal.cs -Raw -Encoding utf8
$code=$s.Substring(0,$s.IndexOf('class Terminal:Form')) -replace 'using System.Drawing.*?;','' -replace 'using System.Windows.Forms;',''
$code=$code -replace '(?m)^\[assembly:.*$',''
Add-Type -TypeDefinition $code
function ReadStock([string]$filename){return [Stock]::Parse([IO.File]::ReadAllBytes((Resolve-Path $filename)))}
$d=ReadStock ../assets/demo.tsv
if($d.Count -ne 159){throw 'Demo'}
$j=ReadStock ./fixture-me-stock.tsv
if($j.Count -ne 4 -or !$j[1].craft -or $j[2].count -ne 4300000000 -or $j[2].unit -ne 'mL' -or $j[3].type -ne 'C'){throw 'OC import'}
if([Stock]::Short($j[0].count) -ne '2.1G'){throw 'format'}
foreach($bad in @('ME1', "ME1`nI`t10`t0`tIron`tGT`t0", "ME1`nEND`t3","ME1`nI`t-5`t0`tA`tB`t0`nEND`t1")){
 $rejected=$false
 try{[Stock]::Parse([Text.Encoding]::UTF8.GetBytes($bad))}catch{$rejected=$true}
 if(!$rejected){throw 'corrupt data'}
}
$tmp=[io.path]::GetTempFileName()
try{[Stock]::Write($tmp,[IO.File]::ReadAllBytes((Resolve-Path ./fixture-me-stock.tsv)));if((ReadStock $tmp).Count -ne 4){throw 'cache'}}finally{Remove-Item $tmp}
'PASS inventory file, CPU, quantities, rejected partial writes, cache'
$exe=[IO.File]::ReadAllBytes((Resolve-Path ../METerminal.exe))
$hash=[Feed]::Hash($exe)
if([Feed]::NewHash("ME1 0.7.1 $hash $hash") -or [Feed]::NewHash("ME1 0.1.0 $hash $hash") -or [Feed]::NewHash("ME1 0.7.2 $hash $hash") -ne $hash){throw "version"}
[Feed]::Verify($exe,$hash)
$exe[200] = $exe[200] -bxor 1
$rejected=$false
try{[Feed]::Verify($exe,$hash)}catch{$rejected=$true}
if(!$rejected){throw 'hash'}
'PASS versions and modified binary'
foreach($bad in @("ME1`nI`t1`t0`t§c`tGT`t0`nEND`t1","ME1`nI`t1`t0`ta$([char]0x202E)b`tGT`t0`nEND`t1","ME1`n$('x'*5000)`nEND`t1")){
 $rejected=$false
 try{[Stock]::Parse([Text.Encoding]::UTF8.GetBytes($bad))}catch{$rejected=$true}
 if(!$rejected){throw 'malformed'}
}
'PASS label and size validation'
Add-Type -TypeDefinition ('using System;using System.IO;using System.Text;'+$s.Substring($s.IndexOf('public static class Mobile{')).Replace('Feed.Hash(data)','System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data)).ToLowerInvariant()'))
$html=[IO.File]::ReadAllBytes((Resolve-Path ../assets/mobile.tpl))
if([Mobile]::Template($html) -ne [Text.Encoding]::UTF8.GetString($html)){throw 'template'}
if(Test-Path ../../v2/assets/mobile.tpl){
 if([Mobile]::Template([IO.File]::ReadAllBytes((Resolve-Path ../../v2/assets/mobile.tpl))) -cne [Text.Encoding]::UTF8.GetString($html)){throw 'migration'}
}
$html[100] = 1
$reject=$false
try{[Mobile]::Template($html)}catch{$reject=$true}
if(!$reject){throw 'tamper'}
'PASS mobile template integrity'
