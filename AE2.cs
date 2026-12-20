using System;
using System.IO;
using System.Drawing;
using System.Text;
using System.Text.RegularExpressions;
using System.Net.Http;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Collections.Generic;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: System.Reflection.AssemblyVersion("1.3.1.0")]
public class Craft {
 public static string Parse(string line){
  var m=Regex.Match(Regex.Replace(line,"§[0-9a-fklmnor]","",RegexOptions.IgnoreCase),@"\[CHAT\]\s*(?:\[AE2\]\s*)?Crafting of\s+([\d,]+)\s*[*×x]\s*(.{1,400}?)\s+finished in\s+(.{1,80}?)\.?\s*$",RegexOptions.IgnoreCase);
  if(!m.Success)return null;
  return "✅ **AE2 제작 완료**\n"+m.Groups[2].Value+" × "+m.Groups[1].Value+"\n소요 시간  "+m.Groups[3].Value;
 }
 public long pos; public DateTime created;
 public void Begin(string path){
  var f=new FileInfo(path);created=f.CreationTimeUtc;pos=f.Length;
 }
 public List<string> Read(string path){
  var list=new List<string>();
  using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   var stamp=File.GetCreationTimeUtc(path);
   if((Environment.OSVersion.Platform==PlatformID.Win32NT&&stamp!=created)||pos>f.Length){pos=0;created=stamp;}
   if(pos==f.Length)return list;
   f.Position=pos;var buf=new byte[262144];int n=f.Read(buf,0,buf.Length);
   if(n==0)return list;
   int last=Array.LastIndexOf(buf,(byte)10,n-1,n);
   if(last<0){if(n==buf.Length)pos+=n;return list;}
   pos+=last+1;
   foreach(var line in Encoding.UTF8.GetString(buf,0,last+1).Split('\n')){
    if(!line.Contains("[CHAT]"))continue;
    string msg=Parse(line);if(msg!=null)list.Add(msg);
   }
  }
  return list;
 }
}
public class App:Form {
 readonly string cfg=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GTNH-AE2-Discord","app.dat");
 TextBox path=new TextBox(), hook=new TextBox(), log=new TextBox();
 Button browse=new Button(), test=new Button(),start=new Button();
 Timer timer=new Timer{Interval=900};
 HttpClient client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(12)};
 Craft craft=new Craft();
 bool watching,busy,waiting;
 void Place(Control c,string t,int x,int y,int w,int h=32){
  c.Text=t;c.SetBounds(x,y,w,h);Controls.Add(c);
 }
 void Note(string s){if(log.TextLength>15000)log.Clear();log.AppendText(DateTime.Now.ToString("HH:mm:ss")+"  "+s+Environment.NewLine);}
 readonly NotifyIcon tray=new NotifyIcon();
 readonly CheckBox auto=new CheckBox();
 readonly string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"GTNH AE2 Discord.lnk");
 bool quitting,initialHide;
 void OpenSettings(){Show();WindowState=FormWindowState.Normal;Activate();}
 protected override void SetVisibleCore(bool value){
  if(value && initialHide){initialHide=false;value=false;}
  base.SetVisibleCore(value);
 }
 void SaveAuto(){
  try{
   if(auto.Checked){
    var shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
    var shortcut=shell.GetType().InvokeMember("CreateShortcut",System.Reflection.BindingFlags.InvokeMethod,null,shell,new object[]{link});
    var t=shortcut.GetType();
    t.InvokeMember("TargetPath",System.Reflection.BindingFlags.SetProperty,null,shortcut,new object[]{Application.ExecutablePath});
    t.InvokeMember("Arguments",System.Reflection.BindingFlags.SetProperty,null,shortcut,new object[]{"--tray"});
    t.InvokeMember("Save",System.Reflection.BindingFlags.InvokeMethod,null,shortcut,null);
   }else if(File.Exists(link))File.Delete(link);
   Note(auto.Checked?"로그인 자동 시작 등록됨":"로그인 자동 시작 해제됨");
  }catch(Exception ex){
   auto.Checked=File.Exists(link);
   MessageBox.Show("자동 시작 설정 실패 • "+ex.GetType().Name+"\\n현재 감시는 계속됩니다.","AE2 Discord");
  }
 }
 void MonitorLog(){
  craft=new Craft();
  if(File.Exists(path.Text))craft.Begin(path.Text);
  watching=true;waiting=false;Lock(false);timer.Start();
  tray.Text="AE2 Discord • 감시 중";
  Note("감시 중 • X를 눌러도 트레이에서 계속 실행됩니다.");
 }
 public class RepoOwner {public long id {get;set;}}
 public class Repo {public RepoOwner owner {get;set;} public long id {get;set;}}
 public class Asset {public string name {get;set;} public string digest {get;set;} public long size {get;set;}}
 public class Release {public string tag_name {get;set;} public bool prerelease {get;set;} public bool draft {get;set;} public Asset[] assets {get;set;}}
 static readonly Version current=typeof(App).Assembly.GetName().Version;
 readonly Timer updates=new Timer{Interval=21600000};
 bool checking,ready;
 static bool Verified(byte[] bytes,string digest){
  using(var h=SHA256.Create()){
   return string.Equals("sha256:"+BitConverter.ToString(h.ComputeHash(bytes)).Replace("-",""),digest,StringComparison.OrdinalIgnoreCase);
  }
 }
 async Task Check(bool manual){
  if(checking||ready)return;
  checking=true;
  try{
   using(var net=new HttpClient{Timeout=TimeSpan.FromSeconds(30),MaxResponseContentBufferSize=5242880}){
    net.DefaultRequestHeaders.UserAgent.ParseAdd("GTNH-AE2-Discord/"+current.ToString(3));
    var json=new JavaScriptSerializer();
    var repo=json.Deserialize<Repo>(await net.GetStringAsync("https://api.github.com/repos/yourhe5/GTNH-AE2-Discord"));
    if(repo.owner.id!=371410982L || repo.id!=1504296387L)throw new InvalidDataException();
    var r=json.Deserialize<Release>(await net.GetStringAsync("https://api.github.com/repos/yourhe5/GTNH-AE2-Discord/releases/latest"));
    if(r.draft||r.prerelease||!Regex.IsMatch(r.tag_name,@"^v\d+\.\d+\.\d+$"))throw new InvalidDataException();
    var next=new Version(r.tag_name.Substring(1)+".0");
    if(next<=current){if(manual)Note("최신 버전입니다.");return;}
    var a=Array.Find(r.assets,x=>x.name=="AE2Discord.exe");
    if(a==null||a.size<1024||a.size>5242880||string.IsNullOrEmpty(a.digest))throw new InvalidDataException();
    var bytes=await net.GetByteArrayAsync("https://github.com/yourhe5/GTNH-AE2-Discord/releases/download/"+r.tag_name+"/AE2Discord.exe");
    if(bytes.Length!=a.size||!Verified(bytes,a.digest))throw new InvalidDataException();
    var exe=Application.ExecutablePath;
    var tmp=exe+"."+Guid.NewGuid().ToString("N")+".tmp";
    string backup=exe+"."+current.ToString(3)+".bak";
    try{
     File.WriteAllBytes(tmp,bytes);
     var asm=System.Reflection.AssemblyName.GetAssemblyName(tmp);
     if(asm.Name!="AE2Discord"||asm.Version!=next||!Verified(File.ReadAllBytes(tmp),a.digest))throw new InvalidDataException();
     File.Move(exe,backup);
     try{File.Move(tmp,exe);}catch{File.Move(backup,exe);throw;}
     ready=true;updates.Stop();
     Note(r.tag_name+" 준비 완료 • 다음 실행부터 적용됩니다.");
    }finally{if(File.Exists(tmp))File.Delete(tmp);}
   }
  }catch(Exception e){Note("업데이트 보류 • "+e.GetType().Name+" • 기존 버전 유지");}
  finally{checking=false;}
 }
 public App(){
  Font=new Font("Malgun Gothic",10);Text="GTNH  •  AE2 Discord "+current.ToString(3);ClientSize=new Size(610,450);
  StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
  Place(new Label(),"GTNH 클라이언트 로그   /   Minecraft 폴더 → logs → latest.log",20,18,570);
  Place(path,"",20,48,456);path.ReadOnly=true;Place(browse,"파일 선택",485,45,105);
  Place(new Label(),"디스코드 웹후크 URL",20,94,570);
  Place(hook,"",20,123,570);hook.UseSystemPasswordChar=true;
  Place(test,"테스트 전송",20,171,275,42);Place(start,"저장하고 감시 시작",305,171,285,42);
  log.Multiline=true;log.ReadOnly=true;log.ScrollBars=ScrollBars.Vertical;Place(log,"",20,282,570,146);
  try{if(File.Exists(cfg)){
   var data=Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(cfg),null,DataProtectionScope.CurrentUser)).Split('\n');
   path.Text=data[0];hook.Text=data[1];
  }}catch{Note("저장된 설정을 읽지 못했습니다. 다시 입력하세요.");}
  client.DefaultRequestHeaders.UserAgent.ParseAdd("GTNH-AE2-Discord/1.3");
  Place(auto,"윈도우 로그인 시 자동 감시",20,231,290,34);
  auto.Checked=File.Exists(link);
  var save=new Button();Place(save,"자동 시작 설정 적용",315,231,275,34);
  save.Click+=(s,e)=>{if(auto.Checked&&!watching){Note("먼저 감시 시작을 눌러 주세요.");return;}SaveAuto();};
  tray.Icon=SystemIcons.Information;tray.Text="AE2 Discord • 대기";
  var menu=new ContextMenuStrip();
  menu.Items.Add("설정 열기",null,(s,e)=>OpenSettings());
  menu.Items.Add("업데이트 확인",null,async(s,e)=>{OpenSettings();if(ready)Note("다음 실행부터 새 버전이 적용됩니다.");else await Check(true);});
  var check=new ToolStripMenuItem("자동 업데이트"){CheckOnClick=true};
  var off=Path.Combine(Path.GetDirectoryName(cfg),"updates.off");
  check.Checked=!File.Exists(off);
  check.CheckedChanged+=(s,e)=>{
   try{
    Directory.CreateDirectory(Path.GetDirectoryName(cfg));
    if(check.Checked){File.Delete(off);updates.Start();}else{File.WriteAllText(off,"off");updates.Stop();}
    Note(check.Checked?"자동 업데이트 켜짐":"자동 업데이트 꺼짐");
   }catch{Note("업데이트 설정 저장 실패");}
  };
  menu.Items.Add(check);
  updates.Tick+=async(s,e)=>await Check(false);
  if(check.Checked){updates.Start();var delay=new Timer{Interval=5000};delay.Tick+=async(s,e)=>{delay.Stop();delay.Dispose();if(check.Checked)await Check(false);};delay.Start();}
  menu.Items.Add("완전히 종료",null,(s,e)=>{quitting=true;Close();});
  tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>OpenSettings();tray.Visible=true;
  FormClosing+=(s,e)=>{if(!quitting&&watching&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
  FormClosed+=(s,e)=>{timer.Stop();tray.Visible=false;tray.Dispose();client.Dispose();};
  Resize+=(s,e)=>{if(watching&&WindowState==FormWindowState.Minimized)Hide();};
  Note("감시 시작 후 자동 시작 설정을 적용하세요. 종료는 트레이 우클릭.");

  browse.Click+=(s,e)=>{using(var d=new OpenFileDialog{Filter="Minecraft 로그|latest.log",Title="GTNH 클라이언트 로그 선택"})if(d.ShowDialog()==DialogResult.OK)path.Text=d.FileName;};
  test.Click+=async(s,e)=>{if(!Valid())return; Lock(true);try{await Send("🔔 GTNH AE2 디스코드 연결 테스트");}finally{Lock(false);}};
  start.Click+=(s,e)=>{
   if(watching){timer.Stop();watching=false;tray.Text="AE2 Discord • 중지";Lock(false);Note("감시 중지");return;}
   if(!Valid())return;
   if(!File.Exists(path.Text)){Note("클라이언트의 latest.log 파일을 선택하세요.");return;}
   try{
    Directory.CreateDirectory(Path.GetDirectoryName(cfg));
    File.WriteAllBytes(cfg,ProtectedData.Protect(Encoding.UTF8.GetBytes(path.Text+"\n"+hook.Text.Trim()),null,DataProtectionScope.CurrentUser));
    MonitorLog();
   }catch(Exception ex){Note("파일 또는 설정 접근 실패 • "+ex.GetType().Name);}
  };
  timer.Tick+=async(s,e)=>{
   if(busy)return;busy=true;
   try{
    var messages=craft.Read(path.Text);
    if(waiting){Note("로그 다시 연결됨");waiting=false;}
    if(messages.Count>0)Lock(true);foreach(var msg in messages){Note("제작 완료 감지");await Send(msg);}
   }catch(Exception ex){if(!waiting)Note("로그 대기 중 • "+ex.GetType().Name);waiting=true;}
   finally{Lock(false);}
  };
  if(Array.IndexOf(Environment.GetCommandLineArgs(),"--tray")>=0 && path.Text.Length>0 && Valid()){
   try{var handle=Handle;MonitorLog();initialHide=true;}catch{Note("자동 감시 시작 실패. 로그 경로를 확인하세요.");}
  }
 }
 bool Valid(){
  if(Regex.IsMatch(hook.Text.Trim(),@"^https://(?:canary\.|ptb\.)?discord(?:app)?\.com/api/(?:v[0-9]+/)?webhooks/[0-9]+/[A-Za-z0-9_.-]+$"))return true;
  Note("디스코드 웹후크 URL 형식을 확인하세요.");return false;
 }
 void Lock(bool b){busy=b;test.Enabled=start.Enabled=!b;hook.Enabled=browse.Enabled=!watching&&!b;start.Text=watching?"감시 중지":"저장하고 감시 시작";}
 public static string Diagnose(Exception ex){
  string hint="연결 실패";
  var parts=new List<string>();
  for(var e=ex;e!=null;e=e.InnerException){
   var web=e as System.Net.WebException;
   var sock=e as System.Net.Sockets.SocketException;
   var win=e as System.ComponentModel.Win32Exception;
   if(web!=null){
    parts.Add(web.Status.ToString());
    switch(web.Status){
     case System.Net.WebExceptionStatus.NameResolutionFailure: hint="디스코드 주소 조회 실패 (DNS)";break;
     case System.Net.WebExceptionStatus.ProxyNameResolutionFailure: hint="프록시 주소 조회 실패";break;
     case System.Net.WebExceptionStatus.TrustFailure: hint="서버 인증서 확인 실패";break;
     case System.Net.WebExceptionStatus.SecureChannelFailure: hint="TLS 보안 연결 실패";break;
     case System.Net.WebExceptionStatus.ConnectFailure: hint="디스코드 서버 접속 실패";break;
     case System.Net.WebExceptionStatus.Timeout: hint="연결 시간 초과";break;
    }
   }else if(sock!=null)parts.Add(sock.SocketErrorCode+" ("+sock.NativeErrorCode+")");
   else if(win!=null)parts.Add("Windows 0x"+win.NativeErrorCode.ToString("X8"));
   else {
    if(e is System.Security.Authentication.AuthenticationException)hint="TLS 인증 실패";
    if(e is OperationCanceledException)hint="응답 시간 초과";
    parts.Add(e.GetType().Name+" 0x"+e.HResult.ToString("X8"));
   }
  }
  return hint+" • "+string.Join(" → ",parts);
 }
 async Task Send(string msg){
  try{
   var json=new JavaScriptSerializer().Serialize(new{username="GTNH • AE2",content=msg,allowed_mentions=new{parse=new string[0]},flags=4});
   for(int i=0;i<3;i++){
    using(var body=new StringContent(json,Encoding.UTF8,"application/json"))
    using(var r=await client.PostAsync(hook.Text.Trim()+"?wait=true",body)){
     int code=(int)r.StatusCode;
     if(r.IsSuccessStatusCode){Note("디스코드 전송 성공");return;}
     if(i<2&&(code==429||code>=500)){await Task.Delay(3000*(i+1));continue;}
     string reason=code==404?"웹후크를 찾을 수 없습니다. URL을 다시 복사하세요.":code==401?"웹후크 인증 실패":code==403?"접근 거부":code==429?"요청 제한. 잠시 후 다시 시도하세요.":code>=500?"서버 오류":"웹후크와 채널을 확인하세요.";
     Note("전송 실패 • HTTP "+code+" • "+reason);return;
    }
   }
  }catch(Exception ex){Note(Diagnose(ex));}
 }
 [STAThread]public static void Main(){
  System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.SystemDefault;
  System.Net.ServicePointManager.Expect100Continue=false;
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);bool first;
  using(var single=new System.Threading.Mutex(true,@"Local\GTNH-AE2-Discord-12",out first)){
   if(first)Application.Run(new App());
   else if(Environment.GetCommandLineArgs().Length==1)MessageBox.Show("이미 실행 중입니다. 시계 옆 숨겨진 아이콘에서 AE2 Discord를 더블클릭하세요.");
  }
 }
}
