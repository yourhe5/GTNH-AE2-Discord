using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
public class Stock {
 public string type,name,registry,meta;
 public long count;
 public bool craft;
 public string key {get{return type+"\t"+name+"\t"+registry+"\t"+meta;}}
 public string unit {get{return type=="F"?"mL":type=="C"?"":"개";}}
 public static List<Stock> Parse(byte[] src){
  if(src.Length>16777216)throw new InvalidDataException();
  if(src.Count(b=>b==10)>100002)throw new InvalidDataException();
  var lines=new UTF8Encoding(false,true).GetString(src).TrimEnd('\r','\n').Split('\n');
  if(lines.Length<2||lines.Length>100002||lines[0].TrimEnd('\r')!="ME1"||lines[lines.Length-1]!="END\t"+(lines.Length-2))throw new InvalidDataException();
  var output=new List<Stock>();
  for(int i=1;i<lines.Length-1;i++){
   if(lines[i].Length>2200||lines[i].Count(ch=>ch=='\t')!=5)throw new InvalidDataException();
   string[] p=lines[i].TrimEnd('\r').Split('\t');long n;
   if(p.Length!=6||p.Any(v=>v.Length>520||v.Any(ch=>char.IsControl(ch)||(ch>=0x202A&&ch<=0x202E)||(ch>=0x2066&&ch<=0x2069)))||!new[]{"I","F","C"}.Contains(p[0])||
    !long.TryParse(p[1],NumberStyles.None,CultureInfo.InvariantCulture,out n)||p[3].Trim()==""||(p[2]!="0"&&p[2]!="1"))throw new InvalidDataException();
   if(Regex.Replace(p[3],"§[a-fA-F0-9klmnor]","").Trim()=="")throw new InvalidDataException();
   output.Add(new Stock{type=p[0],name=Regex.Replace(p[3],"§[a-fA-F0-9klmnor]","").Trim(),registry=p[4],meta=p[5],count=n,craft=p[2]=="1"});
  }
  return output;
 }
 public static string Short(long n){
  if(n>=1000000000000000)return ">999T";
  if(n<10000)return n.ToString();
  long d=n>=1000000000000?1000000000000:n>=1000000000?1000000000:n>=1000000?1000000:1000;
  string u=d==1000?"k":d==1000000?"M":d==1000000000?"G":"T";
  return (n<10*d?(n/d)+"."+(n%(d)/(d/10)):(n/d).ToString())+u;
 }
 public static byte[] Bounded(string file,int limit=16777216){
  using(var f=File.OpenRead(file)){
   long length=f.Length;if(length>limit)throw new InvalidDataException();
   using(var r=new BinaryReader(f))return r.ReadBytes((int)length);
  }
 }
 public static void Write(string target,byte[] value){
  string temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.WriteAllBytes(temp,value);if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);}
  finally{if(File.Exists(temp))File.Delete(temp);}
 }
}
public static class Feed{
 public const string Current="0.4.0";
 const string url="https://raw.githubusercontent.com/yourhe5/GTNH-AE2-Discord/terminal-stable/terminal/";
 public static string Hash(byte[] bytes){
  using(var h=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
 }
 public static string NewHash(string text){
  string[] a=text.Trim().Split(' ');
  if(a.Length!=4||a[0]!="ME1"||!Regex.IsMatch(a[1],@"^[0-9]+\.[0-9]+\.[0-9]+$")||!Regex.IsMatch(a[2],"^[a-f0-9]{64}$")||!Regex.IsMatch(a[3],"^[a-f0-9]{64}$"))throw new InvalidDataException("잘못된 업데이트 정보");
  return new Version(a[1])>new Version(Current)?a[2]:null;
 }
 public static void Verify(byte[] data,string expected){
  if(data.Length<1024||data[0]!=77||data[1]!=90||Hash(data)!=expected)throw new InvalidDataException("다운로드 검증 실패");
 }
 public static string Reason(Exception ex){
  for(Exception e=ex;e!=null;e=e.InnerException){
   if(e is TimeoutException||e is OperationCanceledException)return "연결 시간 초과";
   if(e is System.Security.Authentication.AuthenticationException)return "TLS 연결 또는 인증서 확인 실패";
   var web=e as System.Net.WebException;
   if(web!=null)return "네트워크 오류 ("+web.Status+")";
   var sock=e as System.Net.Sockets.SocketException;
   if(sock!=null)return "연결 오류 ("+sock.SocketErrorCode+")";
  }
  return ex.GetBaseException().Message;
 }
 public static async Task<byte[]> Get(System.Net.Http.HttpClient c,bool verified,string hash){
  string branch=verified?"terminal-verified":"terminal-stable";
  string file=hash==null?"stable.txt":"METerminal.exe";
  string stage=verified?"교차 검증":hash==null?"버전 확인":"실행 파일 다운로드";
  string first="";
  for(int i=0;i<2;i++){
   string address=i==0?url.Replace("terminal-stable",branch)+file+(hash==null?"":"?v="+hash):
    "https://api.github.com/repos/yourhe5/GTNH-AE2-Discord/contents/terminal/"+file+"?ref="+branch;
   try{
    using(var req=new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get,address)){
     if(i==1)req.Headers.Accept.ParseAdd("application/vnd.github.raw+json");
     using(var resp=await c.SendAsync(req)){
      if(!resp.IsSuccessStatusCode)throw new IOException("HTTP "+(int)resp.StatusCode);
      byte[] bytes=await resp.Content.ReadAsByteArrayAsync();
      if(hash==null&&bytes.Length>256)throw new InvalidDataException("배포 정보 크기 오류");
      return bytes;
     }
    }
   }catch(Exception e)when(e is IOException||e is System.Net.Http.HttpRequestException||e is OperationCanceledException||e is System.Net.WebException){
    if(i==0)first=Reason(e);
    else throw new IOException(stage+" 실패\nGitHub Raw · "+first+"\nGitHub API · "+Reason(e));
   }
  }
  throw new IOException(stage);
 }
 public static async Task<byte[]> Check(System.Net.Http.HttpClient c){
  string manifest=Encoding.UTF8.GetString(await Get(c,false,null)).Trim();
  string hash=NewHash(manifest);
  if(hash==null)return null;
  if(Encoding.UTF8.GetString(await Get(c,true,null)).Trim()!=manifest)throw new InvalidDataException("배포 정보 불일치 · 잠시 후 다시 확인하세요.");
  byte[] data=await Get(c,false,hash);
  Verify(data,hash);return data;
 }
 public static async Task<byte[]> Download(){
  using(var h=new System.Net.Http.HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})
  using(var c=new System.Net.Http.HttpClient(h)){
   c.DefaultRequestHeaders.CacheControl=new System.Net.Http.Headers.CacheControlHeaderValue{NoCache=true};c.Timeout=TimeSpan.FromSeconds(15);c.MaxResponseContentBufferSize=8388608;
   c.DefaultRequestHeaders.UserAgent.ParseAdd("METerminal/"+Current);
   return await Check(c);

  }
 }
}
public static class Bundle {
 public static string Prepare(string app,string local,System.Reflection.Assembly exe) {
  using(var stream=exe.GetManifestResourceStream("ME.pack")){
   string dir=Path.Combine(local,"resources-040");
   if(stream==null){
    if(!File.Exists(Path.Combine(dir,"complete"))&&File.Exists(Path.Combine(local,"resources-032","complete")))dir=Path.Combine(local,"resources-032");
    if(File.Exists(Path.Combine(dir,"complete"))&&File.Exists(Path.Combine(dir,"assets","frame.png")))return dir;
    if(File.Exists(Path.Combine(app,"assets","frame.png")))return app;
    throw new FileNotFoundException("자동 업데이트용 파일만 있습니다. 0.4.0 단독 실행판을 사용하세요.");
   }
   Directory.CreateDirectory(dir);
   using(var r=new BinaryReader(stream,Encoding.UTF8,true)){
    int count=r.ReadInt32();
    if(count!=60)throw new InvalidDataException("파일 수 오류");
    for(int i=0;i<count;i++){
     string name=r.ReadString();
     if(!Regex.IsMatch(name,@"^(assets/([0-9]+\.gz|index\.gz|frame\.png|thumb\.png|demo\.tsv|alias\.txt|mobile\.tpl)|OC/me\.lua|README\.txt)$"))throw new InvalidDataException("지원하지 않는 파일");
     int len=r.ReadInt32();if(len<1||len>2097152)throw new InvalidDataException(name);
     string hash=r.ReadString();byte[] data=r.ReadBytes(len);
     if(data.Length!=len||Feed.Hash(data)!=hash)throw new InvalidDataException(name+" · 내장 파일 검사 실패");
     string path=Path.Combine(dir,name.Replace('/',Path.DirectorySeparatorChar));
     Directory.CreateDirectory(Path.GetDirectoryName(path));
     if(File.Exists(path)&&new FileInfo(path).Length==len&&Feed.Hash(File.ReadAllBytes(path))==hash)continue;
     try{Stock.Write(path,data);}catch(IOException){if(!File.Exists(path)||Feed.Hash(File.ReadAllBytes(path))!=hash)throw;}
    }
    if(stream.Position!=stream.Length)throw new InvalidDataException("내장 파일 길이 오류");
   }
   string mark=Path.Combine(dir,"complete");
   if(!File.Exists(mark))File.WriteAllText(mark,"0.4.0");
   return dir;
  }
 }
}
class Terminal:Form{
 bool listMode; readonly Button layout=new Button();
 readonly Button update=new Button();
 readonly Timer checks=new Timer{Interval=21600000};
 async Task CheckUpdate(bool manual){
  if(!update.Enabled||IsDisposed)return;
  update.Enabled=false;update.Text="확인 중";
  string tmp=null;
  try{
   var data=await Feed.Download();
   if(IsDisposed)return;
   if(data==null){if(manual)MainError("최신 버전입니다.  "+Feed.Current);return;}
   if(OwnedForms.Length!=0||!Enabled||reading||pendingToken!=""){if(manual)MainError("창을 닫고 잠시 후 다시 확인하세요.");return;}
   if(!String.Equals(Path.GetFileName(Application.ExecutablePath),"METerminal.exe",StringComparison.OrdinalIgnoreCase))throw new IOException("실행 파일 이름을 METerminal.exe로 유지하세요.");
   string id=Guid.NewGuid().ToString("N");
   tmp=Path.Combine(root,"ME-update-"+id+".exe");
   using(var s=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))s.Write(data,0,data.Length);
   using(var guard=File.Open(tmp,FileMode.Open,FileAccess.Read,FileShare.Read)){
   Feed.Verify(Stock.Bounded(tmp,8388608),Feed.Hash(data));
   Process.Start(new ProcessStartInfo(tmp,"--apply "+Process.GetCurrentProcess().Id+" "+id){UseShellExecute=false,WorkingDirectory=root});}
   tmp=null;Close();
  }catch(Exception ex){if(!IsDisposed){tip.SetToolTip(update,"업데이트 실패 · "+ex.Message);if(manual)MainError("기존 버전을 유지합니다.\n"+ex.Message);}}
  finally{if(tmp!=null)try{File.Delete(tmp);}catch{}if(!IsDisposed){update.Enabled=true;update.Text="업데이트";}}
 }
 static void Apply(int pid,string id){
  string target=Path.Combine(root,"METerminal.exe"),copy=target+"."+id+".tmp",bak=target+"."+id+".bak";
  if(Path.GetFileName(Application.ExecutablePath)!="ME-update-"+id+".exe")return;
  bool replaced=false;
  try{
   try{using(var old=Process.GetProcessById(pid)){if(!old.WaitForExit(30000))throw new TimeoutException();}}catch(ArgumentException){}
   if(!File.Exists(target)||(File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)throw new IOException("설치 경로 확인 필요");
   File.Copy(Application.ExecutablePath,copy);
   Feed.Verify(Stock.Bounded(copy,8388608),Feed.Hash(Stock.Bounded(Application.ExecutablePath,8388608)));
   using(var ready=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,"Local\\METerminal"+id)){
    File.Replace(copy,target,bak);replaced=true;
    using(var app=Process.Start(new ProcessStartInfo(target,"--ready "+id){UseShellExecute=false,WorkingDirectory=root})){
     for(int i=0;i<120;i++){
      if(ready.WaitOne(250)){try{File.Delete(bak);}catch{}return;}
      if(app.HasExited)throw new IOException("새 버전이 종료되었습니다.");
     }
     MainError("시작 확인 지연. 이전 버전은 이 파일에 보관했습니다.\n"+bak);return;
    }
   }
  }catch(Exception e){
   if(replaced)File.Replace(bak,target,null);
   MainError("업데이트 적용 실패\n"+e.Message);
   if(File.Exists(target)&&(File.GetAttributes(target)&FileAttributes.ReparsePoint)==0)Process.Start(new ProcessStartInfo(target,"--skip"){UseShellExecute=false});
  }finally{try{File.Delete(copy);}catch{}}
 }

 static readonly string root=AppDomain.CurrentDomain.BaseDirectory,local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GTNH-ME-Terminal");
 static readonly string cfg=Path.Combine(local,"source.txt"),cache=Path.Combine(local,"last.tsv"),pins=Path.Combine(local,"pins.txt");
 static string content,assets;
 static string Asset(string n){return Path.Combine(assets,n);}
 readonly Dictionary<string,int> index=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
 readonly Dictionary<string,string> aliases=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 readonly Dictionary<int,byte[]> pages=new Dictionary<int,byte[]>();
 readonly Dictionary<int,Bitmap> images=new Dictionary<int,Bitmap>();
 readonly Dictionary<string,long> goals=new Dictionary<string,long>();
 readonly string targets=Path.Combine(local,"goals.txt");
 readonly HashSet<string> stars=new HashSet<string>();
 readonly Bitmap frame,bar;
 static Bitmap Picture(string name){
  try{using(var img=Image.FromFile(Asset(name)))return new Bitmap(img);}
  catch(Exception e){throw new InvalidDataException(name+" 열기 실패 · "+e.Message,e);}
 }
 readonly TextBox query=new TextBox{BorderStyle=BorderStyle.None,BackColor=Color.FromArgb(139,139,139),ForeColor=Color.White,MaxLength=120};
 readonly ToolTip tip=new ToolTip{InitialDelay=100,ReshowDelay=60,AutoPopDelay=10000,ShowAlways=true};
 readonly Timer timer=new Timer{Interval=3000};
 readonly Button phone=new Button(),connect=new Button(),sample=new Button(),files=new Button(),help=new Button();
 readonly Label status=new Label{TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.Silver,AutoEllipsis=true};
 List<Stock> stock=new List<Stock>(),shown=new List<Stock>();
 string watch="",lastTip="",note="",fault="";
 DateTime stamp,attempt;
 int top,left,row,sort=1,kind,view,zoom,hover=-1;
 bool cpu,reverse,pinned,auto=true,remember,reading,drag;
 double z=1;
 static readonly string[] orders={"기본","수량","이름","모드"},views={"전체","제작 가능","즐겨찾기","목표 미달"};
 static readonly string[] tools={"정렬 기준","표시 항목","정렬 방향","자동 검색","검색어 기억","화면 크기","아이템 필터","유체 필터","즐겨찾기 먼저","제작 CPU","항목 필터"};
 static readonly string[] nums={"0e11131519110e","040c040404040e","0e11010204081f","1e01010e01110e","02060a121f0202","1f101e0101110e","0608101e11110e","1f010204080808","0e11110e11110e","0e11110f01020c","10101214181412","111b1515111111","0e11101711110e","1f040404040404","00000000000001"};
 static void MainError(string msg){MessageBox.Show(msg,"GTNH ME Terminal");}
 Bitmap states;
 void InitStates(){
  try{
   string raw=Mobile.Template(Stock.Bounded(Asset("mobile.tpl"),1048576));
   const string tag="\"states\":\"";int a=raw.IndexOf(tag,StringComparison.Ordinal);
   if(a<0)return;a+=tag.Length;int b=raw.IndexOf('"',a);
   using(var str=new MemoryStream(Convert.FromBase64String(raw.Substring(a,b-a))))
   using(var img=Image.FromStream(str))if(img.Width==256&&img.Height==256)states=new Bitmap(img);
  }catch(InvalidDataException){}catch(IOException){}catch(FormatException){}catch(ArgumentException){}
 }
 void ControlsAE(Graphics g){
  if(states==null)return;
  int[] tiles={new[]{64,17,16,19}[sort],new[]{18,19,230,93}[view],reverse?49:48,auto?36:35,remember?39:40,208+zoom,55,56,168};
  for(int i=0;i<9;i++){
   int x=i<6?60:6,y=78+(i%6)*60;
   foreach(int id in new[]{255,tiles[i]}){
    g.DrawImage(states,new Rectangle(x,y,48,48),id%16*16,id/16*16,16,16,GraphicsUnit.Pixel);
   }
  }
 }

 void LoadIndex(){
  using(var s=new StreamReader(new GZipStream(File.OpenRead(Asset("index.gz")),CompressionMode.Decompress))){
   string l;while((l=s.ReadLine())!=null){int i=l.LastIndexOf('\t'),n;if(i>0&&int.TryParse(l.Substring(i+1),out n)&&n>=0&&n<52928)index[l.Substring(0,i)]=n;}
  }
  foreach(var l in File.ReadLines(Asset("alias.txt"))){var a=l.Split('\t');if(a.Length==2)aliases[a[0]]=a[1];}
 }
 Bitmap IconFor(string name){
  int id;if(!index.TryGetValue(name,out id)&&!index.TryGetValue(name.Replace("_"," "),out id))return null;
  Bitmap b;if(images.TryGetValue(id,out b))return b;
  int page=id/1024;byte[] buf;
  if(!pages.TryGetValue(page,out buf)){
   using(var s=new GZipStream(File.OpenRead(Asset(page+".gz")),CompressionMode.Decompress)){
    buf=new byte[1048576];int pos=0,n;while(pos<buf.Length&&(n=s.Read(buf,pos,buf.Length-pos))>0)pos+=n;
    if(pos<(id%1024+1)*1024)return null;
   }
   pages[page]=buf;
  }
  if(images.Count>=2048){foreach(var prev in images.Values)prev.Dispose();images.Clear();}
  b=new Bitmap(16,16,PixelFormat.Format32bppArgb);var bits=b.LockBits(new Rectangle(0,0,16,16),ImageLockMode.WriteOnly,b.PixelFormat);
  try{Marshal.Copy(buf,id%1024*1024,bits.Scan0,1024);}finally{b.UnlockBits(bits);}images[id]=b;return b;
 }
 void Btn(Button b,string title,Action act){
  b.Text=title;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=1;b.FlatAppearance.BorderColor=Color.FromArgb(83,89,96);b.FlatAppearance.MouseOverBackColor=Color.FromArgb(66,88,107);b.Padding=Padding.Empty;b.ForeColor=Color.Gainsboro;b.BackColor=Color.FromArgb(48,50,54);b.Click+=(s,e)=>act();Controls.Add(b);
 }
 static string Support(){
  string dir=Path.Combine(local,"support-040");
  Directory.CreateDirectory(Path.Combine(dir,"OC"));
  try{
   Stock.Write(Path.Combine(dir,"OC/me.lua"),Convert.FromBase64String("LS0gR1ROSCAyLjkuIFJlYWQtb25seSBieSBkZWZhdWx0LiBFeHBsaWNpdCBjcmFmdCBtb2RlIGFjY2VwdHMgbG9jYWwgcmVxdWVzdHMuCmxvY2FsIGMsdGVybSxldmVudD1yZXF1aXJlKCJjb21wb25lbnQiKSxyZXF1aXJlKCJ0ZXJtIikscmVxdWlyZSgiZXZlbnQiKQpsb2NhbCBncHU9Yy5ncHUKbG9jYWwgZnVuY3Rpb24gY2xlYW4oeCkgcmV0dXJuIHRvc3RyaW5nKHggb3IgIiIpOmdzdWIoIlslY10iLCIgIik6c3ViKDEsOTApIGVuZApsb2NhbCBmdW5jdGlvbiB3aG9sZShuKSByZXR1cm4gc3RyaW5nLmZvcm1hdCgiJS4wZiIsbikgZW5kCi0tIFJlYWQtb25seSBNRSBzbmFwc2hvdHMuIFRoZSByZWFkZXIgcmVqZWN0cyBpbmNvbXBsZXRlIGZpbGVzLgpsb2NhbCBjb21wdXRlcj1yZXF1aXJlKCJjb21wdXRlciIpCmxvY2FsIG5leHRTdG9jaz0wCmxvY2FsIHN0b2NrU3RhdGU9IkludmVudG9yeSB3YWl0aW5nIgpsb2NhbCBmdW5jdGlvbiBmaWVsZCh2KQogIGxvY2FsIHM9dG9zdHJpbmcodiBvciAiIik6Z3N1YigiWyVjXSIsIiAiKQogIGlmICNzPjQ4MCB0aGVuIGVycm9yKCJMYWJlbCB0b28gbG9uZyIpIGVuZAogIHJldHVybiBzCmVuZAotLSBFeHBsaWNpdCBvcHQtaW4gb25seS4gVGhlIGxvY2FsIE9DIGRpc2sgaXMgdGhlIHRydXN0IGJvdW5kYXJ5Lgpsb2NhbCBlbmFibGVkPSguLi4pPT0iY3JhZnQiCmxvY2FsIHRva2VuLGRlYWRsaW5lLGpvYixsYXN0LGpvYkF0LGN5Y2xlPW5pbCwwLG5pbCxuaWwsMCwwCmxvY2FsIGZ1bmN0aW9uIHB1dChwYXRoLGJvZHkpCiBsb2NhbCBmPWFzc2VydChpby5vcGVuKHBhdGgsInciKSk7YXNzZXJ0KGY6d3JpdGUoYm9keSkpO2Fzc2VydChmOmZsdXNoKCkpO2Y6Y2xvc2UoKQplbmQKbG9jYWwgZnVuY3Rpb24gYWNrKGNvZGUpCiBwdXQoIi9tZS1yZXBseS50eHQiLCJNRTQgIi4ubGFzdC4uIiAiLi5jb2RlLi4iXG4iKQplbmQKbG9jYWwgZnVuY3Rpb24gb3JkZXIoKQogaWYgbm90IGVuYWJsZWQgdGhlbiByZXR1cm4gZW5kCiBsb2NhbCBub3c9Y29tcHV0ZXIudXB0aW1lKCkKIGlmIGpvYiB0aGVuCiAgaWYgam9iLmlzQ29tcHV0aW5nKCkgdGhlbgogICBpZiBub3ctam9iQXQ+OTAgdGhlbiBhY2soInVua25vd24iKTtqb2I9bmlsIGVuZAogIGVsc2UKICAgaWYgam9iLmhhc0ZhaWxlZCgpIHRoZW4gYWNrKCJmYWlsZWQiKQogICBlbHNlaWYgam9iLmlzQ2FuY2VsZWQoKSB0aGVuIGFjaygiY2FuY2VsbGVkIikKICAgZWxzZWlmIGpvYi5pc0RvbmUoKSB0aGVuIGFjaygiZG9uZSIpCiAgIGVsc2UgYWNrKCJzdGFydGVkIikgZW5kCiAgIGpvYj1uaWwKICBlbmQKICByZXR1cm4KIGVuZAogaWYgbm90IHRva2VuIG9yIG5vdz5kZWFkbGluZSB0aGVuCiAgY3ljbGU9Y3ljbGUrMQogIHRva2VuPXN0cmluZy5mb3JtYXQoIiVkLSVkLSVkLSVkIixtYXRoLmZsb29yKG9zLnRpbWUoKSksbWF0aC5mbG9vcihub3cqMTAwMCksY3ljbGUsbWF0aC5yYW5kb20oMSw5OTk5OTk5KSkKICBkZWFkbGluZT1ub3crMzUKIGVuZAogbG9jYWwgcGF0aD0iL21lLW9yZGVyLSIuLnRva2VuLi4iLnR4dCIKIGxvY2FsIGY9aW8ub3BlbihwYXRoLCJyIikKIGlmIG5vdCBmIHRoZW4gcHV0KCIvbWUtcmVhZHkudHh0IiwiTUU0ICIuLnRva2VuLi4iXG4iKTtyZXR1cm4gZW5kCiBsb2NhbCBsaW5lPWY6cmVhZCgyMDQ5KSBvciAiIjtmOmNsb3NlKCkKIGxhc3Q9dG9rZW47dG9rZW49bmlsCiBvcy5yZW1vdmUocGF0aCkKIHB1dCgiL21lLXJlYWR5LnR4dCIsIkJVU1lcbiIpCiBsb2NhbCBrZXksdHlwLGlkLG1ldGEsbmFtZSxxdWFudGl0eT1saW5lOm1hdGNoKCJeTUU0XHQoWyVkJS1dKylcdChbSUZdKVx0KFteJWNdKylcdCglZCspXHQoW14lY10rKVx0KCVkKylcbiQiKQogbG9jYWwgYW1vdW50PXRvbnVtYmVyKHF1YW50aXR5KQogaWYga2V5fj1sYXN0IG9yIG5vdCBhbW91bnQgb3IgYW1vdW50PDEgb3IgYW1vdW50PjEwMDAwMDAwMDAgb3IgI2xpbmU+MjA0OCB0aGVuIGFjaygiaW52YWxpZCIpO3JldHVybiBlbmQKIGxvY2FsIG1lPWFzc2VydChjLm1lX2ludGVyZmFjZSkKIGxvY2FsIG9rLHJlY2lwZT1wY2FsbChmdW5jdGlvbigpCiAgbG9jYWwgb3B0aW9ucz1hc3NlcnQobWUuZ2V0Q3JhZnRhYmxlcyh7bmFtZT1pZH0pKQogIGxvY2FsIGZvdW5kLGNvdW50PW5pbCwwCiAgZm9yIF8sciBpbiBpcGFpcnMob3B0aW9ucykgZG8KICAgbG9jYWwgeD1yLmdldFN0YWNrKCkKICAgbG9jYWwgbGFiZWw9KHgubGFiZWwgb3IgeC5kaXNwbGF5TmFtZSBvciB4Lm5hbWUgb3IgIiIpOmdzdWIoIsKnW2EtZkEtRjAtOWtsbW5vcl0iLCIiKTpnc3ViKCJeJXMrIiwiIik6Z3N1YigiJXMrJCIsIiIpCiAgIGlmIHgubmFtZT09aWQgYW5kIGxhYmVsPT1uYW1lIGFuZCB0b251bWJlcih4LmRhbWFnZSBvciB4Lm1ldGFkYXRhIG9yIDApPT10b251bWJlcihtZXRhKSB0aGVuCiAgICBmb3VuZD1yOyBjb3VudD1jb3VudCsxCiAgIGVuZAogIGVuZAogIGlmIGNvdW50PT0xIHRoZW4gcmV0dXJuIGZvdW5kIGVuZAogZW5kKQogaWYgbm90IG9rIG9yIG5vdCByZWNpcGUgdGhlbiBhY2soImFtYmlndW91cyIpO3JldHVybiBlbmQKIGFjaygiY29tcHV0aW5nIikKIGxvY2FsIHNlbnQsc3RhdHVzPXBjYWxsKGZ1bmN0aW9uKClyZXR1cm4gcmVjaXBlLnJlcXVlc3QoYW1vdW50KWVuZCkKIGlmIG5vdCBzZW50IG9yIG5vdCBzdGF0dXMgdGhlbiBhY2soInVua25vd24iKTtyZXR1cm4gZW5kCiBqb2I9c3RhdHVzO2pvYkF0PW5vdwplbmQKbG9jYWwgZnVuY3Rpb24gZGV0YWlscygpCiBsb2NhbCByZXN1bHQ9eyJDUFU0In0KIGZvciBpLHggaW4gaXBhaXJzKGFzc2VydChjLm1lX2ludGVyZmFjZS5nZXRDcHVzKCkpKSBkbwogIGlmIHguYnVzeSB0aGVuCiAgIGZvciBfLHNlY3Rpb24gaW4gaXBhaXJzKHsiYWN0aXZlSXRlbXMiLCJwZW5kaW5nSXRlbXMiLCJzdG9yZWRJdGVtcyJ9KSBkbwogICAgbG9jYWwgb2ssaXRlbXM9cGNhbGwoZnVuY3Rpb24oKXJldHVybiB4LmNwdVtzZWN0aW9uXSgpZW5kKQogICAgaWYgb2sgYW5kIHR5cGUoaXRlbXMpPT0idGFibGUiIHRoZW4KICAgICBmb3Igaix2IGluIGlwYWlycyhpdGVtcykgZG8KICAgICAgaWYgaj42NCBvciAjcmVzdWx0Pj0zNTAgdGhlbiBicmVhayBlbmQKICAgICAgcmVzdWx0WyNyZXN1bHQrMV09dGFibGUuY29uY2F0KHsiQ1BVICIuLmksc2VjdGlvbixmaWVsZCh2LmxhYmVsIG9yIHYubmFtZSksd2hvbGUodi5zaXplIG9yIHYuYW1vdW50IG9yIDApfSwiXHQiKQogICAgIGVuZAogICAgZW5kCiAgIGVuZAogIGVuZAogZW5kCiByZXN1bHRbI3Jlc3VsdCsxXT0iRU5EIgogcHV0KCIvbWUtY3B1LnRzdiIsdGFibGUuY29uY2F0KHJlc3VsdCwiXG4iKS4uIlxuIikKZW5kCgpsb2NhbCBmdW5jdGlvbiBleHBvcnQoZmlsZSxtZSkKICBsb2NhbCBuPTAKICBsb2NhbCBmdW5jdGlvbiByb3codCx4LGlkKQogICAgbG9jYWwgYW1vdW50PXRvbnVtYmVyKHguc2l6ZSBvciB4LmFtb3VudCBvciB4LmNvdW50IG9yIHguc3RhY2tTaXplKQogICAgbG9jYWwgbGFiZWw9eC5sYWJlbCBvciB4LmRpc3BsYXlOYW1lIG9yIHgubmFtZQogICAgbG9jYWwgY3JhZnQ9eC5pc0NyYWZ0YWJsZSBvciB4LmNyYWZ0YWJsZSBvciB4LmlzQ3JhZnRpbmdQYXR0ZXJuCiAgICBpZiBub3QgbGFiZWwgb3Igbm90IGFtb3VudCBvciBhbW91bnQ8MCB0aGVuIGVycm9yKCJJbnZhbGlkICIuLnQuLiIgcmVjb3JkIikgZW5kCiAgICBpZiB0fj0iQyIgYW5kIGFtb3VudD09MCBhbmQgbm90IGNyYWZ0IHRoZW4gcmV0dXJuIGVuZAogICAgbj1uKzEKICAgIGlmIG4+MTAwMDAwIHRoZW4gZXJyb3IoIkludmVudG9yeSB0b28gbGFyZ2UiKSBlbmQKICAgIGFzc2VydChmaWxlOndyaXRlKHQsIlx0Iix3aG9sZShhbW91bnQpLCJcdCIsY3JhZnQgYW5kICIxIiBvciAiMCIsIlx0IixmaWVsZChsYWJlbCksIlx0IixmaWVsZChpZCBvciB4Lm5hbWUpLCJcdCIsZmllbGQoeC5kYW1hZ2Ugb3IgeC5tZXRhZGF0YSBvciAwKSwiXG4iKSkKICAgIGlmIG4lMTYwPT0wIHRoZW4gb3Muc2xlZXAoMCkgZW5kCiAgZW5kCiAgYXNzZXJ0KGZpbGU6d3JpdGUoIk1FMVxuIikpCiAgaWYgbWUuYWxsSXRlbXMgdGhlbgogICAgbG9jYWwgaXQ9YXNzZXJ0KG1lLmFsbEl0ZW1zKCkpCiAgICBmb3IgeCBpbiBpdCBkbyByb3coIkkiLHgpIGVuZAogIGVsc2UKICAgIGZvciBfLHggaW4gaXBhaXJzKGFzc2VydChtZS5nZXRJdGVtc0luTmV0d29yaygpKSkgZG8gcm93KCJJIix4KSBlbmQKICBlbmQKICBmb3IgXyx4IGluIGlwYWlycyhhc3NlcnQobWUuZ2V0Rmx1aWRzSW5OZXR3b3JrKCkpKSBkbyByb3coIkYiLHgpIGVuZAogIGZvciBpLHggaW4gaXBhaXJzKGFzc2VydChtZS5nZXRDcHVzKCkpKSBkbwogICAgaWYgeC5idXN5IHRoZW4KICAgICAgbG9jYWwgb2ssb3V0PXBjYWxsKGZ1bmN0aW9uKCkgcmV0dXJuIHguY3B1LmZpbmFsT3V0cHV0KCkgZW5kKQogICAgICBpZiBvayBhbmQgdHlwZShvdXQpPT0idGFibGUiIGFuZCAob3V0LnNpemUgb3Igb3V0LmFtb3VudCkgdGhlbgogICAgICAgIHJvdygiQyIsb3V0LCJDUFUgIi4uaSkKICAgICAgZWxzZQogICAgICAgIHJvdygiQyIse2xhYmVsPSJPdXRwdXQgdW5hdmFpbGFibGUiLHNpemU9MH0sIkNQVSAiLi5pKQogICAgICBlbmQKICAgIGVuZAogIGVuZAogIGFzc2VydChmaWxlOndyaXRlKCJFTkRcdCIsdG9zdHJpbmcobiksIlxuIikpCiAgYXNzZXJ0KGZpbGU6Zmx1c2goKSkKICByZXR1cm4gbgplbmQKbG9jYWwgZnVuY3Rpb24gc25hcHNob3QoKQogIGxvY2FsIG1lPWFzc2VydChjLm1lX2ludGVyZmFjZSwiTUUgSW50ZXJmYWNlIHVuYXZhaWxhYmxlIikKICBsb2NhbCBmPWFzc2VydChpby5vcGVuKCIvbWUtc3RvY2sudHN2IiwidyIpKQogIGxvY2FsIG9rLG49cGNhbGwoZXhwb3J0LGYsbWUpCiAgbG9jYWwgZG9uZSxlcnI9ZjpjbG9zZSgpCiAgaWYgbm90IG9rIHRoZW4gZXJyb3IobikgZW5kCiAgaWYgZG9uZT09ZmFsc2Ugb3IgZXJyIHRoZW4gZXJyb3IoZXJyIG9yICJEaXNrIGZ1bGwiKSBlbmQKICByZXR1cm4gbgplbmQKCmxvY2FsIHByZXY9e30KbG9jYWwgZnVuY3Rpb24gc2NhbigpCiAgbG9jYWwgY3B1cz1hc3NlcnQoYy5tZV9pbnRlcmZhY2UuZ2V0Q3B1cygpKQogIGxvY2FsIGxpc3QsbmV4dFN0YXRlPXt9LHt9CiAgZm9yIGkseCBpbiBpcGFpcnMoY3B1cykgZG8KICAgIGxvY2FsIGtleT1pLi4iOiIuLih4Lm5hbWUgb3IgIiIpLi4iOiIuLnRvc3RyaW5nKHguc3RvcmFnZSkKICAgIG5leHRTdGF0ZVtrZXldPXtpZGxlPW5vdCB4LmJ1c3l9CiAgICBpZiB4LmJ1c3kgdGhlbgogICAgICBsb2NhbCBvayxpdGVtLHdoeT1wY2FsbChmdW5jdGlvbigpIHJldHVybiB4LmNwdS5maW5hbE91dHB1dCgpIGVuZCkKICAgICAgbG9jYWwgbmFtZT1vayBhbmQgdHlwZShpdGVtKT09InRhYmxlIiBhbmQgKGl0ZW0ubGFiZWwgb3IgaXRlbS5kaXNwbGF5TmFtZSBvciBpdGVtLm5hbWUpCiAgICAgIGxvY2FsIHNpemU9bmFtZSBhbmQgdG9udW1iZXIoaXRlbS5zaXplKQogICAgICBsb2NhbCBsYWJlbD1uYW1lIGFuZCBjbGVhbihuYW1lKSBvciAod2h5PT0iTm8gY3JhZnRpbmcgbW9uaXRvciIgYW5kICJObyBDcmFmdGluZyBNb25pdG9yIiBvciAiSXRlbSB1bmF2YWlsYWJsZSIpCiAgICAgIGlmIHNpemUgYW5kIHNpemU+MCB0aGVuCiAgICAgICAgbG9jYWwgb2xkPXByZXZba2V5XQogICAgICAgIGxvY2FsIGluaXRpYWwKICAgICAgICBpZiBvbGQgYW5kIG9sZC5pZGxlIHRoZW4gaW5pdGlhbD1zaXplCiAgICAgICAgZWxzZWlmIG9sZCBhbmQgb2xkLmxhYmVsPT1sYWJlbCBhbmQgb2xkLmxlZnQgYW5kIHNpemU8PW9sZC5sZWZ0IHRoZW4gaW5pdGlhbD1vbGQuaW5pdGlhbCBlbmQKICAgICAgICBuZXh0U3RhdGVba2V5XT17aW5pdGlhbD1pbml0aWFsLGxhYmVsPWxhYmVsLGxlZnQ9c2l6ZX0KICAgICAgICBpZiBpbml0aWFsIHRoZW4KICAgICAgICAgIGxhYmVsPWxhYmVsLi4iICB+Ii4ud2hvbGUoaW5pdGlhbC1zaXplKS4uIi8iLi53aG9sZShpbml0aWFsKS4uIiAoIi4ubWF0aC5mbG9vcigxMDAqKGluaXRpYWwtc2l6ZSkvaW5pdGlhbCkuLiIlKSIKICAgICAgICBlbHNlIGxhYmVsPWxhYmVsLi4iICBsZWZ0ICIuLndob2xlKHNpemUpIGVuZAogICAgICBlbmQKICAgICAgbGlzdFsjbGlzdCsxXT0iQ1BVICIuLmkuLiIgICIuLmxhYmVsCiAgICBlbmQKICBlbmQKICBwcmV2PW5leHRTdGF0ZQogIHJldHVybiAjY3B1cyxsaXN0CmVuZApsb2NhbCBmdW5jdGlvbiB1cGRhdGUoKQogIGxvY2FsIGdvb2QsdG90YWwsam9icz1wY2FsbChzY2FuKQogIGlmIG5vdCBnb29kIHRoZW4gdG90YWwsam9icz0tMSx7fSBwcmV2PXt9IGVuZAogIGxvY2FsIGRhdGE9eyJHVE5IMiIsdG9zdHJpbmcodG90YWwpfQogIGZvciBpPTEsNSBkbyBkYXRhWyNkYXRhKzFdPSItIiBlbmQgLS0gcmVzZXJ2ZWQgR1ROSDIgZmllbGRzCiAgZm9yIF8scyBpbiBpcGFpcnMoam9icykgZG8gZGF0YVsjZGF0YSsxXT1zIGVuZAogIGRhdGFbI2RhdGErMV09IkVORCIKICBsb2NhbCBmaWxlLGVycj1pby5vcGVuKCIvZ3RuaC1zdGF0dXMudHh0IiwidyIpCiAgaWYgZmlsZSB0aGVuCiAgICAtLSBPcGVuT1MgY2xvc2UoKSByZXR1cm5zIG5vIHZhbHVlIG9uIHN1Y2Nlc3MuIEZsdXNoIGV4cGxpY2l0bHkgdG8gY2F0Y2ggSS9PIGVycm9ycy4KICAgIGxvY2FsIHNhdmVkLHdoeT1maWxlOndyaXRlKHRhYmxlLmNvbmNhdChkYXRhLCJcbiIpLi4iXG4iKQogICAgaWYgc2F2ZWQgdGhlbiBzYXZlZCx3aHk9ZmlsZTpmbHVzaCgpIGVuZAogICAgbG9jYWwgY2xvc2VkLGNsb3NlRXJyPWZpbGU6Y2xvc2UoKQogICAgaWYgbm90IHNhdmVkIHRoZW4gZXJyPXdoeSBvciAiV3JpdGUgZmFpbGVkIgogICAgZWxzZWlmIGNsb3NlZD09ZmFsc2Ugb3IgY2xvc2VFcnIgdGhlbiBlcnI9Y2xvc2VFcnIgb3IgIkNsb3NlIGZhaWxlZCIgZW5kCiAgZWxzZQogICAgZXJyPWVyciBvciAiT3BlbiBmYWlsZWQiCiAgZW5kCiAgbG9jYWwgdyxoPWdwdS5nZXRSZXNvbHV0aW9uKCkKICBsb2NhbCBmdW5jdGlvbiByb3coeSxzLGNvbG9yKQogICAgaWYgeT5oIHRoZW4gcmV0dXJuIGVuZAogICAgZ3B1LnNldEZvcmVncm91bmQoY29sb3Igb3IgMHhFNkVCRjUpCiAgICBncHUuZmlsbCgxLHksdywxLCIgIikKICAgIGdwdS5zZXQoMix5LHM6c3ViKDEsdy0yKSkKICBlbmQKICByb3coMSwiR1ROSCAgIC8gICBBRTIgQ1JBRlRJTkcgICAgICAiLi5vcy5kYXRlKCIlSDolTTolUyIpLDB4RjhDQjU3KQogIHJvdygzLGdvb2QgYW5kICgiQUUyICAgIi4uI2pvYnMuLiIgLyAiLi50b3RhbC4uIiBDUFVzIGJ1c3kiKSBvciAiQ2hlY2sgTUUgSW50ZXJmYWNlIiwweDc5QkRGRikKICBmb3IgeT00LG1hdGgubWluKGgtMSw0MCkgZG8gcm93KHksam9ic1t5LTNdIG9yICIiKSBlbmQKICByb3coaC0xLHN0b2NrU3RhdGUsMHhDMENCREUpCiAgcm93KGgsZXJyIGFuZCAoIkRpc2sgZXJyb3I6ICIuLmVycikgb3IgImd0bmgtc3RhdHVzLnR4dCAgIC8gICBDdHJsK0MgdG8gc3RvcCIsZXJyIGFuZCAweEZGNjY1NSBvciAweDlCQUJCOSkKICBncHUuc2V0Rm9yZWdyb3VuZCgweEZGRkZGRikKZW5kCnRlcm0uY2xlYXIoKQpwY2FsbChmdW5jdGlvbigpcHV0KCIvbWUtcmVhZHkudHh0IiwiT0ZGXG4iKWVuZCkKbG9jYWwgZHVlPTAKcmVwZWF0CiAgaWYgZW5hYmxlZCB0aGVuCiAgIGxvY2FsIG9rLGVycj1wY2FsbChvcmRlcikKICAgaWYgbm90IG9rIHRoZW4gcHJpbnQoIlJlcXVlc3QgZXJyb3I6ICIuLnRvc3RyaW5nKGVycikpIGVuZAogIGVuZAogIGlmIGNvbXB1dGVyLnVwdGltZSgpPj1kdWUgdGhlbgogIGlmIGNvbXB1dGVyLnVwdGltZSgpPj1uZXh0U3RvY2sgdGhlbgogICAgbG9jYWwgZ29vZCxyZXN1bHQ9cGNhbGwoc25hcHNob3QpCiAgICBzdG9ja1N0YXRlPWdvb2QgYW5kICgiTUUgc2F2ZWQ6ICIuLnJlc3VsdC4uIiByb3dzIikgb3IgKCJNRSBlcnJvcjogIi4udG9zdHJpbmcocmVzdWx0KSkKICAgIG5leHRTdG9jaz1jb21wdXRlci51cHRpbWUoKSs2MAogIGVuZAogIGxvY2FsIG9rLGVycj1wY2FsbCh1cGRhdGUpCiAgaWYgbm90IG9rIHRoZW4gcHJpbnQodG9zdHJpbmcoZXJyKSkgZW5kCiAgcGNhbGwoZGV0YWlscykKICBkdWU9Y29tcHV0ZXIudXB0aW1lKCkrMTAKICBlbmQKdW50aWwgZXZlbnQucHVsbChlbmFibGVkIGFuZCAyIG9yIDEwLCJpbnRlcnJ1cHRlZCIpCnBjYWxsKGZ1bmN0aW9uKClwdXQoIi9tZS1yZWFkeS50eHQiLCJPRkZcbiIpZW5kKQpncHUuc2V0Rm9yZWdyb3VuZCgweEZGRkZGRikKdGVybS5jbGVhcigpCgo="));
   Stock.Write(Path.Combine(dir,"README.txt"),Convert.FromBase64String("77u/R1ROSCBNRSBUZXJtaW5hbCAwLjQuMCAgfCAgV2luZG93cyAxMCAvIDExIMK3IC5ORVQgRnJhbWV3b3JrIDQuOA0K6rCc7J247JqpIO2EsOuvuOuEkCDCtyDquLDrs7gg7J296riwIOyghOyaqSDCtyBHVE5IIDIuOS4yDQoNCuyyqyDsi6TtlokNCuuLqOuPhSDsi6TtlontjJDsnYAgTUVUZXJtaW5hbC5leGXrp4wg7Iuk7ZaJ7ZWY7IS47JqULiDsi6TtlontlaAg65WMIO2VhOyalO2VnCDsnpDro4zrpbwgJUxPQ0FMQVBQREFUQSVcR1ROSC1NRS1UZXJtaW5hbFxyZXNvdXJjZXMtMDQw7JeQIOykgOu5hO2VqeuLiOuLpC4g7J20IO2PtOuNlOuKlCDsnpDrj5kg67O16rWs65CY66+A66GcIE9DIO2MjOydvOydgCDrs7XsgqztlZwg7ZuEIOyImOygle2VmOyEuOyalC4NCuq4sOyhtCBHVE5IIOygnOyekSDslYzrprzqs7wg65Sw66GcIOyLpO2WieuQqeuLiOuLpC4g7ISc67KEIEpBUiwg7Ju57ZuE7YGs64KYIOuUlOyKpOy9lOuTnCDqs4TsoJUg7JeG7J20IOyCrOyaqe2VoCDsiJgg7J6I7Iq164uI64ukLiDsnbjthLDrhLfsnYAg7JeF642w7J207Yq4IO2ZleyduOqzvCDri6TsmrTroZzrk5zsl5Drp4wg7JOw7J6F64uI64ukLg0K7LKY7J2M7JeQ64qUIOyYiOyLnCDssL3qs6DqsIAg7Je066a964uI64ukLiDsmIjsi5wgMTU17KKF6rO8IOygnOyekSDsnpHsl4UgNOqxtOydtCDrk6TslrQg7J6I7Iq164uI64ukLiDsnbQg7IOB7YOc7JeQ7IScICftj7Dsmqkg7KCA7J6lJ+uPhCDsi5ztl5jtlaAg7IiYIOyeiOyKteuLiOuLpC4NCuq4sOyhtCDsuqHsspjripQg7LC97J2YIOu5hOycqOqzvCDrsoTtirwg66qo7JaR7J2EIOunnuy2lOuKlCDrjbAg7IKs7Jqp7ZaI7Iq164uI64ukLiDsuqHsspjsnZgg7Iir7J6Q66W8IOyLpOygnCDsnqzqs6DroZwg7IKs7Jqp7ZWY7KeAIOyViuyKteuLiOuLpC4NCg0K7J6Q64+ZIOyXheuNsOydtO2KuA0K4oCiIOydtOyghCDrsoTsoITsnYAg7KKF66OM7ZWY6rOgIOyTsOq4sCDqsIDriqXtlZwg7Y+0642U7JeQ7IScIOuLqOuPhSDsi6TtlontjJAgTUVUZXJtaW5hbC5leGXrpbwg7Iuk7ZaJ7ZWY7IS47JqULiDquLDsobQg7IKs7Jqp7J6QIOyEpOygleqzvCDsnqzqs6Ag7LqQ7Iuc64qUIOqwmeydgCDqsr3roZzrpbwg7IKs7Jqp7ZWp64uI64ukLg0K4oCiIOyLnOyekSDsi5zsmYAgNuyLnOqwhOuniOuLpCBHaXRIdWLsnZggdGVybWluYWwtc3RhYmxlIOu4jOuenOy5mOulvCDtmZXsnbjtlanri4jri6QuIEYxIOuplOuJtOydmCDsl4XrjbDsnbTtirgg67KE7Yq87Jy866GcIOymieyLnCDtmZXsnbjtlaAg7IiY64+EIOyeiOyKteuLiOuLpC4NCuKAoiAwLjPrtoDthLAgdGVybWluYWwtc3RhYmxl6rO8IHRlcm1pbmFsLXZlcmlmaWVk7J2YIHN0YWJsZS50eHTqsIAg7J287LmY7ZWY64qU7KeAIO2ZleyduO2VnCDrkqQgU0hBLTI1NuycvOuhnCDsg4gg7YyM7J287J2EIOqygOyCrO2VqeuLiOuLpC4g65GQIOu4jOuenOy5mOuKlCDrj5nsnbztlZwgR2l0SHViIOyggOyepeyGjCDshozsnKDsnpDqsIAg6rSA66as7ZWp64uI64ukLiDrs4Trj4TsnZgg7ISc66qF7J2AIOyXhuyKteuLiOuLpC4g6rKA7KadIO2bhCDslbHsnbQg7J6Q64+Z7Jy866GcIOyerOyLnOyekeuQqeuLiOuLpC4g64uk7Jq066Gc65OcIOyLpO2MqCDsi5wg7ZiE7J6sIOuyhOyghOydhCDsnKDsp4Dtlanri4jri6QuDQrigKIg7JeF642w7J207Yq4IOuMgOyDgeydgCBXaW5kb3dzIOyLpO2WiSDtjIzsnbzsnoXri4jri6QuIE9DIOuUlOyKpO2BrCwg7JWE7J207L2YIOyekOujjCwg7IaM7IqkLCDslYjrgrQg7YyM7J287J2AIOuNruyWtOyTsOyngCDslYrsirXri4jri6QuIOq4sOyhtCDslYzrprwg7JWx6rO8IOuzhOuPhOyeheuLiOuLpC4NCuKAoiDsnbTrsogg67KE7KCE7JeQ7IScIOuCtOuztOuCuCDrqqjrsJTsnbwgSFRNTOydgCDsl7Qg65WM66eI64ukIOqwmeydgCDqsr3roZzsl5DshJwg7ZmU66m0IOy9lOuTnOunjCDtmZXsnbjtlanri4jri6QuIOuEpO2KuOybjO2BrCDsmKTrpZgg7IucIOuCtOyepSDtmZTrqbTsnLzroZwg7Je066a964uI64ukLiBIVE1MIO2MjOydvCDsnpDssrTripQg67OA6rK965CY7KeAIOyViuyKteuLiOuLpC4g7J207KCEIEhUTUzsl5DshJwg7IOIIOuztOyViCDsoJXssYXqs7wg7Jik7ZSE65287J24IO2ZlOuptOydhCDsoIHsmqntlZjroKTrqbQgMC4z7JeQ7IScIOuLpOyLnCDrgrTrs7TrgrTshLjsmpQuDQrigKIg7ZSE66Gc6re4656o7J2AIOyXheuNsOydtO2KuCDtjIzsnbzsnYQgcmF3LmdpdGh1YnVzZXJjb250ZW50LmNvbeyXkOyEnCwg7Jew6rKwIOyLpO2MqCDsi5wgYXBpLmdpdGh1Yi5jb23sl5DshJwgR0VUIOyalOyyreycvOuhnCDrsJvsirXri4jri6QuIElQIOyjvOyGjCDrk7Eg7JqU7LKtIOygleuztOuKlCBHaXRIdWLsl5Ag64W47Lac65Cp64uI64ukLiDri4nrhKTsnoTqs7wg7J6s6rOgIOuCtOyaqeydgCBHaXRIdWLsl5Ag67O064K07KeAIOyViuyKteuLiOuLpC4g7Y+wIOyerOqzoOulvCDrsJTqvrjroKTrqbQgUEPsl5DshJwg64uk7IucIOuCtOuztOuCtOyEuOyalC4NCmh0dHBzOi8vZ2l0aHViLmNvbS95b3VyaGU1L0dUTkgtQUUyLURpc2NvcmQvdHJlZS90ZXJtaW5hbC1zdGFibGUvdGVybWluYWwNCg0K7ZmU66m06rO8IOyLpOygnCDsoJzsnpENCuKAoiBGMSDrmJDripQgSXRlbSBTdWJzZXRzIOyasO2BtOumreycvOuhnCDsnqzqs6Ag7Jew6rKwLCBPQyDtjIzsnbwsIOyXheuNsOydtO2KuCwg7IKs7Jqp67KVLCDtj7Dsmqkg7KCA7J6l7J2EIOyXveuLiOuLpC4NCuKAoiDsiqzroa8g7JyE7JeQIOuniOyasOyKpOulvCDsmKzrpqzrqbQg7J2066aELCDsiJjrn4ksIOygnOyekSDsl6zrtoAg67CPIOuqqOuTnOqwgCDrgpjsmLXri4jri6QuIOqygOyDieydgCB8IOuhnCDsl6zrn6wg7ZuE67O066W8IOywvuqzoCAt66GcIOuLqOyWtOulvCDsoJzsmbjtlanri4jri6QuDQrigKIg7KCc7J6RIOqwgOuKpe2VnCDtkojrqqnsl5DshJwg7ZygIO2BtOumrSDrmJDripQg7J6s6rOg6rCAIDDsnbgg7KCc7J6RIOqwgOuKpSDtkojrqqnsnYQg7KKM7YG066at7ZWY66m0IOyImOufiSDssL3snbQg7Je066a964uI64ukLg0K4oCiIOyYiOyLnOuKlCDsi6TsoJwg7KCc7J6R7J2EIO2VmOyngCDslYrsirXri4jri6QuIOyEnOuyhMK3T0PCt01FIEludGVyZmFjZeqwgCDsvJzsoLgg7J6I6rOgIOuhnOy7rCBPQyDrlJTsiqTtgawg7YyM7J287J20IOyWkeuwqe2WpeycvOuhnCDsponsi5wg67CY7JiB65CgIOuVjOunjCDsi6TsoJwg7JqU7LKt7J20IOqwgOuKpe2VqeuLiOuLpC4NCuKAoiDslYTrnpgg7Iuk7KCcIOyerOqzoCDsl7DqsrAg67Cp67KV7Jy866GcIOyDiCBtZS5sdWHrpbwg7ISk7LmY7ZWY6rOgIE9wZW5PU+yXkOyEnCAvbWUubHVhIGNyYWZ0IOuhnCDsi6Ttlontlanri4jri6QuIOydvOuwmCAvbWUubHVhIOuKlCDsobDtmowg7KCE7Jqp7J6F64uI64ukLg0K4oCiIOygnOyekSDrqqjrk5zripQg7ZW064u5IE9DIOuUlOyKpO2BrOyXkCDsk7DquLAg6raM7ZWc7J20IOyeiOuKlCDri6Trpbgg7ZSE66Gc6re4656o7J2YIOyalOyyreuPhCDsspjrpqztlaAg7IiYIOyeiOycvOuvgOuhnCDsi6DrorDtlZjripQg66Gc7LusIOyghOyaqSDrlJTsiqTtgazsl5DshJzrp4wg7IKs7Jqp7ZWY7IS47JqULiDsmpTssq3sl5Ag7ZWE7JqU7ZWcIO2MjOydvOydgCBtZS1yZWFkeS50eHQsIG1lLW9yZGVyLeuyiO2YuC50eHQsIG1lLXJlcGx5LnR4dCDsnoXri4jri6QuIOqzteycoCDtj7TrjZTsl5Ag64W47Lac7ZWY7KeAIOuniOyEuOyalC4NCuKAoiDri6TsnYwg67KE7Yq86rO8IOy1nOyihSDtmZXsnbjsnYQg6rGw7LmcIOuSpCBPQ+yXkOyEnCDrk7HroZ3rqoUsIO2RnOyLnOuqhSwg66mU7YOA642w7J207YSw6rCAIOuqqOuRkCDrp57ripQg7Jyg7J287ZWcIO2MqO2EtOydhCDsmpTssq3tlanri4jri6QuIOyLpOygnCDsnqzro4zsmYAg7KCE66Cl7J20IOyGjOuqqOuQqeuLiOuLpC4gT0Mg7J2R64u17J20IOyXhuycvOuptCDsnqzsmpTssq3tlZjquLAg7KCE7JeQIOqyjOyehOyXkOyEnCBDUFXrpbwg7ZmV7J247ZWY7IS47JqULiDtjIzsnbwg64+Z6riw7ZmUIOuwqeyLneyXkCDrlLDrnbwg7J6R64+Z7ZWY7KeAIOyViuydhCDsiJgg7J6I7Iq164uI64ukLg0K4oCiIOunney5mCDihpIgQ1BVIOyKrOuhryDtgbTrpq3snLzroZwg7KCc7J6RIOykkSwg64yA6riwLCDrs7TqtIAg7KSR7J24IO2VreuqqeydhCDtmZXsnbjtlanri4jri6QuIOyVvSAxMOy0iOuniOuLpCDqsLHsi6DrkJjrqbAgQ1BV64u5IOyYgeyXreuzhCA2NOqwnCwg7KCE7LK0IDM0OeqwnCDtlonquYzsp4DsnoXri4jri6QuDQrigKIg7ZSM66CI7J207Ja0IOyduOuypO2GoOumrCDsnoXstpzqs6AsIOyaqeq4sCDstqnsoIQsIE5FSSDroIjsi5ztlLwg7ZmU66m0LCDsoJzsnpEg7KCEIO2VhOyalCDsnqzro4wg6rOE7IKwLCDsoJzsnpEg7Leo7IaM64qUIOyngOybkO2VmOyngCDslYrsirXri4jri6QuIO2ctOuMgO2PsOydgCDsobDtmowg7KCE7Jqp7J6F64uI64ukLg0KDQrsobDsnpENCuKAoiDsg4Hri6gg6rKA7IOJ7LC97JeQIOy9lOuJtCwg652864+F7IqkLCDsmIHrrLgg7J2066aELCBAZ3JlZ3RlY2gg65Ox7J2EIOyeheugpe2VqeuLiOuLpC4gQOuKlCDroIjsp4DsiqTtirjrpqwg7J2066aE7J2YIOyVnuu2gOu2hOycvOuhnCDqsoDsg4ntlanri4jri6QuIO2VnOq4gCDrs4Tsua3snYAg7J2867aA66eMIOyngOybkO2VqeuLiOuLpC4NCuKAoiBDdHJsK0Yg65iQ64qUIC/roZwg6rKA7IOJ7LC97J2EIOyEoO2Dne2VqeuLiOuLpC4g7Jqw7YG066at7Jy866GcIOqygOyDieyWtOulvCDsp4DsmrDqs6AgRXNj66GcIO2VhO2EsOulvCDtlbTsoJztlanri4jri6QuDQrigKIg7JWE7J207YWcIO2BtOumreycvOuhnCDsoJXtmZXtlZwg7IiY65+J6rO8IOyerOqzoCDrqqntkZzrpbwg7ZmV7J247ZWp64uI64ukLiDrqqntkZzrpbwgMOycvOuhnCDsoIDsnqXtlZjrqbQg7ZW07KCc65Cp64uI64ukLiDsmrDtgbTrpq3snYAg7KaQ6rKo7LC+6riw7J6F64uI64ukLg0K4oCiIOuFuOuegCDsoJDsnYAg7KaQ6rKo7LC+6riwLCDso7ztmakg7KCQ7J2AIOuqqe2RnCDrr7jri6zsnoXri4jri6QuIOqwmeydgCDroIjsp4DsiqTtirjrpqwsIOuplO2DgOuNsOydtO2EsCwg7ZGc7Iuc66qF7Jy866GcIOq1rOu2hO2VoCDsiJgg7JeG64qUIE5CVCDrs4DtmJXsnYAg66qp7ZGc7JmAIOymkOqyqOywvuq4sOulvCDqs7XsnKDtlanri4jri6QuDQrigKIgSXRlbSBTdWJzZXRz7JeQ7IScIOyghOyytCwg7JWE7J207YWcLCDsnKDssrQsIOygnOyekSDqsIDriqUsIOymkOqyqOywvuq4sCwg66qp7ZGcIOuvuOuLrOqzvCDsoJzsnpEgQ1BV66W8IOyEoO2Dne2VqeuLiOuLpC4g7Jqw7LihIOyDgeuLqCDrp53suZjroZzrj4QgQ1BVIO2ZlOuptOydhCDsoITtmZjtlanri4jri6QuDQrigKIg7Jm87Kq97J2AIOyVhOydtO2FnCwg7Jyg7LK0LCDtlYAg7Jqw7ISgIOuyhO2KvOyeheuLiOuLpC4g7JWI7Kq9IOyXtOydgCDsoJXroKwsIO2RnOyLnCwg67Cp7ZalLCDsnpDrj5kg6rKA7IOJLCDqsoDsg4nslrQg6riw7Ja1LCDtgazquLDsnoXri4jri6QuIOuniOyasOyKpCDtnKDsnbTrgpggUGFnZSBVcC9Eb3du7Jy866GcIOyKpO2BrOuhpO2VqeuLiOuLpC4NCuKAoiDqsqnsnpDripQgOeyXtCDDlyAxMe2WieyeheuLiOuLpC4g66qp66GdIOuztOq4sCDrmJDripQgQ3RybCtM66GcIOydtOumhOqzvCDsoITssrQg7IiY65+J7J2EIO2VqOq7mCDrs7wg7IiYIOyeiOyKteuLiOuLpC4g7YGs6riwIOuyhO2KvOydgCDssL0g7JWI7JeQ7IScIOuwsOycqOydhCDrsJTqv4nri4jri6QuIOywveydtCDsnpHsnLzrqbQg67Cw7JyoIOywqOydtOqwgCDsoIHsnYQg7IiYIOyeiOyKteuLiOuLpC4NCg0K7Iuk7KCcIOyerOqzoCDsl7DqsrANCjEuIOyEnOuyhOqwgCDrj4zslYTqsIDripQgUEPsl5DshJwg6riw7KG0IE9DIOy7tO2TqO2EsOydmCBNRSBJbnRlcmZhY2XsmYAg7JOw6riwIOqwgOuKpe2VnCBPcGVuT1Mg65SU7Iqk7YGs66W8IOyCrOyaqe2VqeuLiOuLpC4g7KCA7J6lIOqzteqwhOydhCDtmZXsnbjtlZjshLjsmpQuDQoyLiDquLDsobQgT0PqsIAgZ3RuaC1zdGF0dXMudHh066W8IOunjOuTpOqzoCDsnojsl4jri6TrqbQg7ZW064u5IO2MjOydvOydtCDsnojripQg7Y+0642U6rCAIOu2gO2MhSDrlJTsiqTtgawg7Y+0642U7J247KeAIO2ZleyduO2VqeuLiOuLpC4g67O07Ya1IOyEnOuyhCDsm5Trk5wg7Y+0642U7J2YIG9wZW5jb21wdXRlcnMg7JWE656YIFVVSUQg7Y+0642U7J6F64uI64ukLg0KICAg66qo66W066m0IE9D7JeQ7IScIGx1YSDsi6Ttlokg7ZuEIHByaW50KHJlcXVpcmUoImNvbXB1dGVyIikuZ2V0Qm9vdEFkZHJlc3MoKSnrpbwg7J6F66Cl7ZWp64uI64ukLg0KMy4g7ISc67KE66W8IOygleyDgSDsooXro4ztlZjqs6Ag7JuU65Oc66W8IOuwseyXhe2VqeuLiOuLpC4g7ZSE66Gc6re4656o7J2YICdPQyDtjIzsnbwnIOuyhO2KvOydhCDriITrpbgg65KkIG1lLmx1YeulvCDrtoDtjIUg65SU7Iqk7YGsIFVVSUQg7Y+0642U7JeQIOuzteyCrO2VqeuLiOuLpC4g6rCZ7J2AIOydtOumhOydmCDtjIzsnbzsnbQg7J6I7Jy866m0IOuLpOuluCDsnbTrpoTsnYQg7IKs7Jqp7ZWY7IS47JqULiDquLDsobQgZ3RuaC5sdWHrpbwg7KeA7Jqw7KeAIOuniOyEuOyalC4NCjQuIOyEnOuyhOyZgCBPQ+ulvCDsi5zsnpHtlanri4jri6QuIOq4sOyhtCBndG5oLmx1YeqwgCDsi6Ttlokg7KSR7J2066m0IEN0cmwrQ+uhnCDsooXro4ztlZjqs6AgT3Blbk9T7JeQ7IScIOuLpOydjCDrqoXroLnsnYQg7Iuk7ZaJ7ZWp64uI64ukLg0KICAgL21lLmx1YQ0KICAg65GQIOyKpO2BrOumve2KuOuKlCDrj5nsi5zsl5Ag7Iuk7ZaJ7ZWY7KeAIOuniOyEuOyalC4gbWUubHVh64+EIOq4sOyhtCDsoJzsnpEg7JWM66a8IOyVseydmCBndG5oLXN0YXR1cy50eHTrpbwg66eM65Ot64uI64ukLiDquLDsobQg7Iqk7YGs66a97Yq47JeQIOyngeygkSDstpTqsIDtlZwg6riw64ql7J2AIOuzhOuPhOyeheuLiOuLpC4NCjUuIE9DIO2ZlOuptOyXkCBNRSBzYXZlZOqwgCDrs7TsnbTrqbQgV2luZG93cyDslbHsnZggJ+yerOqzoCDsl7DqsrAn7JeQ7IScIOqwmeydgCBVVUlEIO2PtOuNlOydmCBtZS1zdG9jay50c3brpbwg7ISg7YOd7ZWp64uI64ukLiBndG5oLXN0YXR1cy50eHTrgpgg7YG065287J207Ja47Yq47J2YIGxhdGVzdC5sb2fripQg7J6s6rOgIO2MjOydvOydtCDslYTri5nri4jri6QuDQo2LiDsnqzqs6Ag7Iqk7LqU7J20IOuBneuCmOuptCDslb0gNjDstIgg7ZuEIOuLpOyLnCDsiqTsupTtlanri4jri6QuIFBD7JeQ7ISc64qUIDPstIjrp4jri6Qg7YyM7J28IOuzgOqyveydhCDtmZXsnbjtlanri4jri6QuIE9DIOuUlOyKpO2BrOqwgCDsm5Trk5wg7KCA7J6lIOyLnOygkOyXkOunjCDrsJjsmIHrkJjrqbQg7ZGc7Iuc6rCAIOuKpuyWtOyniCDsiJgg7J6I7Iq164uI64ukLiBPQ+yZgCBNReqwgCDsnpHrj5ntlZjripQg7LKt7YGs6rCAIOuhnOuTnOuQmOyWtCDsnojslrTslbwg7ZWp64uI64ukLg0KNy4g7ISc67KE7JmAIOuniO2BrOqwgCDqurzsoLjrj4Qg7J207KCE7JeQIOydveydgCDrp4jsp4Drp4kg7J6s6rOg66W8IOuzvCDsiJgg7J6I7Iq164uI64ukLiDsoJzrqqkg7ZGc7Iuc7KSEIOyLnOqwgeydgCBQQ+yXkOyEnCDtmZXsnbjtlZwg7YyM7J28IOyImOyglSDsi5zqsIHsnoXri4jri6QuIOyEnOuyhCDsg4Htg5zsl5Ag64yA7ZWcIOyLpOyLnOqwhCDtjJDsoJXsnYAg7ZWY7KeAIOyViuyKteuLiOuLpC4NCjguIOyerOqzoCDsl7DqsrAg7ZuEIOyYiOyLnCDssL3qs6DsmYAg64K0IOywveqzoCDrs7Xqt4Ag67KE7Yq87Jy866GcIOyghO2ZmO2VoCDsiJgg7J6I7Iq164uI64ukLiBQQyDquLDroZ3snYAgJUxPQ0FMQVBQREFUQSVcR1ROSC1NRS1UZXJtaW5hbOyXkCDsoIDsnqXrkKnri4jri6QuIOydtCDtj7TrjZTrpbwg7KeA7Jqw66m0IOq4sOuhneqzvCDshKTsoJXsnbQg7LSI6riw7ZmU65Cp64uI64ukLg0KDQrtj7Dsl5DshJwg7KGw7ZqMDQon7Y+w7JqpIOyggOyepSfsnYQg64iE66W066m0IO2YhOyerCDssL3qs6Ag7KCE7LK07JmAIENQVSwg7KaQ6rKo7LC+6riwLCDrqqntkZzrpbwg64u07J2AIEhUTUwg7YyM7J287J20IOyDneq5geuLiOuLpC4g7J20IO2MjOydvOydhCDrs7jsnbgg7Zy064yA7Y+w7Jy866GcIOyYruq4sOqzoCDsnpDrsJTsiqTtgazrpr3tirjrpbwg7Iuk7ZaJ7ZWY64qUIOu4jOudvOyasOyggOyXkOyEnCDsl6zshLjsmpQuIOuplOyLoOyggCDsnpDssrQg66+466as67O06riw64qUIOydvOu2gCDquLDriqXsnYQg66eJ7J2EIOyImCDsnojsirXri4jri6QuDQrsoIDsnqXtlZwg7Iuc7KCQ7J2YIOuzteyCrOuzuOydtOuvgOuhnCDstZzsi6Ag7J6s6rOg64qUIOuLpOyLnCDsoIDsnqXtlZjshLjsmpQuIOyVseydgCDrjbDsnbTthLDrpbwg7Jm467aA66GcIOyghOyGoe2VmOyngCDslYrsirXri4jri6QuIEhUTUzsl5DripQg7J6s6rOgIOygleuztOqwgCDtj6ztlajrkJjslrQg7J6I7Jy866+A66GcIOqzteqwnCDqs7XsnKDsl5Ag7KO87J2Y7ZWY7IS47JqULg0KTW9iaWxlLURlbW8uaHRtbOydgCDsmIjsi5wg642w7J207YSw66GcIOunjOuToCDssrTtl5jsmqkg7YyM7J287J6F64uI64ukLiDtnLTrjIDtj7Dsl5DshJwg7Y647KeR7ZWcIO2VgOqzvCDrqqntkZzripQgUEPsl5Ag67CY7JiB65CY7KeAIOyViuyKteuLiOuLpC4NCg0K7KCc7ZWcIOuwjyDrrLjsoJwg7ZW06rKwDQrigKIg7ISc67KE7JeQIOyDiCDrqqjrk5zrpbwg7ISk7LmY7ZWY7KeAIOyViuyKteuLiOuLpC4gT0Prpbwg7IKs7Jqp7ZWY7KeAIOyViuuKlCDqsr3smrAg7JiI7IucIOywveqzoOuCmCDrs4Trj4TroZwg7KCA7J6l7ZWcIE1FMSDtmJXsi50g7YyM7J287J2EIOuzvCDsiJgg7J6I7Iq164uI64ukLg0K4oCiIOyKpOy6lCDspJHsl5DripQg6riw7KG0IOygnOyekSDsg4Htg5wg6rCx7Iug7J20IOyngOyXsOuQoCDsiJgg7J6I7Iq164uI64ukLiDssL3qs6DqsIAg7YGs66m0IE9DIOuplOuqqOumrCwg65SU7Iqk7YGsLCDshJzrsoQg67aA7ZWY66W8IO2ZleyduO2VmOyEuOyalC4g65SU7Iqk7YGsIOyYpOulmCDrmJDripQgTUUgZXJyb3LqsIAg67Cc7IOd7ZWY66m0IO2ZlOuptOyXkCDtkZzsi5zrkJwg7Jik66WY67aA7YSwIO2ZleyduO2VmOyEuOyalC4gT0Mg7J6s7Iuc7J6RIOyLnCDsiqTtgazrpr3tirjrpbwg64uk7IucIOyLpO2Wie2VqeuLiOuLpC4NCuKAoiDsoJzsnpEgQ1BVIOuqqeuhneydgCBPQ+qwgCDsoITri6ztlZwg7Zmc7ISxIOyekeyXheqzvCDstZzsooUg7Lac66ClIOyelOyXrOufieydhCDtkZzsi5ztlanri4jri6QuIENyYWZ0aW5nIE1vbml0b3LqsIAg7JeG6rGw64KYIOy2nOugpeydtCDsoJzqs7XrkJjsp4Ag7JWK7Jy866m0IE91dHB1dCB1bmF2YWlsYWJsZeuhnCDtkZzsi5ztlanri4jri6QuDQrigKIg7JWE7J207L2Y7J2AIOyYgeusuCDtkZzsi5zrqoXsnLzroZwg7KGw7ZqM7ZWp64uI64ukLiDqsJnsnYAg7J2066aE7J2AIOuMgO2RnCDsnbTrr7jsp4Drpbwg7JOw66mwIO2VnOq4gOydtOuCmCDrr7jrk7HroZ0g7ZGc7Iuc64qUIOyVveyekOuhnCDrs7Tsnbwg7IiYIOyeiOyKteuLiOuLpC4g7Y+wIOyggOyepeydgCDstZzrjIAgNCwwOTbqsJwg7ISc66GcIOuLpOuluCDslYTsnbTsvZjsnYQg7KeA7JuQ7ZWp64uI64ukLg0K4oCiIO2MjOydvOydgCDstZzrjIAgMTYgTWlCLCAxMDAsMDAw7ZaJ7J6F64uI64ukLiDrp4jsp4Drp4kgRU5EIO2WieydtCDsl4bqsbDrgpgg7IaQ7IOB65CcIO2MjOydvOydhCDsnb3snLzrqbQg7KCV7IOBIOyekOujjOulvCDsnKDsp4Dtlanri4jri6QuIOyDiOuhnCDsmYTshLHrkJwg7KCV7IOBIO2MjOydvOydtCDrk6TslrTsmKTrqbQg64uk7IucIOydveyKteuLiOuLpC4NCuKAoiDsmIjsi5zroZzrp4wg64+M7JWE6rCA66Ck66m0IE9D7J2YIG1lLmx1YeulvCBDdHJsK0ProZwg7KKF66OM7ZWY6rOgIOq4sOyhtCDtlITroZzqt7jrnqjsnYQg7Iuk7ZaJ7ZWY7IS47JqULiDquLDrs7gg7J296riwIOyghOyaqeycvOuhnCDsoJzsnpEg7JqU7LKtLCDsnbjstpwsIOyghOugpSDsoJzslrTripQg7KCc6rO17ZWY7KeAIOyViuyKteuLiOuLpC4NCg0K6rKA7KadIOuwjyDstpzsspgNCldpbmRvd3Mg64yA7IOBIOu5jOuTnOyZgCDrqqjsnZggT0Mg7Lac66ClLCDtjIzsnbwg7YyM7IScLCDrr7jsmYTshLEg7YyM7J28IOyymOumrCwg7LqQ7IucLCDrqqjrsJTsnbwg7ZmU66m0IOuhnOyngeydhCDqsoDspp3tlojsirXri4jri6QuIOyLpOygnCBXaW5kb3dzIEdVSeyZgCBHVE5IIOyblOuTnCDsl7Drj5nsnYAg66+46rKA7Kad7J6F64uI64ukLiDsvZTrk5wg7ISc66qF6rO8IOyekOuPmSDsl4XrjbDsnbTtirjripQg7KCB7Jqp7ZWY7KeAIOyViuyVmOyKteuLiOuLpC4NCnNvdXJjZSDtj7TrjZTsl5DshJwgUG93ZXJTaGVsbCA3LCAuTkVUIEZyYW1ld29yayA0Ljgg7LC47KGwIOyWtOyFiOu4lOumrOuhnCBidWlsZC5wczHsnYQg7Iuk7ZaJ7ZWp64uI64ukLiBjaGVjay5sdWHripQgTHVhIDUuMyDrmJDripQgdGV4bHVhLCBjaGVjay5wczHsnYAgUG93ZXJTaGVsbCA37J2EIOyCrOyaqe2VqeuLiOuLpC4NCuyCrOyaqeyekOqwgCDsoJzqs7XtlZwg7YSw66+464SQIO2ZlOuptOqzvCDrsoTtirwsIEFFMiDrsI8gR1ROSCDquLDsl6zsnpDsnZgg7ZmU66m0IO2FjeyKpOyymCDsgqzsmqkuIOq4sOyhtCDthLDrr7jrhJAg7Iuc7JWI7J2EIOyerOuwsOy5mO2VnCDrtoDrtoTsl5AgQ0MgQlktTkMtU0EgMy4w7J2EIOyggeyaqe2VqeuLiOuLpC4NCmh0dHBzOi8vZ2l0aHViLmNvbS9HVE5ld0hvcml6b25zL0FwcGxpZWQtRW5lcmdpc3RpY3MtMi1Vbm9mZmljaWFsL3RyZWUvcnYzLWJldGEtMTEwNC1HVE5IDQpodHRwczovL2NyZWF0aXZlY29tbW9ucy5vcmcvbGljZW5zZXMvYnktbmMtc2EvMy4wLw0K7JWE7J207L2Y7J2AIOqwgSDrqqjrk5wg7KCc7J6R7J6QIOuwjyBHVE5ILUFFMi1EaXNjb3Jk7J2YIDIuOS4yIOyVhOydtOy9mCDsnpDro4zrpbwg7IKs7Jqp7ZWp64uI64ukLiBPQyDsoJzsnpEg7IOB7YOcIOu2gOu2hOydgCDtlbTri7kg7ZSE66Gc7KCd7Yq47J2YIGd0bmgubHVh66W8IOq4sOuwmOycvOuhnCDtlanri4jri6QuDQpodHRwczovL2dpdGh1Yi5jb20veW91cmhlNS9HVE5ILUFFMi1EaXNjb3JkDQpodHRwczovL2dpdGh1Yi5jb20vR1ROZXdIb3Jpem9ucy9PcGVuQ29tcHV0ZXJzL3RyZWUvMS4xMi43MS1HVE5IDQo="));
  }catch(IOException){if(!File.Exists(Path.Combine(dir,"OC/me.lua"))||!File.Exists(Path.Combine(dir,"README.txt")))throw;}return dir;
 }
 public Terminal(){
  Directory.CreateDirectory(local);
  frame=Picture("frame.png");bar=Picture("thumb.png");LoadIndex();InitStates();
  Text="GTNH ME Terminal   ·   0.4.0";try{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch(ArgumentException){}
  DoubleBuffered=true;KeyPreview=true;BackColor=Color.FromArgb(25,26,28);Font=new Font("Malgun Gothic",9);StartPosition=FormStartPosition.CenterScreen;
  MinimumSize=new Size(500,553);AutoScaleMode=AutoScaleMode.None;var area=Screen.PrimaryScreen.WorkingArea;ClientSize=new Size(Math.Min(715,area.Width-18),Math.Min(728,area.Height-48));
  listMode=false;
  Btn(layout,listMode?"격자 보기":"목록 보기",()=>{
   int first=row*Columns;listMode=!listMode;layout.Text=listMode?"격자 보기":"목록 보기";ScrollTo(first/Columns);hover=-1;
   try{var f=Path.Combine(local,"list.mode");if(listMode)Stock.Write(f,new byte[0]);else File.Delete(f);}catch{}
  });
  Btn(update,"업데이트",async()=>await CheckUpdate(true));Btn(phone,"폰용 저장",Export);Controls.Add(query);Controls.Add(status);Btn(connect,"재고 연결",Connect);Btn(sample,"예시 창고",Swap);Btn(files,"OC 파일",()=>Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"\""+Path.Combine(Support(),"OC")+"\""));Btn(help,"사용법",()=>Process.Start(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+Path.Combine(Support(),"README.txt")+"\""));
  query.AutoSize=false;
  layout.BackColor=Color.FromArgb(43,87,105);connect.BackColor=Color.FromArgb(49,80,70);
  query.TextChanged+=(s,e)=>{Filter();if(remember)SaveSearch();};
  query.ContextMenuStrip=new ContextMenuStrip();query.MouseEnter+=(o,e)=>{lastTip="";hover=-1;Invalidate();};query.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Right)query.Clear();};
  Resize+=(s,e)=>Place();Place();
  if(File.Exists(targets))foreach(string l in File.ReadAllLines(targets)){int i=l.IndexOf('\t');long g;if(i>0&&long.TryParse(l.Substring(0,i),out g)&&g>0)goals[l.Substring(i+1)]=g;}
  if(File.Exists(pins))foreach(string k in File.ReadAllLines(pins))stars.Add(k);
  string search=Path.Combine(local,"search.txt");if(File.Exists(search)){remember=true;query.Text=File.ReadAllText(search);}
  if(File.Exists(cfg))watch=File.ReadAllText(cfg);
  if(watch!=""){
   try{stock=Stock.Parse(Stock.Bounded(cache));stamp=File.GetLastWriteTimeUtc(cache);Filter();}catch{note="첫 재고 대기";Filter();}
  }else Demo();
  timer.Tick+=async(s,e)=>await Poll();Shown+=async(s,e)=>{timer.Start();checks.Tick+=async(a,b)=>await CheckUpdate(false);checks.Start();
   var args=Environment.GetCommandLineArgs();
   if(args.Length==3&&args[1]=="--ready"&&Regex.IsMatch(args[2],"^[0-9a-f]{32}$")){
    using(var signal=System.Threading.EventWaitHandle.OpenExisting("Local\\METerminal"+args[2]))signal.Set();
    await Task.Delay(2500);try{File.Delete(Path.Combine(root,"ME-update-"+args[2]+".exe"));}catch{}
   }
   await Poll();if(args.Length==1&&!IsDisposed)await CheckUpdate(false);
  };FormClosed+=(s,e)=>{checks.Dispose();timer.Stop();timer.Dispose();tip.Dispose();};
 }
 void Export(){
  if(reading)return;
  using(var d=new SaveFileDialog{Filter="오프라인 재고|*.html",FileName="ME-"+DateTime.Now.ToString("yyyyMMdd-HHmm")+".html",Title="현재 재고와 즐겨찾기를 포함한 개인용 파일 저장"}){
   if(d.ShowDialog()!=DialogResult.OK)return;
   try{
    string html=Mobile.Template(Stock.Bounded(Asset("mobile.tpl"),1048576));
    var ready=new Dictionary<string,int>();
    using(var sheet=new Bitmap(1024,1024)){
     using(var g=Graphics.FromImage(sheet)){
      foreach(var x in stock){
       if(ready.Count==4096)break;
       if(ready.ContainsKey(x.name))continue;
       Bitmap img=IconFor(x.name);if(img==null)continue;
       int at=ready.Count;g.DrawImageUnscaled(img,at%64*16,at/64*16);ready[x.name]=at;
      }
     }
     using(var m=new MemoryStream()){sheet.Save(m,ImageFormat.Png);html=html.Replace("__ICONS__",Convert.ToBase64String(m.ToArray()));}
    }
    var rows=stock.Select((a,i)=>{
     string alias;aliases.TryGetValue(a.name,out alias);
     int iconId;bool found=ready.TryGetValue(a.name,out iconId);
     long target;goals.TryGetValue(a.key,out target);
     return new {id=i,n=a.name,k=alias??"",m=a.registry,t=a.type=="F"?"fluid":a.type=="C"?"cpu":"item",u=a.unit,v=a.count,exact=a.count.ToString("N0"),craft=a.craft,g=target,star=stars.Contains(a.key),idx=found?iconId:-1};
    }).ToArray();
    var bundle=new {label=watch==""?"예시 창고":stamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")+" 저장",rows=rows};
    var json=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=100000000}.Serialize(bundle);
    html=html.Replace("__DATA__",Convert.ToBase64String(Encoding.UTF8.GetBytes(json)));
    Stock.Write(d.FileName,Encoding.UTF8.GetBytes(html));
    MainError("저장한 HTML 파일을 휴대폰에 옮겨 브라우저에서 여세요. 저장 시점의 재고만 표시됩니다.");
   }catch(Exception ex){MainError("저장 실패 · "+ex.Message);}
  }
 }
 void Place(){
  if(ClientSize.Width<240||ClientSize.Height<240)return;
  double room=Math.Min((ClientSize.Width-6)/705.0,(ClientSize.Height-6)/720.0);
  int level=Math.Max(2,Math.Min(8,(int)Math.Floor(room*3)));
  if(zoom==1)level=2;
  z=level/3.0;
  left=(ClientSize.Width-235*level)/2;top=(ClientSize.Height-240*level)/2;
  query.SetBounds(left+120*level,top+23*level,86*level,9*level);
  float font=7*level;
  if(query.Font.Unit!=GraphicsUnit.Pixel||query.Font.Size!=font)query.Font=new Font("Consolas",font,GraphicsUnit.Pixel);
  foreach(var b in new[]{layout,connect,sample,files,phone,help,update}){b.TabStop=false;b.SetBounds(-300,-300,1,1);}
  status.Visible=false;Invalidate();
 }
 void SaveSearch(){try{string s=Path.Combine(local,"search.txt");if(remember)File.WriteAllText(s,query.Text);else if(File.Exists(s))File.Delete(s);}catch{}}
 void Demo(){
  if(reading)return;watch="";cpu=false;stock=Stock.Parse(Stock.Bounded(Asset("demo.tsv")));note="예시 창고";fault="";sample.Text=File.Exists(cfg)?"내 창고 복귀":"예시 창고";ResetFilters();
 }
 void Connect(){
  if(reading)return;
  using(var d=new OpenFileDialog{Title="OC 디스크의 me-stock.tsv 선택",Filter="ME 저장 목록|me-stock.tsv;*.tsv"}){
   if(d.ShowDialog()!=DialogResult.OK)return;
   Read(d.FileName,true);
  }
 }
 async void Read(string path,bool manual){await ReadFile(path,manual);}
 async Task Poll(){
  if(!IsDisposed)CheckOrder();
  if(watch==""||reading)return;
  try{
   var f=new FileInfo(watch);
   if(!f.Exists){fault="파일 없음 · 마지막 저장 유지";Status();return;}
   if(f.LastWriteTimeUtc!=attempt||fault!="")await ReadFile(watch,false);
   else Status();
  }catch{fault="연결 대기";Status();}
 }
 async Task ReadFile(string path,bool manual){
  if(reading)return;reading=true;
  try{
   var time=File.GetLastWriteTimeUtc(path);
   var result=await Task.Run(()=>{
    byte[] raw;
    using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
     if(fs.Length>16777216)throw new InvalidDataException();
     using(var br=new BinaryReader(fs))raw=br.ReadBytes((int)fs.Length);
    }
    var valid=Stock.Parse(raw);
    if(File.GetLastWriteTimeUtc(path)!=time)throw new IOException();
    return Tuple.Create(raw,valid);
   });
   if(IsDisposed)return;
   Stock.Write(cache,result.Item1);File.SetLastWriteTimeUtc(cache,time);
   if(manual)Stock.Write(cfg,Encoding.UTF8.GetBytes(path));
   watch=path;stock=result.Item2;stamp=attempt=time;note=fault="";sample.Text="예시 창고";
   if(manual)ResetFilters();else Filter(false);
  }catch(Exception ex){
   if(manual)MainError("완료된 me-stock.tsv 파일을 선택하세요. 기존 창고는 유지됩니다.\n"+ex.GetType().Name);
   else{fault="파일 갱신 대기 · 이전 재고 유지";Status();}
  }finally{reading=false;}
 }
 void ResetFilters(){kind=view=row=0;cpu=false;query.Clear();Filter();}
 void Status(){
  var text=watch==""?note:stamp==default(DateTime)?"저장 대기":((DateTime.UtcNow-stamp).TotalSeconds>120||fault!=""?"마지막 저장 ":"최근 저장 ")+stamp.ToLocalTime().ToString("MM/dd HH:mm:ss");
  status.ForeColor=fault!=""||watch!=""&&(DateTime.UtcNow-stamp).TotalSeconds>120?Color.SandyBrown:Color.Gainsboro;status.Text=text+"  ·  "+(cpu?"CPU":kind==1?"아이템":kind==2?"유체":views[view])+" "+shown.Count+"  ·  "+orders[sort]+(reverse?" ↑":" ↓")+(fault==""?"":"  ·  "+fault);
  Text="ME Terminal  0.4.0   |   "+status.Text+"    ·    F1 메뉴";
 }
 void Filter(bool start=true){
  var terms=query.Text.ToLowerInvariant().Split('|').Select(group=>group.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries)).Where(t=>t.Length>0).ToArray();
  IEnumerable<Stock> a=stock.Where(x=>cpu?x.type=="C":x.type!="C"&&(kind==0||x.type==(kind==1?"I":"F"))&&(view==0||view==1&&x.craft||view==2&&stars.Contains(x.key)||view==3&&Low(x)));
  if(terms.Length>0)a=a.Where(x=>{string k;aliases.TryGetValue(x.name,out k);string text=(x.name+" "+k).ToLowerInvariant();return terms.Any(group=>group.All(word=>{bool neg=word.Length>1&&word.StartsWith("-");string t=neg?word.Substring(1):word;return neg!=(t.StartsWith("@")?x.registry.IndexOf(t.Substring(1),StringComparison.OrdinalIgnoreCase)>=0:t.StartsWith("#")?x.meta==t.Substring(1):text.Contains(t));}));});
  if(sort==1)a=a.OrderByDescending(x=>x.count);if(sort==2)a=a.OrderBy(x=>x.name);if(sort==3)a=a.OrderBy(x=>x.registry);
  if(reverse)a=a.Reverse();if(pinned)a=a.OrderByDescending(x=>stars.Contains(x.key));
  shown=a.ToList();row=start?0:Math.Min(row,Limit);hover=-1;tip.Hide(this);lastTip="";Status();Invalidate();
 }
 int Columns{get{return listMode?1:9;}}
 int Limit{get{return Math.Max(0,(shown.Count+Columns-1)/Columns-11);}}
 Point cursor;
 readonly Dictionary<string,Bitmap> amounts=new Dictionary<string,Bitmap>();
 static readonly string digits="0123456789kMGT.>Craft";
 static readonly string[] glyphs=nums.Concat(new[]{"10080402040810","0f10101010100f","00001619101010","00000e010f110f","0609081c080808","08081e08080906"}).ToArray();
 static int Glyph(char c){return digits.IndexOf(c);}
 static int Pixel(double n){return (int)Math.Floor(n+.5);}
 Bitmap Amount(string s){
  string key=s+"@"+z;
  Bitmap cached;if(amounts.TryGetValue(key,out cached))return cached;
  double k=z*1.5;
  int shift=Math.Max(1,Pixel(k));
  int units=s.Sum(ch=>ch=='.'?2:6)-1;
  var b=new Bitmap(Pixel(units*k)+shift,Pixel(7*k)+shift,PixelFormat.Format32bppArgb);
  using(var gg=Graphics.FromImage(b))
  using(var shade=new SolidBrush(Color.FromArgb(63,63,63))){
   for(int pass=1;pass>=0;pass--){
    int u=0,d=pass*shift;
    foreach(char ch in s){
     string bits=glyphs[Glyph(ch)];int w=ch=='.'?1:5;
     for(int j=0;j<7;j++){
      int rowBits=Convert.ToInt32(bits.Substring(j*2,2),16);
      for(int i=0;i<w;i++)if((rowBits&(1<<(w-i-1)))!=0){
       int x=Pixel((u+i)*k),y=Pixel(j*k);
       gg.FillRectangle(pass==1?shade:Brushes.White,x+d,y+d,Pixel((u+i+1)*k)-x,Pixel((j+1)*k)-y);
      }
     }
     u+=w+1;
    }
   }
  }
  if(amounts.Count>600){foreach(var bmp in amounts.Values)bmp.Dispose();amounts.Clear();}
  amounts[key]=b;return b;
 }
 static readonly string[] abc=("0e11111f111111 1e11111e11111e 0f10101010100f 1e11111111111e 1f10101e10101f 1f10101e101010 0e11101711110f 1111111f111111 0e04040404040e 0702020212120c 11121418141211 1010101010101f 111b1515111111 11191513111111 0e11111111110e 1e11111e101010 0e11111115120d 1e11111e141211 0f10100e01011e 1f040404040404 1111111111110e 11111111110a04 1111111515150a 11110a040a1111 11110a04040404 1f01020408101f "+
 "00000e010f110f 10101e1111111e 00000f1010100f 01010f1111110f 00000e111f100f 0609081c080808 00000f110f010e 10101e11111111 04000c0404040e 0200060202120c 10101214181412 0c04040404040e 00001a15151515 00001e11111111 00000e1111110e 00001e111e1010 00000f110f0101 00001619101010 00000f100e011e 08081e08080906 0000111111110f 00001111110a04 0000111115150a 0000110a040a11 000011110f010e 00001f0204081f").Split(' ');
 static bool PixelName(Graphics g,string text,Rectangle r,Color color){
  if(!Regex.IsMatch(text,"^[a-zA-Z0-9 .-]+$")||text.Length>64)return false;
  int k=Math.Max(1,r.Height/10);
  if(text.Length*6*k>r.Width)return false;
  using(var shadow=new SolidBrush(Color.FromArgb(color.R/4,color.G/4,color.B/4)))
  using(var ink=new SolidBrush(color)){
   for(int d=1;d>=0;d--){
    int x=r.X+d*k,y=r.Y+(r.Height-8*k)/2+d*k;
    foreach(char ch in text){
     if(ch==' '){x+=4*k;continue;}
     string bits=ch=='-'?"0000001f000000":ch=='.'?"00000000000004":ch<='9'?nums[ch-'0']:abc[ch>='a'?26+ch-'a':ch-'A'];
     for(int j=0;j<7;j++){int n=Convert.ToInt32(bits.Substring(2*j,2),16);for(int i=0;i<5;i++)if((n&(16>>i))!=0)g.FillRectangle(d==0?ink:shadow,x+i*k,y+j*k,k,k);}
     x+=6*k;
    }
   }
  }
  return true;
 }

 void HoverBox(Graphics g){
  if(lastTip==""||!Enabled)return;
  var ls=lastTip.Split('\n');
  int size=Math.Max(13,(int)(17*z)),pad=Math.Max(7,size/2),line=size+5;
  using(var f=new Font("Malgun Gothic",size,FontStyle.Regular,GraphicsUnit.Pixel))
  using(var outer=new SolidBrush(Color.FromArgb(245,16,0,16)))
  using(var edge=new LinearGradientBrush(new Point(0,0),new Point(0,ls.Length*line+2*pad),Color.FromArgb(86,20,176),Color.FromArgb(38,8,79))){
   TextFormatFlags flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
   int w=Math.Min(ClientSize.Width-18,2*pad+ls.Max(l=>Math.Max(Regex.IsMatch(l,"^@?[a-zA-Z0-9 .-]+$")?l.TrimStart('@').Length*6*(line/10):0,TextRenderer.MeasureText(g,l,f,Size.Empty,flags).Width))+10);
   int h=ls.Length*line+2*pad;
   int x=cursor.X+24,y=cursor.Y-20;
   if(x+w>ClientSize.Width-6)x=cursor.X-18-w;
   x=Math.Max(6,Math.Min(x,ClientSize.Width-w-6));y=Math.Max(6,Math.Min(y,ClientSize.Height-h-6));
   if(y<query.Bottom+3&&x+w>query.Left&&x<query.Right)y=query.Bottom+4;
   g.FillRectangle(outer,x+2,y-2,w-4,h+4);g.FillRectangle(outer,x,y,w,h);
   edge.TranslateTransform(0,y);
   using(var pen=new Pen(edge,2))g.DrawRectangle(pen,x+2,y+1,w-4,h-2);
   for(int i=0;i<ls.Length;i++){
    var r=new Rectangle(x+pad,y+pad+line*i,w-pad*2,line);
    var c=i==0?Color.White:ls[i].StartsWith("@")?Color.FromArgb(122,137,255):ls[i].Contains("부족")?Color.Salmon:ls[i].Contains("제작 가능")?Color.FromArgb(112,249,126):Color.FromArgb(194,194,194);
    string lineText=ls[i].TrimStart('@');
    if((i==0||ls[i].StartsWith("@"))&&PixelName(g,lineText,r,c))continue;
    var shadow=r;shadow.Offset(1,1);
    TextRenderer.DrawText(g,lineText,f,shadow,Color.Black,flags);
    TextRenderer.DrawText(g,lineText,f,r,c,flags);
   }
  }
 }
 void ToolsMenu(Point p){
  var menu=new ContextMenuStrip();
  foreach(var b in new[]{connect,sample,files,phone,layout,update,help}){
   var button=b;var entry=menu.Items.Add(b.Text,null,(o,e)=>button.PerformClick());entry.Enabled=b.Enabled;
  }
  menu.Closed+=(o,e)=>BeginInvoke(new Action(menu.Dispose));menu.Show(this,p);
 }

 void DrawStock(Graphics g){
  var state=g.Save();g.ResetTransform();g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
  Func<int,int> X=v=>left+(int)Math.Round(z*v),Y=v=>top+(int)Math.Round(z*v);
  using(var qty=new Font("Consolas",(float)Math.Max(11,15*z),FontStyle.Bold,GraphicsUnit.Pixel))
  using(var name=new Font("Malgun Gothic",(float)Math.Max(11,15*z),FontStyle.Bold,GraphicsUnit.Pixel))
  using(var small=new Font("Malgun Gothic",(float)Math.Max(10,12*z),GraphicsUnit.Pixel))
  using(var bg=new SolidBrush(Color.FromArgb(220,16,20,28)))
  using(var odd=new SolidBrush(Color.FromArgb(46,50,56)))
  using(var even=new SolidBrush(Color.FromArgb(55,60,66)))
  using(var focus=new Pen(Color.FromArgb(192,241,255),2)){
   var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine;
   for(int i=0;i<11*Columns;i++){
    int j=i+row*Columns,x=141+54*(i%Columns),y=108+54*(i/Columns);
    int l=X(x),t=Y(y),w=X(x+48)-l,h=Y(y+48)-t,right=listMode?X(621):l+w;
    if(listMode)g.FillRectangle(i%2==0?odd:even,X(139),Y(y-2),X(623)-X(139),Y(y+52)-Y(y-2));
    if(j>=shown.Count)continue;
    var a=shown[j];Bitmap b=null;try{b=IconFor(a.name);}catch(IOException){}catch(InvalidDataException){}
    int size=listMode?Math.Max(16,(int)(42*z)):w;
    if(b!=null)g.DrawImage(b,new Rectangle(l+(w-size)/2,t+(h-size)/2,size,size),0,0,16,16,GraphicsUnit.Pixel);
    else{
     g.FillRectangle(a.type=="F"?Brushes.SteelBlue:Brushes.DarkSlateGray,l,t,w,h);
     TextRenderer.DrawText(g,new StringInfo(a.name).SubstringByTextElements(0,Math.Min(2,new StringInfo(a.name).LengthInTextElements)),name,new Rectangle(l,t,w,h*2/3),Color.White,flags|TextFormatFlags.HorizontalCenter);
    }
    Color accent=a.type=="F"?Color.FromArgb(152,224,255):Color.White;
    if(listMode){
     string exact=a.count.ToString("N0")+" "+a.unit;
     int split=right-TextRenderer.MeasureText(g,exact,qty,Size.Empty,TextFormatFlags.NoPadding).Width-10;
     int begin=X(196);
     TextRenderer.DrawText(g,a.name,name,new Rectangle(begin,t,Math.Max(1,split-begin-4),h*55/100),Color.White,flags);
     TextRenderer.DrawText(g,exact,qty,new Rectangle(split,t,right-split-4,h*55/100),accent,flags|TextFormatFlags.Right);
     string sub=(a.type=="C"?"제작 잔여량":a.type=="F"?"유체":"아이템")+(a.craft?"  ·  제작 가능":"")+(Low(a)?"  ·  "+(goals[a.key]-a.count).ToString("N0")+" 부족":"")+"   "+a.registry;
     TextRenderer.DrawText(g,sub,small,new Rectangle(begin,t+h/2,right-begin-4,h/2),Low(a)?Color.SandyBrown:Color.LightGray,flags);
    }else{
     Bitmap number=Amount(a.count==0&&a.craft?"Craft":Stock.Short(a.count));
     g.DrawImageUnscaled(number,right-number.Width,t+h-number.Height);
    }
    if(Low(a))g.FillRectangle(Brushes.OrangeRed,right-8,t,8,8);
    if(stars.Contains(a.key))g.FillRectangle(Brushes.Gold,l,t,8,8);
    if(hover==i)using(var light=new SolidBrush(Color.FromArgb(100,255,255,255)))g.FillRectangle(light,l,t,right-l,h);
   }
  }
  g.Restore(state);
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.TranslateTransform(left,top);g.ScaleTransform((float)z,(float)z);
  g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
  g.DrawImage(frame,0,0,705,720);ControlsAE(g);
  g.DrawImage(bar,639,108+(Limit>0?543*row/Limit:0),36,45);
  DrawStock(g);
  if(cpu){g.FillRectangle(Brushes.Silver,132,64,175,35);using(var f=new Font("Consolas",23,FontStyle.Bold,GraphicsUnit.Pixel))g.DrawString("Crafting",f,Brushes.DimGray,135,68);}
  if(shown.Count==0){g.FillRectangle(Brushes.DimGray,207,309,296,41);g.DrawString(cpu?"진행 중인 제작 정보 없음":"표시할 품목 없음   ·   Esc 초기화",Font,Brushes.White,230,320);}
  bool[] active={sort!=1,view!=0,reverse,!auto,!remember,zoom!=0,kind==1,kind==2,pinned,cpu};
  for(int i=0;i<10;i++)if(active[i])g.FillRectangle(Brushes.LightGreen,i==9?630:i<6?63:9,i==9?94:120+i%6*60,42,3);
  g.ResetTransform();HoverBox(g);
 }
 Point At(MouseEventArgs e){return new Point((int)((e.X-left)/z),(int)((e.Y-top)/z));}
 int Slot(Point p){int x=p.X-138,y=p.Y-105;return x>=0&&x<486&&y>=0&&y<594?(listMode?0:x/54)+y/54*Columns:-1;}
 int Tool(Point p){
  if(new Rectangle(624,41,75,62).Contains(p))return 9;
  if(new Rectangle(180,0,450,39).Contains(p))return 10;
  for(int i=0;i<9;i++)if(new Rectangle(i<6?60:6,78+i%6*60,48,48).Contains(p))return i;
  return -1;
 }
 bool Low(Stock a){long target;return goals.TryGetValue(a.key,out target)&&target>a.count;}
 string pendingDir="",pendingToken="";
 DateTime submitted;
 void CheckOrder(){
  if(pendingToken==""||!Enabled)return;
  string code="",message="";
  try{
   var reply=Encoding.UTF8.GetString(Stock.Bounded(Path.Combine(pendingDir,"me-reply.txt"),256)).Trim().Split(' ');
   if(reply.Length==3&&reply[0]=="ME4"&&reply[1]==pendingToken)code=reply[2];
  }catch{}
  switch(code){
   case "done":message="제작 완료";break;
   case "started":message="AE2가 요청을 받았어. 망치에서 제작 CPU를 확인할 수 있어.";break;
   case "failed":message="AE2 제작 실패. 재료와 제작 CPU를 확인해 줘.";break;
   case "cancelled":message="제작 취소됨";break;
   case "invalid":case "ambiguous":message="일치하는 패턴을 하나로 확정할 수 없어 요청을 거절했어.";break;
   case "unknown":message="제작 결과를 확인할 수 없어. 다시 요청하기 전에 CPU를 확인해 줘.";break;
   default:if((DateTime.UtcNow-submitted).TotalSeconds<110)return;
    message="OC 응답을 받지 못했어. 재전송 전에 CPU와 디스크 동기화를 확인해 줘.";break;
  }
  pendingToken="";MainError(message);
 }
 void CpuDetails(Stock a){
  var lines=new List<string>{a.registry+"    "+a.name+"    "+a.count.ToString("N0"),""};
  try{
   if(watch=="")throw new InvalidDataException();
   string path=Path.Combine(Path.GetDirectoryName(watch),"me-cpu.tsv");
   string[] rows=Encoding.UTF8.GetString(Stock.Bounded(path,262144)).TrimEnd().Split('\n');
   if(rows[0]!="CPU4"||rows.Last()!="END"||Math.Abs((File.GetLastWriteTimeUtc(path)-stamp).TotalSeconds)>180)throw new InvalidDataException();
   foreach(var l in rows){
    var col=l.Split('\t');long n;
    if(col.Length==4&&col[0]==a.registry&&long.TryParse(col[3],out n))
     lines.Add((col[1]=="activeItems"?"제작 중":col[1]=="storedItems"?"보유":"대기")+"     "+n.ToString("N0")+"     "+col[2]);
   }
  }catch{}
  if(lines.Count==2)lines.Add("세부 내역 없음 · 0.4 OC 스크립트가 필요합니다.");
  using(var f=new Form{Text="Crafting Status",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(570,400),Font=Font}){
   f.Controls.Add(new TextBox{ReadOnly=true,Multiline=true,Dock=DockStyle.Fill,BackColor=Color.FromArgb(26,23,34),ForeColor=Color.White,ScrollBars=ScrollBars.Vertical,Lines=lines.ToArray()});
   f.ShowDialog(this);
  }
 }
 void Craft(Stock a){
  if(pendingToken!=""){MainError("앞선 제작 요청의 응답을 기다리고 있어.");return;}
  using(var f=new Form{Text="Select Amount",StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ClientSize=new Size(410,248),BackColor=Color.Silver,Font=new Font("Malgun Gothic",10)}){
   var input=new NumericUpDown{Minimum=1,Maximum=1000000000,Value=1,Left=24,Top=99,Width=362,ThousandsSeparator=true,BackColor=Color.FromArgb(60,60,60),ForeColor=Color.White,TextAlign=HorizontalAlignment.Center};
   f.Controls.Add(new Label{Text=a.name+"  ("+a.unit+")",Left=24,Top=14,Width=360,Height=31,UseMnemonic=false,AutoEllipsis=true});
   f.Controls.Add(input);
   int[] steps={1,10,100,1000};
   for(int i=0;i<4;i++)foreach(int sign in new[]{1,-1}){
    int delta=steps[i]*sign;
    var b=new Button{Text=(delta>0?"+":"")+delta,Width=86,Height=35,Left=24+i*92,Top=sign>0?51:141};
    b.Click+=(o,e)=>input.Value=Math.Max(1m,Math.Min(input.Maximum,input.Value+delta));f.Controls.Add(b);
   }
   var next=new Button{Text=watch==""?"예시 · 수량 확인":"다음  →",Left=211,Top=192,Width=175,Height=38,DialogResult=DialogResult.OK};
   f.Controls.Add(next);f.AcceptButton=next;
   f.Controls.Add(new Button{Text="취소",Left=24,Top=192,Width=175,Height=38,DialogResult=DialogResult.Cancel});
   f.CancelButton=(Button)f.Controls[f.Controls.Count-1];
   string source=watch;
   if(f.ShowDialog(this)!=DialogResult.OK)return;
   if(source==""){MainError("예시 창고에서는 수량만 확인할 수 있어. 실제 제작은 재고 연결 후 가능해.");return;}
   if(MessageBox.Show(this,a.name+"\n"+input.Value.ToString("N0")+" "+a.unit+"\n\n실제 AE2에 제작을 요청할까? 재료와 전력을 사용해.","Confirm Crafting",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   try{
    if(source!=watch||Path.GetFileName(source)!="me-stock.tsv"||source.StartsWith(@"\\")||fault!=""||Math.Abs((DateTime.UtcNow-stamp).TotalSeconds)>150||stock.Count(x=>x.key==a.key&&x.craft)!=1)throw new IOException("최신 재고와 하나의 제작 패턴이 필요해.");
    string dir=Path.GetDirectoryName(source),ready=Path.Combine(dir,"me-ready.txt");
    if(Math.Abs((DateTime.UtcNow-File.GetLastWriteTimeUtc(ready)).TotalSeconds)>12)throw new IOException("OC 응답 없음. 새 스크립트를 /me.lua craft 로 실행하고 디스크 동기화를 확인해 줘.");
    string hello=Encoding.ASCII.GetString(Stock.Bounded(ready,150)).Trim();
    if(!Regex.IsMatch(hello,@"^ME4 [0-9]{1,20}-[0-9]{1,20}-[0-9]{1,12}-[0-9]{1,8}$"))throw new IOException("OC가 읽기 전용이거나 다른 요청을 처리 중이야.");
    string token=hello.Substring(4);
    string path=Path.Combine(dir,"me-order-"+token+".txt");
    string line=string.Join("\t","ME4",token,a.type,a.registry,a.meta,a.name,input.Value.ToString("0",CultureInfo.InvariantCulture))+"\n";
    byte[] buf=Encoding.UTF8.GetBytes(line);
    if(buf.Length>2048)throw new IOException("품목 이름이 너무 길어.");
    string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
    try{File.WriteAllBytes(tmp,buf);File.Move(tmp,path);}finally{if(File.Exists(tmp))File.Delete(tmp);}
    pendingToken=token;pendingDir=dir;submitted=DateTime.UtcNow;
    MainError("OC에 요청을 보냈어. 제작 접수 결과를 기다리는 중이야.");
   }catch(Exception ex){MainError("제작 요청 중단\n"+ex.Message);}
  }
 }

 void Detail(Stock a){
  if(a.type=="C"){CpuDetails(a);return;}
  using(var f=new Form{Text="ME Terminal",ClientSize=new Size(425,250),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=Font,BackColor=BackColor,ForeColor=Color.White}){
   var pic=new PictureBox{Left=10,Top=10,Size=new Size(64,64)};
   try{var img=IconFor(a.name);if(img!=null){var big=new Bitmap(64,64);using(var gg=Graphics.FromImage(big)){gg.InterpolationMode=InterpolationMode.NearestNeighbor;gg.PixelOffsetMode=PixelOffsetMode.Half;gg.DrawImage(img,0,0,64,64);}pic.Image=big;}}catch{}
   long g;goals.TryGetValue(a.key,out g);
   var target=new NumericUpDown{Left=14,Top=149,Width=260,ThousandsSeparator=true,Maximum=long.MaxValue,Value=g};
   var ok=new Button{Text="목표 저장",Left=288,Top=145,Width=117,Height=33,BackColor=Color.FromArgb(63,76,85),DialogResult=DialogResult.OK};
   f.Controls.AddRange(new Control[]{pic,new Label{Text=Description(a),Left=76,Top=13,Width=335,Height=101,UseMnemonic=false,AutoEllipsis=true},new Label{Left=14,Top=118,Text="목표 재고 ("+a.unit+")",AutoSize=true},target,ok,new Label{Left=14,Top=195,Width=400,Text="0으로 저장하면 목표가 해제됩니다. 우클릭으로 즐겨찾기를 설정합니다.",Height=48}});
   f.AcceptButton=ok;
   if(f.ShowDialog(this)==DialogResult.OK){
    if(target.Value==0)goals.Remove(a.key);else goals[a.key]=(long)target.Value;
    try{Stock.Write(targets,Encoding.UTF8.GetBytes(string.Join("\n",goals.Select(k=>k.Value+"\t"+k.Key))));}catch{MainError("목표 설정 저장 실패");}
    Filter(false);
   }
   if(pic.Image!=null)pic.Image.Dispose();
  }
 }
 string Description(Stock a){
  return a.name+"\n"+(a.type=="C"?"제작 잔여량  ":"저장량  ")+a.count.ToString("N0")+" "+a.unit+(a.craft?"\n제작 가능  ·  휠 클릭":"")+(Low(a)?"\n목표까지 "+(goals[a.key]-a.count).ToString("N0")+" "+a.unit+" 부족":"")+"\n@"+a.registry.Split(':')[0];
 }
 void ScrollTo(int n){row=Math.Max(0,Math.Min(Limit,n));lastTip="";tip.Hide(this);Invalidate();}
 protected override void OnMouseMove(MouseEventArgs e){
  var p=At(e);if(drag){ScrollTo((int)Math.Round((p.Y-130)*Limit/543.0));return;}
  int i=Slot(p),t=Tool(p),j=i+row*Columns;
  string msg=t==10?"Item Subsets\n좌클릭  ·  필터 변경\n우클릭  ·  앱 메뉴 (F1)":t>=0?tools[t]+(t==0?" · "+orders[sort]:t==1?" · "+views[view]:""):i>=0&&j<shown.Count?Description(shown[j]):"";
  hover=i;cursor=e.Location;lastTip=msg;Invalidate();
 }
 protected override void OnMouseLeave(EventArgs e){hover=-1;lastTip="";tip.Hide(this);Invalidate();}
 protected override void OnMouseWheel(MouseEventArgs e){ScrollTo(row-Math.Sign(e.Delta));}
 protected override void OnMouseUp(MouseEventArgs e){drag=false;Capture=false;}
 protected override void OnMouseDown(MouseEventArgs e){
  var p=At(e);lastTip="";tip.Hide(this);ActiveControl=null;Invalidate();
  if(new Rectangle(636,105,42,594).Contains(p)){drag=Capture=true;OnMouseMove(e);return;}
  int i=Slot(p),t=Tool(p),j=i+row*Columns;
  if(i>=0&&j<shown.Count){
   var a=shown[j];
   if(a.type!="C"&&a.craft&&(e.Button==MouseButtons.Middle||e.Button==MouseButtons.Left&&a.count==0)){Craft(a);return;}
   if(e.Button==MouseButtons.Middle)return;
   if(e.Button==MouseButtons.Right){
    if(!stars.Remove(a.key))stars.Add(a.key);
    try{Stock.Write(pins,Encoding.UTF8.GetBytes(string.Join("\n",stars)));}catch{MainError("즐겨찾기를 저장할 수 없습니다.");}
    Filter(false);
   }else Detail(a);
   return;
  }
  if(t<0){if(e.Button==MouseButtons.Right)ToolsMenu(e.Location);return;}
  int d=e.Button==MouseButtons.Right?-1:1;
  switch(t){
   case 0:sort=(sort+d+4)%4;break;
   case 1:view=(view+d+4)%4;cpu=false;break;
   case 2:reverse=!reverse;break;
   case 3:auto=!auto;if(auto)query.Focus();break;
   case 4:remember=!remember;SaveSearch();break;
   case 5:zoom=(zoom+d+3)%3;
    if(WindowState==FormWindowState.Normal){int unit=zoom==1?2:zoom==2?4:3;var a0=Screen.FromControl(this).WorkingArea;ClientSize=new Size(Math.Min(a0.Width-20,unit*235+10),Math.Min(a0.Height-48,unit*240+8));CenterToScreen();}
    Place();break;
   case 6:case 7:kind=kind==t-5?0:t-5;cpu=false;break;
   case 8:pinned=!pinned;break;
   case 9:cpu=!cpu;query.Clear();break;
   case 10:
    if(e.Button==MouseButtons.Right){ToolsMenu(e.Location);return;}
    var menu=new ContextMenuStrip();
    foreach(string n in new[]{"전체","아이템","유체","제작 가능","즐겨찾기","목표 미달","제작 CPU"}){
     string choice=n;
     menu.Items.Add(n,null,(s,a)=>{ResetFilters();kind=choice=="아이템"?1:choice=="유체"?2:0;view=choice=="제작 가능"?1:choice=="즐겨찾기"?2:choice=="목표 미달"?3:0;cpu=choice=="제작 CPU";Filter();});
    }
    menu.Items.Add(new ToolStripSeparator());menu.Items.Add("앱 메뉴   F1",null,(o,ev)=>BeginInvoke(new Action(()=>ToolsMenu(e.Location))));
    menu.Closed+=(s,a)=>BeginInvoke(new Action(menu.Dispose));menu.Show(this,e.Location);return;
  }
  Filter();
 }
 protected override bool ProcessCmdKey(ref Message m,Keys key){
  if(key==Keys.F1){ToolsMenu(new Point(left+(int)(180*z),top+(int)(40*z)));return true;}
  if(key==(Keys.Control|Keys.L)){layout.PerformClick();return true;}
  if(key==Keys.Escape){ResetFilters();return true;}
  if(key==Keys.PageDown||key==Keys.PageUp){ScrollTo(row+(key==Keys.PageDown?11:-11));return true;}
  if(key==(Keys.Control|Keys.F)||key==Keys.OemQuestion&&!query.Focused){query.Focus();query.SelectAll();return true;}
  return base.ProcessCmdKey(ref m,key);
 }
 protected override void OnKeyPress(KeyPressEventArgs e){
  if(auto&&!query.Focused&&!char.IsControl(e.KeyChar)){query.Focus();query.AppendText(e.KeyChar.ToString());e.Handled=true;}
  base.OnKeyPress(e);
 }
 void Swap(){
  if(reading)return;
  if(watch==""&&File.Exists(cfg)){
   watch=File.ReadAllText(cfg);sample.Text="예시 창고";stock=new List<Stock>();stamp=attempt=default(DateTime);fault="";
   try{stock=Stock.Parse(Stock.Bounded(cache));stamp=File.GetLastWriteTimeUtc(cache);}catch{}
   ResetFilters();timer.Start();
  }else Demo();
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,string l);
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 [STAThread]public static void Main(string[] args){
  try{
   System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.SystemDefault;
   int pid;
   if(args.Length==3&&args[0]=="--apply"&&int.TryParse(args[1],out pid)&&Regex.IsMatch(args[2],"^[0-9a-f]{32}$")){Apply(pid,args[2]);return;}
   SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   content=Bundle.Prepare(root,local,typeof(Terminal).Assembly);assets=Path.Combine(content,"assets");
   Application.Run(new Terminal());}
  catch(Exception ex){MainError("실행 오류 · "+ex.GetType().Name+"\n"+ex.Message+"\n"+(ex.TargetSite==null?"":ex.TargetSite.Name));}
 }
}

// Embedded UI update
public static class Mobile{
 public static string Template(byte[] data){
  string hash=Feed.Hash(data),text=Encoding.UTF8.GetString(data);
  if(hash=="8f41beee2f4c0ccd6b0982ad0ef0a4575be707ddd7dc04714a5b160d641dd242")return text;
  if(hash!="a9bbb31e72ca241b5101d07ddb60d298626f3e25cf029d6bb18fbef55793b576")throw new InvalidDataException("모바일 템플릿이 변경되었습니다. 공식 압축 파일의 assets 폴더를 복원하세요.");
  return text.Substring(0,text.IndexOf("function builtin",StringComparison.Ordinal)).Replace("<meta name=viewport",@"<meta http-equiv=""Content-Security-Policy"" content=""default-src 'none'; script-src 'unsafe-inline' blob:; style-src 'unsafe-inline'; img-src data:; connect-src https://raw.githubusercontent.com/yourhe5/GTNH-AE2-Discord/terminal-stable/terminal/ https://raw.githubusercontent.com/yourhe5/GTNH-AE2-Discord/terminal-verified/terminal/; base-uri 'none'; form-action 'none'""><meta name=""referrer"" content=""no-referrer""><meta name=viewport")+Encoding.UTF8.GetString(Convert.FromBase64String("ZnVuY3Rpb24gYnVpbHRpbihidW5kbGUsYXNzZXRzKXsKY29uc3QgJD1pZD0+ZG9jdW1lbnQuZ2V0RWxlbWVudEJ5SWQoaWQpLGZtdD1uPT5uLnRvTG9jYWxlU3RyaW5nKCdlbi1VUycpLGRhdGE9YnVuZGxlLnJvd3MsZ29hbHM9e30sZ29hbD1hPT5nb2Fsc1thLmlkXT8/YS5nLGxvdz1hPT5nb2FsKGEpPmEudixzYXZlPSgpPT57fQpsZXQgbGl2ZT1mYWxzZSxzZWw9MCxmYXY9ZGF0YS5maWx0ZXIoYT0+YS5zdGFyKS5tYXAoYT0+YS5pZCkKY29uc3QgY3Y9JCgnc2NyZWVuJyksYz1jdi5nZXRDb250ZXh0KCcyZCcpLHRleD17fSxxPSQoJ3EnKSxib3g9JCgnYm94JyksdGlwPSQoJ3RpcCcpLHBvcD0kKCdwb3AnKQpjb25zdCBmb250PXtiOicxMDEwMWUxMTExMTExZScsaDonMTAxMDE2MTkxMTExMTEnLGs6JzEwMTAxMjE0MTgxNDEyJywnMCc6JzBlMTExMzE1MTkxMTBlJywnMSc6JzA0MGMwNDA0MDQwNDBlJywnMic6JzBlMTEwMTAyMDQwODFmJywnMyc6JzFlMDEwMTBlMDExMTBlJywnNCc6JzAyMDYwYTEyMWYwMjAyJywnNSc6JzFmMTAxZTAxMDExMTBlJywnNic6JzA2MDgxMDFlMTExMTBlJywnNyc6JzFmMDEwMjA0MDgwODA4JywnOCc6JzBlMTExMTBlMTExMTBlJywnOSc6JzBlMTExMTBmMDEwMjBjJyxLOicxMTEyMTQxODE0MTIxMScsTTonMTExYjE1MTUxMTExMTEnLEI6JzFlMTExMTFlMTExMTFlJyxUOicxZjA0MDQwNDA0MDQwNCcsRTonMWYxMDEwMWUxMDEwMWYnLEk6JzBlMDQwNDA0MDQwNDBlJyxDOicwZTExMTAxMDEwMTEwZScsUDonMWUxMTExMWUxMDEwMTAnLFU6JzExMTExMTExMTExMTBlJyxGOicxZjEwMTAxZTEwMTAxMCcsUzonMGYxMDEwMGUwMTAxMWUnLEE6JzBlMTExMTFmMTExMTExJyxSOicxZTExMTExZTE0MTIxMScsRzonMGUxMTEwMTcxMTExMGUnLGU6JzAwMDAwZTExMWYxMDBlJyxyOicwMDAwMTYxOTEwMTAxMCcsbTonMDAwMDFhMTUxNTE1MTUnLGk6JzAxMDAwMTAxMDEwMTAxJyxuOicwMDAwMWUxMTExMTExMScsYTonMDAwMDBlMDEwZjExMGYnLGw6JzAyMDIwMjAyMDIwMjAxJyx2OicwMDAwMTExMTExMGEwNCcsdDonMDAwNDBlMDQwNDA0MDMnLG86JzAwMDAwZTExMTExMTBlJyx5OicwMDAwMTExMTExMGYwZScsczonMDAwMDBmMTAwZTAxMWUnLGc6JzAwMDAwZjExMGYwMTBlJyxmOicwMzA0MDQwZTA0MDQwNCcsdTonMDAwMDExMTExMTExMGYnLGQ6JzAxMDEwMTBmMTExMTBmJyxwOicwMDAwMWUxMTFlMTAxMCcsYzonMDAwMDBmMTAxMDEwMGYnLCcgJzonMDAwMDAwMDAwMDAwMDAnLCctJzonMDAwMDAwMWYwMDAwMDAnLCcuJzonMDAwMDAwMDAwMDAwMDEnfQpmdW5jdGlvbiB3b3JkKHMseCx5LGssY29sLHNoYWRvdz1mYWxzZSxyaWdodD1mYWxzZSl7CiB4Kz1veDtsZXQgdz1hPT4oe2k6MSxsOjIsdDo0LGY6NCwnICc6MywnLic6MX1bYV18fDUpCiBpZihyaWdodClrPU1hdGgubWF4KDEsTWF0aC5mbG9vcihrKnNjYWxlKy4zNSkpL3NjYWxlO2lmKHJpZ2h0KXgtPVsuLi5zXS5yZWR1Y2UoKHYsYSk9PnYrdyhhKSsxLDApKmstawogZnVuY3Rpb24gZHJhdyh4LHksY29sKXtjLmZpbGxTdHlsZT1jb2w7Zm9yKGxldCBhIG9mIHMpe2xldCBiaXRzPWZvbnRbYV18fGZvbnRbJyAnXTtmb3IobGV0IGo9MDtqPDc7aisrKXtsZXQgcm93PXBhcnNlSW50KGJpdHMuc2xpY2UoaioyLGoqMisyKSwxNik7Zm9yKGxldCBpPTA7aTx3KGEpO2krKylpZihyb3cmKDE8PHcoYSktMS1pKSljLmZpbGxSZWN0KHgraSprLHkraiprLGssayl9eCs9KHcoYSkrMSkqa319CiBpZihzaGFkb3cpe2Zvcihjb25zdCBbZHgsZHldIG9mIFtbMSwwXSxbMCwxXSxbLTEsMF0sWzAsLTFdLFsxLDFdXSlkcmF3KHgrZHgvc2NhbGUseStkeS9zY2FsZSwnIzE4MTgxOCcpfWRyYXcoeCx5LGNvbCkKfQpsZXQgc2NhbGU9Myxjb2xzPTkscm93cz03LHN0eWxlPTAsc29ydD0xLHJldmVyc2U9ZmFsc2UsdHlwZT0wLHZpZXc9MCxwaW49ZmFsc2UsY3B1PWZhbHNlLGF1dG89ZmFsc2Usa2VlcD10cnVlLHBvcz0wLG1hcmtzPVtdLGhvdmVyPW51bGwscmVzdWx0PVtdLG94PTM4LHI9MCxIPTAsVz0wCmxldCBjYXB0dXJlPWZhbHNlCmZ1bmN0aW9uIHRleHR1cmUodCx1LHYsdyxoLHgseSl7bGV0IGY9dD09J3JlZic/MzoxO2MuZHJhd0ltYWdlKHRleFt0XSx1LHYsdyxoLG94K3gseSx3L2YsaC9mKX0KZnVuY3Rpb24gc3ByaXRlKG4seCx5KXt0ZXh0dXJlKCdzdGF0ZXMnLG4lMTYqMTYsTWF0aC5mbG9vcihuLzE2KSoxNiwxNiwxNix4LHkpfQpmdW5jdGlvbiBpdGVtKGEseCx5KXt0ZXh0dXJlKCdpY29ucycsYS5pZCUxNioxNixNYXRoLmZsb29yKGEuaWQvMTYpKjE2LDE2LDE2LHgseSl9CmZ1bmN0aW9uIGZpbGwoeCx5LHcsaCxjb2wpe2MuZmlsbFN0eWxlPWNvbDtjLmZpbGxSZWN0KHgrb3gseSx3LGgpfQpmdW5jdGlvbiB6b25lKHgseSx3LGgsbGFiZWwsZm4sYWx0KXtsZXQgYj17eCx5LHcsaCxsYWJlbCxmbixhbHR9O21hcmtzLnB1c2goYik7aWYoaG92ZXImJmIueD09aG92ZXIueCYmYi55PT1ob3Zlci55KXtmaWxsKHgseSx3LGgsJyNmZmZmZmYxYScpO2Muc3Ryb2tlU3R5bGU9JyNmZmY2YjMnO2MubGluZVdpZHRoPTEvc2NhbGU7Yy5zdHJva2VSZWN0KG94K3grLjUvc2NhbGUseSsuNS9zY2FsZSx3LTEvc2NhbGUsaC0xL3NjYWxlKX19CmZ1bmN0aW9uIGJ1dHRvbihuLHgseSxsYWJlbCxmbixhY3RpdmU9dHJ1ZSl7c3ByaXRlKDI1NSx4LHkpO2lmKHR5cGVvZiBuPT0nbnVtYmVyJylzcHJpdGUobix4LHkpO2Vsc2UgaXRlbShuLHgseSk7aWYoIWFjdGl2ZSlmaWxsKHgseSwxNiwxNiwnIzAwMDcnKTt6b25lKHgseSwxNiwxNixsYWJlbCxmbiwoKT0+Zm4oLTEpKX0KZnVuY3Rpb24gc2l6ZShuKXsKIGZvcihjb25zdCBbdix1XSBvZiBbWzFlMTIsJ1QnXSxbMWU5LCdHJ10sWzFlNiwnTSddLFsxZTMsJ2snXV0paWYobj49diYmKHY+MTAwMHx8bj49MTAwMDApKXJldHVybiAobjwxMCp2PyhNYXRoLmZsb29yKG4qMTAvdikvMTApLnRvRml4ZWQoMSk6TWF0aC5mbG9vcihuL3YpKSt1CiByZXR1cm4gU3RyaW5nKG4pCn0KbGV0IGxpc3Q9ZmFsc2UKY29uc3Qgc3RyaWRlPSgpPT5saXN0PzE6Y29scwpmdW5jdGlvbiBjb3VudChhLG4seCx5KXsKIGNvbnN0IHM9bj09PTAmJmEuY3JhZnQ/J0NyYWZ0JzpuPj0xZTE1Pyc+OTk5VCc6c2l6ZShuKSxyaWdodD1NYXRoLnJvdW5kKChveCt4KzE2KSpzY2FsZSksYm90dG9tPU1hdGgucm91bmQoKHkrMzQpKnNjYWxlKQogYy5zYXZlKCk7Yy5yZXNldFRyYW5zZm9ybSgpCiBjLmZvbnQ9J2JvbGQgJytNYXRoLnJvdW5kKHNjYWxlKihzLmxlbmd0aD40PzQuNjU6NS4xNSkpKydweCBDb25zb2xhcywgRGVqYVZ1IFNhbnMgTW9ubywgbW9ub3NwYWNlJwogYy50ZXh0QmFzZWxpbmU9J21pZGRsZSc7Yy50ZXh0QWxpZ249J3JpZ2h0JwogY29uc3Qgdz1NYXRoLm1pbigxNipzY2FsZSxNYXRoLmNlaWwoYy5tZWFzdXJlVGV4dChzKS53aWR0aCsxLjM1KnNjYWxlKSksaD1NYXRoLnJvdW5kKDUuODUqc2NhbGUpCiBjLmZpbGxTdHlsZT0ncmdiYSgxMywxNywyNCwuODYpJztjLmZpbGxSZWN0KHJpZ2h0LXcsYm90dG9tLWgsdyxoKQogYy5maWxsU3R5bGU9JyNmZmYnO2MuZmlsbFRleHQocyxyaWdodC0uNipzY2FsZSxib3R0b20taC8yKy4yNSpzY2FsZSx3LXNjYWxlKQogYy5yZXN0b3JlKCkKfQpmdW5jdGlvbiBsaW5lKGEsaSl7CiBjb25zdCB4PTkseT0xOCtpKjE4LHc9Y29scyoxOC0yCiBmaWxsKHgtMC41LHktLjUsdysxLDE3LjksaSUyPycjMzAzNDNiJzonIzM4M2U0NicpCiBpZighYSlyZXR1cm4KIHN0b2NrSWNvbihhLHgseSkKIGMuc2F2ZSgpO2MuYmVnaW5QYXRoKCk7Yy5yZWN0KHgrb3grMTgseSx3LTIwLDE2KTtjLmNsaXAoKQogYy50ZXh0QmFzZWxpbmU9J21pZGRsZSc7Yy5mb250PSdib2xkIDYuN3B4IEFyaWFsLCBOb3RvIFNhbnMgQ0pLIEtSLCBzYW5zLXNlcmlmJztjLmZpbGxTdHlsZT0nI2ZmZicKIGxldCBuPWEubgogaWYoYy5tZWFzdXJlVGV4dChuKS53aWR0aD53LTIxKXt3aGlsZShuLmxlbmd0aCYmYy5tZWFzdXJlVGV4dChuKyfigKYnKS53aWR0aD53LTIxKW49bi5zbGljZSgwLC0xKTtuKz0n4oCmJ30KIGMuZmlsbFRleHQobix4K294KzE5LHkrNC42KQogYy5maWxsU3R5bGU9bG93KGEpPycjZmZjMjc4JzphLnQ9PSdmbHVpZCc/JyM5NWUyZmYnOicjZGNlOWYwJwogYy5mb250PSdib2xkIDUuNjVweCBBcmlhbCwgTm90byBTYW5zIENKSyBLUiwgc2Fucy1zZXJpZic7Yy5maWxsVGV4dCgoZmF2LmluY2x1ZGVzKGEuaWQpPyfimIUgICc6JycpK2EuZXhhY3QrJyAnK2EudSsobG93KGEpPycgICDiiJInK2ZtdChnb2FsKGEpLWEudik6YS5jcmFmdD8nICAgQ3JhZnQnOicnKSx4K294KzE5LHkrMTIsdy0yMSkKIGMucmVzdG9yZSgpO3pvbmUoeCx5LHcsMTcsZGVzY3JpcHRpb24oYSksKCk9PmRldGFpbChhKSwoKT0+dG9nZ2xlKGEpKQp9CmZ1bmN0aW9uIHN0b2NrSWNvbihhLHgseSl7CiBpZihhLmlkeDwwKXtmaWxsKHgseSwxNiwxNiwnIzQwNTQ2NycpO2Muc2F2ZSgpO2MuZmlsbFN0eWxlPScjZmZmJztjLmZvbnQ9J2JvbGQgN3B4IEFyaWFsLCBOb3RvIFNhbnMgQ0pLIEtSLCBzYW5zLXNlcmlmJztjLmZpbGxUZXh0KFsuLi5hLm5dLnNsaWNlKDAsMikuam9pbignJykseCtveCsxLHkrOCwxNCk7Yy5yZXN0b3JlKCk7cmV0dXJufQogdGV4dHVyZSgnaWNvbnMnLGEuaWR4JTY0KjE2LChhLmlkeD4+NikqMTYsMTYsMTYseCx5KQp9CmZ1bmN0aW9uIGpvYk9mKGEpe3JldHVybiBhLnQ9PSdjcHUnP1thLmlkLGEudixhLnZdOm51bGx9CmZ1bmN0aW9uIGVzYyhzKXtyZXR1cm4gU3RyaW5nKHMpLnJlcGxhY2UoLyYvZywnJmFtcDsnKS5yZXBsYWNlKC88L2csJyZsdDsnKS5yZXBsYWNlKC8+L2csJyZndDsnKX0KZnVuY3Rpb24gZGVzY3JpcHRpb24oYSl7CiByZXR1cm4gJzxzdHJvbmc+Jytlc2MoYS5uKSsnPC9zdHJvbmc+PGJyPicrKGEudD09J2NwdSc/J+ygnOyekSDsnpTsl6zrn4knOifsoIDsnqXrn4knKSsnICcrZXNjKGEuZXhhY3QpKycgJytlc2MoYS51KSsoZ29hbChhKT8nPGJyPjxiPicrKGxvdyhhKT9mbXQoZ29hbChhKS1hLnYpKycg67aA7KGxJzon66qp7ZGcIOuLrOyEsScpKyc8L2I+JzonJykrJzxicj48c3BhbiBjbGFzcz1ibHVlPicrZXNjKGEubSkrJzwvc3Bhbj4nCn0KZnVuY3Rpb24gdG9nZ2xlKGEpe2Zhdj1mYXYuaW5jbHVkZXMoYS5pZCk/ZmF2LmZpbHRlcihpPT5pIT1hLmlkKTpbYS5pZCwuLi5mYXZdO3NhdmUoKTtjb25zdCBiZWZvcmU9cG9zO3JlZnJlc2goKTtzY3JvbGxSb3dzKGJlZm9yZSl9CmZ1bmN0aW9uIHNsb3QoYSx4LHkpewogaWYoIWEpe3pvbmUoeCx5LDE2LDE2LCcnKTtyZXR1cm59CiBzdG9ja0ljb24oYSx4LHkpCiBjb25zdCBqPWNwdSYmam9iT2YoYSkKIGlmKGxvdyhhKSlmaWxsKHgrMTMseSwzLDMsIiNmYzdjM2EiKTtpZihhLnQ9PSJmbHVpZCIpZmlsbCh4LHksMSw2LCIjYTJlYWZmIik7aWYoIWNwdSYmZmF2LmluY2x1ZGVzKGEuaWQpKXtmaWxsKHgseSwzLDEsJyNmZmVkN2QnKTtmaWxsKHgseSsxLDIsMSwnI2ZmZGI0MicpO2ZpbGwoeCx5KzIsMSwxLCcjZTdiMTNmJyl9CiBjb25zdCB2YWx1ZT1qP01hdGguZmxvb3IoalsyXSoobGl2ZT8wLjY6MSkpOmEudgogaWYoYS5waWM9PW51bGwpY291bnQoYSx2YWx1ZSx4LHkpCiB6b25lKHgseSwxNiwxNixkZXNjcmlwdGlvbihhKSwoKT0+ZGV0YWlsKGEpLCgpPT50b2dnbGUoYSkpCn0KZnVuY3Rpb24gZmlsdGVycygpewogY29uc3QgdGVybXM9cS52YWx1ZS50cmltKCkudG9Mb3dlckNhc2UoKS5zcGxpdCgvXHMrLykKIHJlc3VsdD1kYXRhLmZpbHRlcihhPT4oY3B1P2pvYk9mKGEpOmEudCE9ImNwdSImJighdHlwZXx8KHR5cGU9PTEpPT0oYS50IT0nZmx1aWQnKSkmJlt0cnVlLCEhYS5jcmFmdCxsb3coYSksZmF2LmluY2x1ZGVzKGEuaWQpXVt2aWV3XSkmJnRlcm1zLmV2ZXJ5KHc9PndbMF09PSdAJz9hLm0udG9Mb3dlckNhc2UoKS5pbmNsdWRlcyh3LnNsaWNlKDEpKTooYS5uKycgJythLmspLnRvTG93ZXJDYXNlKCkuaW5jbHVkZXModykpKQogaWYoc29ydClyZXN1bHQuc29ydCgoYSxiKT0+c29ydD09MT9iLnYtYS52OnNvcnQ9PTI/YS5uLmxvY2FsZUNvbXBhcmUoYi5uKTphLm0ubG9jYWxlQ29tcGFyZShiLm0pKQogaWYocmV2ZXJzZSlyZXN1bHQucmV2ZXJzZSgpCiBpZihwaW4mJiFjcHUpcmVzdWx0LnNvcnQoKGEsYik9Pk51bWJlcihmYXYuaW5jbHVkZXMoYi5pZCkpLU51bWJlcihmYXYuaW5jbHVkZXMoYS5pZCkpKQp9CmZ1bmN0aW9uIGxpbWl0KCl7cmV0dXJuIE1hdGgubWF4KDAsTWF0aC5jZWlsKHJlc3VsdC5sZW5ndGgvc3RyaWRlKCkpLXJvd3MpfQpmdW5jdGlvbiBwYWludCgpewogbWFya3M9W107Yy5zZXRUcmFuc2Zvcm0oc2NhbGUsMCwwLHNjYWxlLDAsMCk7Yy5pbWFnZVNtb290aGluZ0VuYWJsZWQ9ZmFsc2U7Yy5jbGVhclJlY3QoMCwwLFcsSCsxOCkKIGMudHJhbnNsYXRlKDAsMTgpCiBsZXQgYng9MjIrKGNvbHMtOSkqOQogZmlsbChieCwtMTgsMTUwLDEzLCcjMDkwOTA5Jyk7ZmlsbChieCsxLC0xOCwxNDgsMTIsJyM1NDU0NTQnKTtmaWxsKGJ4KzIsLTE4LDE0NiwxMCwnIzc0NzQ3NCcpCiB3b3JkKCdJdGVtIFN1YnNldHMnLGJ4KzQzLC0xNywxLCcjZGRkJyx0cnVlKQogem9uZShieCwtMTgsMTUwLDEzLCdJdGVtIFN1YnNldHMgwrcg7ZGc7IucIO2VreuqqScsc3Vic2V0cykKIAogbGV0IGFkZD0oY29scy05KSoxOCxib3R0b209MTYrcm93cyoxOAogZnVuY3Rpb24gc3RyaXAodixoLHkpe3RleHR1cmUoJ3Rlcm1pbmFsJywwLHYsMTcwLGgsMCx5KTtmb3IobGV0IGk9MDtpPGNvbHMtOTtpKyspdGV4dHVyZSgndGVybWluYWwnLDE1Mix2LDE4LGgsMTcwK2kqMTgseSk7dGV4dHVyZSgndGVybWluYWwnLDE3MCx2LDI1LGgsMTcwK2FkZCx5KX0KIGlmKGFkZCl7dGV4dHVyZSgndGVybWluYWwnLDAsMCwxNjEsMTgsMCwwKTtmb3IobGV0IGR4PTA7ZHg8YWRkO2R4Kz0xOCl0ZXh0dXJlKCd0ZXJtaW5hbCcsMTE0LDAsMTgsMTgsMTYxK2R4LDApO3RleHR1cmUoJ3Rlcm1pbmFsJywxNjEsMCwzNCwxOCwxNjErYWRkLDApfWVsc2Ugc3RyaXAoMCwxOCwwKTtmb3IobGV0IGo9MDtqPHJvd3M7aisrKXN0cmlwKDE4LDE4LDE4K2oqMTgpCiBzdHJpcCg3MCw1LGJvdHRvbSkKIGMuc2F2ZSgpO2MudHJhbnNsYXRlKDAsSCk7Yy5zY2FsZSgxLC0xKTtzdHJpcCgwLDMsMCk7Yy5yZXN0b3JlKCkKIHdvcmQoY3B1PydDcmFmdGluZyc6J1Rlcm1pbmFsJyw4LDYsMSwnIzQwNDA0MCcpCiBsZXQgc29ydE5hbWVzPVsn6riw67O4Jywn7IiY65+JJywn7J2066aEJywn66qo65OcJ10sdmlld05hbWVzPVsn7KCE7LK0Jywn7KCc7J6RIOqwgOuKpScsJ+uqqe2RnCDrr7jri6wnLCfsppDqsqjssL7quLAnXQogZnVuY3Rpb24gdG9vbChpLGxhYmVsLGZuLGNoYW5nZWQ9ZmFsc2UpewogIGxldCB4PWk8Nj8tMTg6LTM2LHk9OCtpJTYqMjAKICB0ZXh0dXJlKCdyZWYnLGkqNDgsMzM2LDQ4LDQ4LHgseSkKICBpZihjaGFuZ2VkKXtmaWxsKHgrMSx5KzE0LDE0LDEsJyNhOGY1YTgnKX0KICB6b25lKHgseSwxNiwxNixsYWJlbCxmbiwoKT0+Zm4oLTEpKQogfQogdG9vbCgwLCfsoJXroKwg6riw7KSAIMK3ICcrc29ydE5hbWVzW3NvcnRdLChkPTEpPT57c29ydD0oc29ydCtkKzQpJTQ7cmVmcmVzaCgpfSxzb3J0IT0xKQogdG9vbCgxLCftkZzsi5wg7ZWt66qpIMK3ICcrdmlld05hbWVzW3ZpZXddLChkPTEpPT57dmlldz0odmlldytkKzQpJTQ7Y3B1PWZhbHNlO3JlZnJlc2goKX0sdmlldyE9MCkKIHRvb2woMiwn7KCV66CsIOuwqe2WpSDCtyAnKyhyZXZlcnNlPyfsmKTrpoTssKjsiJwnOifrgrTrprzssKjsiJwnKSwoKT0+e3JldmVyc2U9IXJldmVyc2U7cmVmcmVzaCgpfSkKIGlmKHJldmVyc2Upe3Nwcml0ZSgyNTUsLTE4LDQ4KTtzcHJpdGUoNDksLTE4LDQ4KX0KIHRvb2woMywn6rKA7IOJIOuqqOuTnCDCtyAnKyhhdXRvPyfsnpDrj5kg7J6F66ClJzon7KeB7KCRIOyEoO2DnScpLCgpPT57YXV0bz0hYXV0bztyZWZyZXNoKCl9LGF1dG8pCiB0b29sKDQsJ+qygOyDieyWtCDquLDslrUgwrcgJysoa2VlcD8n7LysJzon64GUJyksKCk9PntrZWVwPSFrZWVwO3JlbWVtYmVyKCk7cmVmcmVzaCgpfSwha2VlcCkKIHRvb2woNSwn7YSw66+464SQIO2BrOq4sCDCtyAnK1snVGFsbCcsJ1NtYWxsJywnRnVsbCddW3N0eWxlXSwoZD0xKT0+e3N0eWxlPShzdHlsZStkKzMpJTM7cmVzaXplKCl9LHN0eWxlIT0wKQogdG9vbCg2LCfslYTsnbTthZwg7ZWE7YSwJywoKT0+e3R5cGU9dHlwZT09MT8wOjE7Y3B1PWZhbHNlO3JlZnJlc2goKX0sdHlwZT09MSkKIHRvb2woNywn7Jyg7LK0IO2VhO2EsCcsKCk9Pnt0eXBlPXR5cGU9PTI/MDoyO2NwdT1mYWxzZTtyZWZyZXNoKCl9LHR5cGU9PTIpCiB0b29sKDgsJ+ymkOqyqOywvuq4sCDrqLzsoIAg7ZGc7IucIMK3ICcrKHBpbj8n7LysJzon64GUJyksKCk9PntwaW49IXBpbjtjcHU9ZmFsc2U7cmVmcmVzaCgpfSxwaW4pCiB0ZXh0dXJlKCdyZWYnLDE0NCwzOTYsNzUsNTQsMTcwK2FkZCwtNCkKIHpvbmUoMTcwK2FkZCwtNCwyNCwxOSxjcHU/J+2EsOuvuOuEkOuhnCDrj4zslYTqsIDquLAnOifsoJzsnpEg7ZiE7ZmpJywoKT0+e2NwdT0hY3B1O3EudmFsdWU9Jyc7cmVmcmVzaCgpfSkKIGlmKGxpc3Qpe2ZvcihsZXQgaT0wO2k8cm93cztpKyspbGluZShyZXN1bHRbaStwb3NdLGkpfWVsc2UgZm9yKGxldCBpPTA7aTxyb3dzKmNvbHM7aSsrKXNsb3QocmVzdWx0W2krcG9zKmNvbHNdLDkraSVjb2xzKjE4LDE4K01hdGguZmxvb3IoaS9jb2xzKSoxOCkKIGxldCB4PTE3NSthZGQseT0xOCtNYXRoLnJvdW5kKChyb3dzKjE4LTE3KSpwb3MvKGxpbWl0KCl8fDEpKQogdGV4dHVyZSgncmVmJywyMzAsMjg4LDM2LDQ1LHgseSkKIGJ1dHRvbnMuZm9yRWFjaCgoYixpKT0+e2xldCBvbj1pPT01P2xpc3Q6Y3B1P2k9PTQ6dmlldz9pPT0zJiZ2aWV3PT0zOmk9PXR5cGU7Yi5zdHlsZS5iYWNrZ3JvdW5kPW9uPycjMzM2ODgwJzonIzMwMzQzYSc7Yi5zZXRBdHRyaWJ1dGUoJ2FyaWEtcHJlc3NlZCcsU3RyaW5nKG9uKSk7aWYoaT09NSliLnRleHRDb250ZW50PWxpc3Q/J+qyqeyekCDrs7TquLAnOifrqqnroZ0g67O06riwJ30pCiAkKCdtb2RlJykudGV4dENvbnRlbnQ9YnVuZGxlLmxhYmVsCiAgJCgnbGFiZWxzJykudGV4dENvbnRlbnQ9KGNwdT8n7KCc7J6RIOyelOyXrOufiSc6KHZpZXc/dmlld05hbWVzW3ZpZXddOlsn7KCE7LK0Jywn7JWE7J207YWcJywn7Jyg7LK0J11bdHlwZV0pKSsnICcrcmVzdWx0Lmxlbmd0aCsn7KKF44CAwrfjgIAnKyhyZXN1bHQubGVuZ3RoPyhtYXRjaE1lZGlhKCcocG9pbnRlcjpjb2Fyc2UpJykubWF0Y2hlcz8n7Iqs66GvIO2EsOy5mOuhnCDsg4HshLgg67O06riwJzon7Jqw7YG066at7Jy866GcIO2VgCDsp4DsoJXjgIDCt+OAgC8g6rKA7IOJJyk6J0VzY+uhnCDstIjquLDtmZQnKQp9CmZ1bmN0aW9uIHJlZnJlc2goKXtwb3M9MDtob3Zlcj1udWxsO3RpcC5pbm5lckhUTUw9Jyc7ZmlsdGVycygpO3BhaW50KCl9CmZ1bmN0aW9uIHJlc2l6ZSgpewogbGV0IGF2YWlsYWJsZT1pbm5lcldpZHRoLTEwLHZlcnRpY2FsPU1hdGgubWF4KDIwNSxpbm5lckhlaWdodC0xMTIpCiBsZXQgYmFzZT1NYXRoLm1heCgxLE1hdGgubWluKDQsTWF0aC5mbG9vcihhdmFpbGFibGUvMjM1KSxNYXRoLmZsb29yKHZlcnRpY2FsLzE5MykpKQogaWYoYXZhaWxhYmxlPDYyMCliYXNlPU1hdGgubWluKDIsYXZhaWxhYmxlLzIzNSkKIGNvbHM9c3R5bGU9PTI/TWF0aC5taW4oMTgsTWF0aC5tYXgoMTAsOStNYXRoLmZsb29yKChhdmFpbGFibGUvYmFzZS0yMzUpLzE4KSkpOjkKIHJvd3M9c3R5bGU9PTE/NzpzdHlsZT09MD8xMTpNYXRoLm1pbigxNCxNYXRoLm1heCg3LE1hdGguZmxvb3IoKHZlcnRpY2FsL2Jhc2UtNDIpLzE4KSkpCiBIPTI0K3Jvd3MqMTg7Vz0yMzUrKGNvbHMtOSkqMTgKIGxldCByYXRpbz1NYXRoLm1pbihhdmFpbGFibGUvVyx2ZXJ0aWNhbC8oSCsxOCksNCkKIGlmKHJhdGlvPj0zKXJhdGlvPU1hdGguZmxvb3IocmF0aW8pCiBzY2FsZT1NYXRoLm1heCgzLE1hdGgubWluKDcsTWF0aC5jZWlsKHJhdGlvKih3aW5kb3cuZGV2aWNlUGl4ZWxSYXRpb3x8MSkpKSkKICBjdi53aWR0aD1XKnNjYWxlO2N2LmhlaWdodD0oSCsxOCkqc2NhbGU7Ym94LnN0eWxlLndpZHRoPVcqcmF0aW8rJ3B4Jztib3guc3R5bGUuaGVpZ2h0PShIKzE4KSpyYXRpbysncHgnCiBPYmplY3QuYXNzaWduKHEuc3R5bGUse2xlZnQ6KG94KzgzKSpyYXRpbysncHgnLHRvcDoyMypyYXRpbysncHgnLHdpZHRoOig4NCsoY29scy05KSoxOCkqcmF0aW8rJ3B4JyxoZWlnaHQ6MTAqcmF0aW8rJ3B4Jyxmb250U2l6ZTpNYXRoLm1heCgxNCw3KnJhdGlvKSsncHgnfSkKIHJlZnJlc2goKQp9CmZ1bmN0aW9uIHN1YnNldHMoKXsKICQoJ2luZm8nKS5pbm5lckhUTUw9JzxzdHJvbmc+SXRlbSBTdWJzZXRzPC9zdHJvbmc+PHA+7ZGc7Iuc7ZWgIO2VreuqqeydhCDshKDtg53tlZjshLjsmpQuPC9wPicrWyfsoITssrQnLCfslYTsnbTthZwnLCfsnKDssrQnLCfsppDqsqjssL7quLAnLCfrqqntkZwg66+464usJywn7KCc7J6RIOqwgOuKpSddLm1hcCgodCxpKT0+JzxidXR0b24gZGF0YS1maWx0ZXI9IicraSsnIj4nK3QrJzwvYnV0dG9uPicpLmpvaW4oJycpCiAkKCdpbmZvJykucXVlcnlTZWxlY3RvckFsbCgnW2RhdGEtZmlsdGVyXScpLmZvckVhY2goYj0+Yi5vbmNsaWNrPSgpPT57bGV0IGk9K2IuZGF0YXNldC5maWx0ZXI7cG9wLmNsb3NlKCk7dmlldz1bMCwwLDAsMywyLDFdW2ldO3R5cGU9aTwzP2k6MDtjcHU9ZmFsc2U7cS52YWx1ZT0nJztyZWZyZXNoKCl9KQogcG9wLnNob3dNb2RhbCgpCn0KZnVuY3Rpb24gZGV0YWlsKGEpewogJCgnaW5mbycpLmlubmVySFRNTD0nPGNhbnZhcyBpZD1sYXJnZSB3aWR0aD04MCBoZWlnaHQ9ODAgc3R5bGU9ImZsb2F0OmxlZnQ7bWFyZ2luOjAgMTJweCA4cHggMDtiYWNrZ3JvdW5kOiM1NTUiPjwvY2FudmFzPicrZGVzY3JpcHRpb24oYSkrJzxicj48YnV0dG9uIGlkPXN0YXI+JysoZmF2LmluY2x1ZGVzKGEuaWQpPyfimIUg7ZWAIO2VtOygnCc6J+KYhiDtlYAg7KeA7KCVJykrJzwvYnV0dG9uPicrKCc8Zm9ybSBpZD1lZGl0Pjxicj7rqqntkZwgPGlucHV0IHR5cGU9bnVtYmVyIG1pbj0wIG1heD05OTk5OTk5OTk5OTk5IHJlcXVpcmVkIGlkPXRhcmdldCB2YWx1ZT0iJytOdW1iZXIoZ29hbChhKSkrJyI+ICcrZXNjKGEudSkrJyA8YnV0dG9uPuyggOyepTwvYnV0dG9uPjwvZm9ybT4nKQogaWYoYS5pZHg+PTApe2NvbnN0IGc9JCgnbGFyZ2UnKS5nZXRDb250ZXh0KCcyZCcpO2cuaW1hZ2VTbW9vdGhpbmdFbmFibGVkPWZhbHNlO2cuZHJhd0ltYWdlKHRleC5pY29ucyxhLmlkeCU2NCoxNiwoYS5pZHg+PjYpKjE2LDE2LDE2LDAsMCw4MCw4MCl9CiAkKCdzdGFyJykub25jbGljaz0oKT0+e3RvZ2dsZShhKTtwb3AuY2xvc2UoKX0KICQoJ2VkaXQnKS5vbnN1Ym1pdD1lPT57ZS5wcmV2ZW50RGVmYXVsdCgpO2dvYWxzW2EuaWRdPSskKCd0YXJnZXQnKS52YWx1ZTtzYXZlKCk7cG9wLmNsb3NlKCk7cmVmcmVzaCgpfQogcG9wLnNob3dNb2RhbCgpCn0KZnVuY3Rpb24gbG9jYWxTdG9yYWdlU2FmZSgpe3RyeXtyZXR1cm4gbG9jYWxTdG9yYWdlLm1lU2VhcmNofHwnJ31jYXRjaHtyZXR1cm4gJyd9fQpmdW5jdGlvbiByZW1lbWJlcigpe2lmKGNhcHR1cmUpcmV0dXJuO3RyeXtsb2NhbFN0b3JhZ2UubWVTZWFyY2g9a2VlcD9xLnZhbHVlOicnO2xvY2FsU3RvcmFnZS5rZWVwTUU9a2VlcD8nMSc6JzAnfWNhdGNoe319CnRyeXtrZWVwPWxvY2FsU3RvcmFnZS5rZWVwTUUhPScwJ31jYXRjaHt9CmZ1bmN0aW9uIHJlc2V0KCl7dHlwZT0wO3ZpZXc9MDtjcHU9ZmFsc2U7cS52YWx1ZT0nJztyZW1lbWJlcigpO3JlZnJlc2goKX0KcS5vbmlucHV0PSgpPT57cmVtZW1iZXIoKTtyZWZyZXNoKCl9O3Eub25jb250ZXh0bWVudT1lPT57ZS5wcmV2ZW50RGVmYXVsdCgpO3EudmFsdWU9Jyc7cmVtZW1iZXIoKTtyZWZyZXNoKCl9CmRvY3VtZW50Lm9ua2V5ZG93bj1lPT57aWYocG9wLm9wZW4pcmV0dXJuO2lmKGUua2V5PT0nRXNjYXBlJyl7cmVzZXQoKTtxLmJsdXIoKTtyZXR1cm59aWYoZS5rZXk9PSdFbnRlcicpe3EuYmx1cigpO3JldHVybn1pZihkb2N1bWVudC5hY3RpdmVFbGVtZW50PT1xKXJldHVybjtpZihlLmtleT09Jy8nKXtlLnByZXZlbnREZWZhdWx0KCk7cS5mb2N1cygpfWVsc2UgaWYoYXV0byYmIWUuY3RybEtleSYmIWUubWV0YUtleSYmIWUuYWx0S2V5JiYoZS5rZXkubGVuZ3RoPT0xfHxlLmtleT09J1Byb2Nlc3MnKSlxLmZvY3VzKCkKaWYoWydQYWdlVXAnLCdQYWdlRG93biddLmluY2x1ZGVzKGUua2V5KSl7ZS5wcmV2ZW50RGVmYXVsdCgpO3Njcm9sbFJvd3MoZS5rZXk9PSdQYWdlVXAnPy1yb3dzOnJvd3MpfX0KZnVuY3Rpb24gY29vcmRzKGUpe2xldCBiPWN2LmdldEJvdW5kaW5nQ2xpZW50UmVjdCgpO3JldHVybiBbKGUuY2xpZW50WC1iLmxlZnQpKlcvYi53aWR0aC1veCwoZS5jbGllbnRZLWIudG9wKSooSCsxOCkvYi5oZWlnaHQtMThdfQpmdW5jdGlvbiBtYXRjaCh4LHkpe3JldHVybiBtYXJrcy5maW5kKGI9Png+PWIueCYmeDxiLngrYi53JiZ5Pj1iLnkmJnk8Yi55K2IuaCl9CmZ1bmN0aW9uIHNjcm9sbFJvd3Mobil7cG9zPU1hdGgubWF4KDAsTWF0aC5taW4obGltaXQoKSxwb3MrbikpO2hvdmVyPW51bGw7dGlwLmlubmVySFRNTD0nJztwYWludCgpfQpmdW5jdGlvbiBzbGlkZSh5KXtzY3JvbGxSb3dzKE1hdGgucm91bmQoKHktMjUpLyhyb3dzKjE4LTE3KSpsaW1pdCgpKS1wb3MpfQpsZXQgZHJhZz1mYWxzZSxkb3duPW51bGwsc2xpZD1mYWxzZQpjdi5vbnBvaW50ZXJkb3duPWU9PntpZihlLmJ1dHRvbilyZXR1cm47bGV0IFt4LHldPWNvb3JkcyhlKTtjdi5zZXRQb2ludGVyQ2FwdHVyZShlLnBvaW50ZXJJZCk7ZHJhZz14Pj0xNzMrMTgqKGNvbHMtOSkmJng8MTkwKzE4Kihjb2xzLTkpJiZ5PjE1JiZ5PDE4KzE4KnJvd3M7c2xpZD1mYWxzZTtkb3duPVt4LHldO2lmKGRyYWcpc2xpZGUoeSl9CmN2Lm9ucG9pbnRlcm1vdmU9ZT0+e2xldCBbeCx5XT1jb29yZHMoZSkKIGlmKGRyYWcpe3NsaWRlKHkpO3JldHVybn0KIGlmKGUucG9pbnRlclR5cGU9PSd0b3VjaCcpe2lmKGRvd24mJk1hdGguYWJzKHktZG93blsxXSk+MTApe3Njcm9sbFJvd3MoTWF0aC5zaWduKGRvd25bMV0teSkpO3NsaWQ9dHJ1ZTtkb3duPVt4LHldfXJldHVybn0KIGxldCBiPW1hdGNoKHgseSkKIGlmKGhvdmVyPy54IT1iPy54fHxob3Zlcj8ueSE9Yj8ueSl7aG92ZXI9YjtwYWludCgpfQogY3Yuc3R5bGUuY3Vyc29yPWI/LmZuPydwb2ludGVyJzonZGVmYXVsdCcKIHRpcC5pbm5lckhUTUw9Yj8ubGFiZWx8fCcnCiB0aXAuc3R5bGUubGVmdD1NYXRoLm1heCg1LGUuY2xpZW50WCsxNit0aXAub2Zmc2V0V2lkdGg+aW5uZXJXaWR0aD9lLmNsaWVudFgtMTgtdGlwLm9mZnNldFdpZHRoOmUuY2xpZW50WCsxNikrJ3B4JwogdGlwLnN0eWxlLnRvcD1NYXRoLm1pbihpbm5lckhlaWdodC10aXAub2Zmc2V0SGVpZ2h0LTYsTWF0aC5tYXgoNSxlLmNsaWVudFktMTgpKSsncHgnfQpjdi5vbnBvaW50ZXJ1cD1lPT57aWYoIWRyYWcmJiFzbGlkJiZkb3duJiZlLmJ1dHRvbj09PTApe2xldCBiPW1hdGNoKC4uLmNvb3JkcyhlKSk7aWYoYj8uZm4mJmI9PW1hdGNoKC4uLmRvd24pKXtiLmZuKCk7aWYoZS5wb2ludGVyVHlwZT09J3RvdWNoJyYmIXBvcC5vcGVuJiZiLng8MCkkKCdsYWJlbHMnKS50ZXh0Q29udGVudD1tYXRjaCguLi5jb29yZHMoZSkpPy5sYWJlbC5yZXBsYWNlKC88W14+XSo+L2csJyAnKXx8Jyd9fXRpcC5pbm5lckhUTUw9Jyc7ZHJhZz1mYWxzZTtkb3duPW51bGx9CmN2Lm9ucG9pbnRlcmNhbmNlbD0oKT0+e2RyYWc9ZmFsc2U7ZG93bj1udWxsfQpjdi5vbnBvaW50ZXJsZWF2ZT0oKT0+e3RpcC5pbm5lckhUTUw9Jyc7aG92ZXI9bnVsbDtwYWludCgpfQpjdi5vbmNvbnRleHRtZW51PWU9PntlLnByZXZlbnREZWZhdWx0KCk7bGV0IGI9bWF0Y2goLi4uY29vcmRzKGUpKTtpZihiPy5hbHQpYi5hbHQoKX0KY3Yub253aGVlbD1lPT57ZS5wcmV2ZW50RGVmYXVsdCgpO3Njcm9sbFJvd3MoTWF0aC5zaWduKGUuZGVsdGFZKSl9OyQoJ2Nsb3NlJykub25jbGljaz0oKT0+cG9wLmNsb3NlKCkKJCgnaGVscCcpLm9uY2xpY2s9KCk9PnskKCdpbmZvJykuaW5uZXJIVE1MPSc8Yj5NRSBUZXJtaW5hbDwvYj48cD5QQ+yXkOyEnCDsoIDsnqXtlZwg7Iuc7KCQ7J2YIOyerOqzoOyeheuLiOuLpC4g7Iqs66Gv7J2EIOuIjOufrCDsg4HshLgg67O06riwLCDsnITslYTrnpjroZwg67CA7Ja0IOyKpO2BrOuhpCwg66ed7LmY66GcIOygnOyekSDtmITtmansnYQg67O8IOyImCDsnojsirXri4jri6QuIOuqqOuwlOydvOyXkOyEnCDrs4Dqsr3tlZwg66qp7ZGc7JmAIO2VgOydgCDtmZTrqbTsnYQg64ur7Jy866m0IOy0iOq4sO2ZlOuQqeuLiOuLpC48L3A+PHNtYWxsPkFFMiDtmZTrqbQg67CPIOuyhO2KvCDthY3siqTsspggwrcgQWxnb3JpdGhtWDIsIEFwcGxpZWQgRW5lcmdpc3RpY3MgMiDrsI8gR1ROSCDquLDsl6zsnpAgwrcgPGEgaHJlZj0iaHR0cHM6Ly9naXRodWIuY29tL0dUTmV3SG9yaXpvbnMvQXBwbGllZC1FbmVyZ2lzdGljcy0yLVVub2ZmaWNpYWwvdHJlZS9ydjMtYmV0YS0xMTA0LUdUTkgvc3JjL21haW4vcmVzb3VyY2VzL2Fzc2V0cy9hcHBsaWVkZW5lcmdpc3RpY3MyL3RleHR1cmVzL2d1aXMiIHRhcmdldD0iX2JsYW5rIiByZWw9Im5vb3BlbmVyIj7sm5Drs7g8L2E+IMK3IDxhIGhyZWY9Imh0dHBzOi8vY3JlYXRpdmVjb21tb25zLm9yZy9saWNlbnNlcy9ieS1uYy1zYS8zLjAvIiB0YXJnZXQ9Il9ibGFuayIgcmVsPSJub29wZW5lciI+Q0MgQlktTkMtU0EgMy4wPC9hPiAo67Cw7LmYIOuwjyDtgazquLAg7KGw7KCVLCDrj5nsnbwg7KGw6rG0KS4g7JWE7J207YWc7J2AIEdUTkggMi45LjIg6rCBIOuqqOuTnCDsoJzsnpHsnpAg67CPIEdUTkgtQUUyLURpc2NvcmQg7JWE7J207L2YIOyekOujjC4g6rCc7J247JqpIO2ZlOuptCDsi5zslYguPC9zbWFsbD4nO3BvcC5zaG93TW9kYWwoKX0KY29uc3QgYWN0aW9ucz1bJ+yghOyytCcsJ+yVhOydtO2FnCcsJ+ycoOyytCcsJ+KYhScsJ0NQVScsJ+uqqeuhnSDrs7TquLAnXQpsZXQgYnV0dG9ucz1bXQpmdW5jdGlvbiB0b29sYmFyKCl7CiBpZighZG9jdW1lbnQuY3JlYXRlRWxlbWVudClyZXR1cm4KIGNvbnN0IG5hdj1kb2N1bWVudC5jcmVhdGVFbGVtZW50KCduYXYnKQogbmF2LnN0eWxlLmNzc1RleHQ9J2Rpc3BsYXk6ZmxleDtnYXA6NHB4O21heC13aWR0aDoxMDAlO21hcmdpbjowIGF1dG8gOHB4O3BhZGRpbmc6MCA1cHgnCiBib3guYmVmb3JlKG5hdikKIGJ1dHRvbnM9YWN0aW9ucy5tYXAoKHMsaSk9PnsKICBjb25zdCBiPWRvY3VtZW50LmNyZWF0ZUVsZW1lbnQoJ2J1dHRvbicpCiAgYi50eXBlPSdidXR0b24nO2IudGV4dENvbnRlbnQ9cztiLnN0eWxlLmNzc1RleHQ9J2ZvbnQ6NjAwIDEzcHggc3lzdGVtLXVpO3BhZGRpbmc6N3B4IGNsYW1wKDVweCwxLjd2dywxM3B4KTtib3JkZXI6MXB4IHNvbGlkICM2MTY4NzM7d2hpdGUtc3BhY2U6bm93cmFwO2NvbG9yOndoaXRlJwogIGlmKGk9PT0zKWIudGl0bGU9J+ymkOqyqOywvuq4sCcKICBiLm9uY2xpY2s9KCk9PnsKICAgaWYoaT09PTUpe2NvbnN0IGF0PXBvcypzdHJpZGUoKTtsaXN0PSFsaXN0O3JlZnJlc2goKTtzY3JvbGxSb3dzKE1hdGguZmxvb3IoYXQvc3RyaWRlKCkpKTtyZXR1cm59CiAgIGNwdT1pPT09NDt0eXBlPWk8Mz9pOjA7dmlldz1pPT09Mz8zOjA7cmVmcmVzaCgpCiAgfQogIG5hdi5hcHBlbmQoYik7cmV0dXJuIGIKIH0pCiBxLnBsYWNlaG9sZGVyPSfqsoDsg4kgIC8nO3Euc3R5bGUuYmFja2dyb3VuZENvbG9yPScjMzQzYTQwJwp9CmFzeW5jIGZ1bmN0aW9uIHN0YXJ0KCl7Zm9yKGxldCBuIG9mIE9iamVjdC5rZXlzKGFzc2V0cykpe2xldCBpPW5ldyBJbWFnZTtpLnNyYz0nZGF0YTppbWFnZS9wbmc7YmFzZTY0LCcrYXNzZXRzW25dO2F3YWl0IGkuZGVjb2RlKCk7dGV4W25dPWl9dG9vbGJhcigpO3dpbmRvdy5vbnJlc2l6ZT1yZXNpemU7cmVzaXplKCl9CnJldHVybiBzdGFydCgpCn0KY29uc3QgdmVyc2lvbj0nMC4zLjAnLGJhc2U9J2h0dHBzOi8vcmF3LmdpdGh1YnVzZXJjb250ZW50LmNvbS95b3VyaGU1L0dUTkgtQUUyLURpc2NvcmQvJwpjb25zdCBiYWRnZT1kb2N1bWVudC5nZXRFbGVtZW50QnlJZCgnYnVpbGQnKQphc3luYyBmdW5jdGlvbiBsYXRlc3Qoc2lnbmFsKXsKIGFzeW5jIGZ1bmN0aW9uIHJlYWQobmFtZSxsaW1pdCxicmFuY2g9J3Rlcm1pbmFsLXN0YWJsZScpewogIGNvbnN0IHI9YXdhaXQgZmV0Y2goYmFzZSticmFuY2grJy90ZXJtaW5hbC8nK25hbWUse3NpZ25hbCxjYWNoZTonbm8tc3RvcmUnLGNyZWRlbnRpYWxzOidvbWl0JyxyZWZlcnJlclBvbGljeTonbm8tcmVmZXJyZXInLHJlZGlyZWN0OidlcnJvcid9KQogIGlmKCFyLm9rfHwrci5oZWFkZXJzLmdldCgnY29udGVudC1sZW5ndGgnKT5saW1pdCl0aHJvdyBFcnJvcigpCiAgY29uc3Qgc3RyZWFtPXIuYm9keS5nZXRSZWFkZXIoKSxvdXQ9bmV3IFVpbnQ4QXJyYXkobGltaXQpCiAgbGV0IHVzZWQ9MAogIGZvcig7Oyl7bGV0IHtkb25lLHZhbHVlfT1hd2FpdCBzdHJlYW0ucmVhZCgpO2lmKGRvbmUpYnJlYWsKICAgaWYodXNlZCt2YWx1ZS5sZW5ndGg+bGltaXQpe2F3YWl0IHN0cmVhbS5jYW5jZWwoKTt0aHJvdyBFcnJvcigpfQogICBvdXQuc2V0KHZhbHVlLHVzZWQpO3VzZWQrPXZhbHVlLmxlbmd0aAogIH0KICByZXR1cm4gb3V0LnN1YmFycmF5KDAsdXNlZCkKIH0KIGNvbnN0IHR4dD1uZXcgVGV4dERlY29kZXIoJ3V0Zi04Jyx7ZmF0YWw6dHJ1ZX0pCiBjb25zdCBtYW5pZmVzdD10eHQuZGVjb2RlKGF3YWl0IHJlYWQoJ3N0YWJsZS50eHQnLDI1NikpLnRyaW0oKQogY29uc3QgbT0vXk1FMSAoXGR7MSw2fVwuXGR7MSw2fVwuXGR7MSw2fSkgW2EtZjAtOV17NjR9IChbYS1mMC05XXs2NH0pJC8uZXhlYyhtYW5pZmVzdCkKIGlmKCFtKXRocm93IEVycm9yKCkKIGxldCBkaWZmPW1bMV0uc3BsaXQoJy4nKS5tYXAoKG4saSk9Pk51bWJlcihuKS1OdW1iZXIodmVyc2lvbi5zcGxpdCgnLicpW2ldKSkuZmluZCh4PT54KQogaWYoIShkaWZmPjApKXJldHVybiB7cnVuOmJ1aWx0aW4sdjp2ZXJzaW9ufQogaWYodHh0LmRlY29kZShhd2FpdCByZWFkKCdzdGFibGUudHh0JywyNTYsJ3Rlcm1pbmFsLXZlcmlmaWVkJykpLnRyaW0oKSE9PW1hbmlmZXN0KXRocm93IEVycm9yKCkKIGNvbnN0IGJ5dGVzPWF3YWl0IHJlYWQoJ21vYmlsZS5qcz92PScrbVsyXSw1MjQyODgpCiBpZihBcnJheS5mcm9tKG5ldyBVaW50OEFycmF5KGF3YWl0IGNyeXB0by5zdWJ0bGUuZGlnZXN0KCdTSEEtMjU2JyxieXRlcykpLHg9PngudG9TdHJpbmcoMTYpLnBhZFN0YXJ0KDIsJzAnKSkuam9pbignJykhPT1tWzJdfHxzaWduYWwuYWJvcnRlZCl0aHJvdyBFcnJvcigpCiBjb25zdCB1cmw9VVJMLmNyZWF0ZU9iamVjdFVSTChuZXcgQmxvYihbJ2V4cG9ydCBkZWZhdWx0IGZ1bmN0aW9uKGJ1bmRsZSxhc3NldHMpe1xuJyx0eHQuZGVjb2RlKGJ5dGVzKSwnXG59J10se3R5cGU6J3RleHQvamF2YXNjcmlwdCd9KSkKIHRyeXtyZXR1cm4ge3J1bjooYXdhaXQgaW1wb3J0KHVybCkpLmRlZmF1bHQsdjptWzFdfX1maW5hbGx5e1VSTC5yZXZva2VPYmplY3RVUkwodXJsKX0KfQphc3luYyBmdW5jdGlvbiBib290KCl7CiBsZXQgYXBwCiB0cnl7CiAgY29uc3QgYWM9bmV3IEFib3J0Q29udHJvbGxlcigpLHRpbWVyPXNldFRpbWVvdXQoKCk9PmFjLmFib3J0KCksMzUwMCkKICB0cnl7YXBwPWF3YWl0IGxhdGVzdChhYy5zaWduYWwpfWZpbmFsbHl7Y2xlYXJUaW1lb3V0KHRpbWVyKX0KIH1jYXRjaHt9CiBpZihhcHApdHJ5e2F3YWl0IGFwcC5ydW4oYnVuZGxlLGFzc2V0cyk7YmFkZ2UudGV4dENvbnRlbnQ9J3YnK2FwcC52O3JldHVybn1jYXRjaHt9CiBiYWRnZS50ZXh0Q29udGVudD0ndicrdmVyc2lvbisnIMK3IOuCtOyepScKIGF3YWl0IGJ1aWx0aW4oYnVuZGxlLGFzc2V0cykKfQpib290KCkKPC9zY3JpcHQ+PC9odG1sPg=="));
 }
}
