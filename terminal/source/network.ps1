$ErrorActionPreference='Stop'
$s=Get-Content Terminal.cs -Raw -Encoding utf8
$feed=$s.Substring($s.IndexOf('public static class Feed'),$s.IndexOf('public static class Bundle')-$s.IndexOf('public static class Feed'))
$code=@'
using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Text;
public class Fake:HttpMessageHandler {
 public byte[] exe;
 public string mode;
 public int count=0;
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
  count++;
  var u=req.RequestUri;
  bool api=u.Host=="api.github.com";
  if(req.Method!=HttpMethod.Get||(!api&&u.Host!="raw.githubusercontent.com"))throw new Exception("Unexpected route");
  if(api&&!req.Headers.Accept.ToString().Contains("raw+json"))throw new Exception("Wrong media type");
  if(mode=="down"||mode=="fallback"&&!api)throw new HttpRequestException("blocked");
  string h=Feed.Hash(exe);
  string version=mode=="same"?"0.7.0":"0.7.1";
  if(mode=="mismatch"&&u.ToString().Contains("terminal-verified"))version="0.7.2";
  var r=new HttpResponseMessage(System.Net.HttpStatusCode.OK);
  r.Content=new ByteArrayContent(u.AbsolutePath.EndsWith("stable.txt")?Encoding.UTF8.GetBytes("ME1 "+version+" "+h+" "+h):mode=="bad"?new byte[40]:exe);
  return Task.FromResult(r);
 }
}
'@
Add-Type -TypeDefinition ($code+"`n"+$feed)
foreach($mode in 'same','fallback','normal','down','bad','mismatch'){
 $fake=[Fake]::new()
 $fake.mode=$mode
 $fake.exe=[IO.File]::ReadAllBytes((Resolve-Path ../METerminal.exe))
 $client=[Net.Http.HttpClient]::new($fake)
 $err=''
 try{$r=[Feed]::Check($client).GetAwaiter().GetResult()}catch{$err=$_.Exception.GetBaseException().Message}
 $client.Dispose()
 if($mode -eq 'down'){if($err -notmatch 'GitHub API' -or $fake.count -ne 2){throw $err}}
 elseif($mode -eq 'bad'){if($err -notmatch '검증 실패'){throw $err}}
 elseif($mode -eq 'mismatch'){if($err -notmatch '불일치' -or $fake.count -ne 2){throw $err}}
 elseif($err){throw $err}
 elseif($mode -eq 'same'){if($r -or $fake.count -ne 1){throw 'version'}}
 elseif($r.Length -ne $fake.exe.Length -or ($mode -eq 'fallback' -and $fake.count -ne 6)){throw 'download'}
 "PASS $mode"
}
