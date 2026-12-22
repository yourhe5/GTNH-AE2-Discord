$ErrorActionPreference='Stop'
$cs=Get-Content AE2.cs -Encoding utf8 -Raw
function Part([string]$a,[string]$b){
 $i=$cs.IndexOf($a)
 $j=$cs.IndexOf($b,$i+1)
 if($i -lt 0 -or $j -lt 0){throw $a}
 $cs.Substring($i,$j-$i)
}
$craft=Part 'public class Craft' 'public class App:Form'
$keys=Part ' List<string> replay{' ' void FollowLabel'
$logic=(Part ' public sealed class PendingFollow' ' bool dirtyFollow;')+(Part ' static void AtomicWrite' ' void RefreshHealth')+(Part ' const string FollowJar' ' string PreviousServer')+(Part ' static bool Verified' ' async void ManualUpdate')
$head="using System;using System.IO;using System.Collections.Generic;using System.Text;using System.Security.Cryptography;using System.Text.RegularExpressions;"
$tests=@'
public void Check(string m){
 RememberOffline(m);RememberOffline(m);
 if(!Replayed(m)||!Replayed(m)||Replayed(m))throw new Exception("Replay count");
}
public void Upgrade(string root){InstallBridge(root,"Alex",false,true);}
public void Setup(string root){InstallBridge(root,"Alex",true);}
'@
Add-Type -TypeDefinition ($head+$craft+"public class ReplayTest{"+$logic+$keys+$tests+"}")
$root=Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N'))
try{
 $null=New-Item -ItemType Directory -Path "$root/mods","$root/config/AppliedEnergistics2"
 $ae="$root/config/AppliedEnergistics2/AppliedEnergistics2.cfg"
 $original="# 설정`r`n    B:CraftingLog=true`r`nB:Other=true`r`n"
 [IO.File]::WriteAllText($ae,$original)
 [IO.File]::WriteAllText("$root/server.properties","")
 $installer=[ReplayTest]::new()
 $installer.Setup($root)
 if([IO.File]::ReadAllText($ae) -cne $original.Replace('CraftingLog=true','CraftingLog=false')){throw 'encoding'}
 if([IO.File]::ReadAllText((Get-ChildItem "$root/LocalFollow-backups" -Filter '*.cfg' -Recurse)[0].FullName) -cne $original){throw 'backup'}
 if([IO.File]::ReadAllText("$root/config/ae2-follow-player.txt").Trim() -ne 'Alex'){throw 'nick'}
 $jar="$root/mods/LocalFollow-1.1.1.jar"
 if((Get-FileHash $jar).Hash -ne (Get-FileHash ./bridge/LocalFollow-1.1.1.jar).Hash){throw 'jar'}
 $installer.Setup($root)
 if(Test-Path ./bridge/LocalFollow-1.1.0.jar){
  Remove-Item $jar
  $old="$root/mods/LocalFollow-1.1.0.jar"
  Copy-Item ./bridge/LocalFollow-1.1.0.jar $old
  $nick="$root/config/ae2-follow-player.txt"
  $before=(Get-FileHash $nick).Hash
  [IO.File]::WriteAllText($ae,$original)
  $installer.Upgrade($root)
  if((Test-Path $old) -or !(Test-Path $jar) -or (Get-FileHash $nick).Hash -ne $before -or [IO.File]::ReadAllText($ae) -cne $original){throw 'migration'}
  if(!(Get-ChildItem "$root/LocalFollow-backups" -Recurse -Filter 'LocalFollow-1.1.0.jar')){throw 'old jar backup'}
  'PASS 1.1.0 to 1.1.1 migration including backup and unchanged config'
 }
 [IO.File]::WriteAllText($jar,'different')
 $refused=$false
 try{$installer.Setup($root)}catch{$refused=$true}
 if(!$refused -or [IO.File]::ReadAllText($jar) -ne 'different'){throw 'conflict'}
 Remove-Item $jar
 New-Item -ItemType Directory $jar | Out-Null
 [IO.File]::WriteAllText($ae,$original)
 [IO.File]::WriteAllText("$root/config/ae2-follow-player.txt","Previous")
 $refused=$false
 try{$installer.Setup($root)}catch{$refused=$true}
 if(!$refused -or [IO.File]::ReadAllText($ae) -cne $original -or [IO.File]::ReadAllText("$root/config/ae2-follow-player.txt") -ne 'Previous'){throw 'rollback'}
 'PASS config encoding, backups, embedded JAR, idempotence, unknown version conflict and rollback'
 $tmp="$root/ae2-follow-Alex.log"
 [IO.File]::WriteAllText($tmp,'')
 $c=[Craft]::new()
 $c.Begin($tmp)
 $line='[CHAT] Crafting of 64 * Circuit finished in 00:02:03.'
 [IO.File]::AppendAllText($tmp,"[09:59:44] [Server thread/INFO] [AE2:S]: Completed job for net.minecraftforge.fluids.FluidStack@692c20e4.`n[CHAT] Power Fail!`n$line")
 if($c.Read($tmp,$true).Count){throw 'partial line'}
 [IO.File]::AppendAllText($tmp,"`n$line`n")
 $batch=$c.Read($tmp,$true)
 if($batch.Count -ne 2 -or $batch[0] -ne [Craft]::Parse($line) -or $c.Read($tmp,$true).Count){throw 'isolation'}
 [ReplayTest]::new().Check($batch[0])
 [IO.File]::AppendAllText($tmp,"[10:01:11] [Client thread/INFO]: Connecting to localhost, 25565`n$line`n")
 if($c.Read($tmp).Count -ne 1 -or !$c.Reconnecting){throw 'reconnect'}
 'PASS noisy server log, partial writes, repeated events, replay counts and connection marker'
 $journal=[ReplayTest+FollowJournal]::new()
 $journal.Capture($c,$batch,$true)
 $now=[DateTime]::UtcNow
 $one=$journal.Next($now.Ticks)
 $journal.Failed($one,$now)
 if($journal.Next($now.Ticks) -eq $one){throw 'blocks next'}
 $json=[System.Text.Json.JsonSerializerOptions]::new()
 $json.IncludeFields=$true
 $t=[ReplayTest+FollowJournal]
 $encoded=[System.Text.Json.JsonSerializer]::Serialize($journal,$t,$json)
 $loaded=[System.Text.Json.JsonSerializer]::Deserialize($encoded,$t,$json)
 if($loaded.queue.Count -ne 2 -or $loaded.Next($now.AddSeconds(16).Ticks).attempts -ne 1){throw 'retry'}
 $reader=[Craft]::new()
 $reader.pos=$loaded.offset
 $reader.created=[DateTime]::new($loaded.created,[DateTimeKind]::Utc)
 [IO.File]::AppendAllText($tmp,"$line`n")
 if($reader.Read($tmp,$true).Count -ne 1){throw 'resume'}
 [IO.File]::WriteAllText($tmp,"$line`n")
 if($reader.Read($tmp,$true).Count -ne 1){throw 'truncated'}
 'PASS retry scheduling, queue roundtrip, resume, log truncation'
}finally{Remove-Item -Recurse -LiteralPath $root}
