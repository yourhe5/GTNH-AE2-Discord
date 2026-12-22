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
 public const string Current="0.3.2";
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
   string dir=Path.Combine(local,"resources-032");
   if(stream==null){
    if(File.Exists(Path.Combine(dir,"complete"))&&File.Exists(Path.Combine(dir,"assets","frame.png")))return dir;
    if(File.Exists(Path.Combine(app,"assets","frame.png")))return app;
    throw new FileNotFoundException("자동 업데이트용 파일만 있습니다. 0.3.2 단독 실행판을 사용하세요.");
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
   if(!File.Exists(mark))File.WriteAllText(mark,"0.3.2");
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
   if(OwnedForms.Length!=0||!Enabled||reading){if(manual)MainError("창을 닫고 잠시 후 다시 확인하세요.");return;}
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
 readonly TextBox query=new TextBox{BorderStyle=BorderStyle.None,BackColor=Color.FromArgb(56,61,67),ForeColor=Color.White,MaxLength=120};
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
 public Terminal(){
  Directory.CreateDirectory(local);
  frame=Picture("frame.png");bar=Picture("thumb.png");LoadIndex();
  Text="GTNH ME Terminal   ·   0.3.2";try{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch(ArgumentException){}
  DoubleBuffered=true;KeyPreview=true;BackColor=Color.FromArgb(26,27,30);Font=new Font("Malgun Gothic",9);StartPosition=FormStartPosition.CenterScreen;
  MinimumSize=new Size(590,615);AutoScaleMode=AutoScaleMode.None;var area=Screen.PrimaryScreen.WorkingArea;ClientSize=new Size(Math.Min(950,area.Width-18),Math.Min(1035,area.Height-48));
  listMode=File.Exists(Path.Combine(local,"list.mode"));
  Btn(layout,listMode?"격자 보기":"목록 보기",()=>{
   int first=row*Columns;listMode=!listMode;layout.Text=listMode?"격자 보기":"목록 보기";ScrollTo(first/Columns);hover=-1;
   try{var f=Path.Combine(local,"list.mode");if(listMode)Stock.Write(f,new byte[0]);else File.Delete(f);}catch{}
  });
  Btn(update,"업데이트",async()=>await CheckUpdate(true));Btn(phone,"폰용 저장",Export);Controls.Add(query);Controls.Add(status);Btn(connect,"재고 연결",Connect);Btn(sample,"예시 창고",Swap);Btn(files,"OC 파일",()=>Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"\""+Path.Combine(content,"OC")+"\""));Btn(help,"사용법",()=>Process.Start(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+Path.Combine(content,"README.txt")+"\""));
  SendMessage(query.Handle,0x1501,IntPtr.Zero,"검색  /");
  layout.BackColor=Color.FromArgb(43,87,105);connect.BackColor=Color.FromArgb(49,80,70);
  query.TextChanged+=(s,e)=>{Filter();if(remember)SaveSearch();};
  query.ContextMenuStrip=new ContextMenuStrip();query.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Right)query.Clear();};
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
  double room=Math.Min((ClientSize.Width-12)/705.0,(ClientSize.Height-83)/720.0);
  z=Math.Min(room,zoom==0?1.333333:zoom==1?1:2);
  left=(ClientSize.Width-(int)(705*z))/2;top=Math.Max(3,(ClientSize.Height-76-(int)(720*z))/2);
  query.SetBounds(left+(int)(363*z),top+(int)(70*z),(int)(254*z),(int)(26*z));
  float font=(float)Math.Max(10,21*z);if(Math.Abs(query.Font.SizeInPoints*96/72-font)>0.5)query.Font=new Font("Consolas",font,GraphicsUnit.Pixel);
  int y=top+(int)(720*z)+7;
  var bs=new[]{layout,connect,sample,files,phone,help,update};int w=Math.Min(118,(ClientSize.Width-18)/7);
  for(int i=0;i<7;i++)bs[i].SetBounds((ClientSize.Width-7*w)/2+w*i,y,w-4,30);
  status.SetBounds(4,y+32,ClientSize.Width-8,27);Invalidate();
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
 }
 void Filter(bool start=true){
  var terms=query.Text.ToLowerInvariant().Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
  IEnumerable<Stock> a=stock.Where(x=>cpu?x.type=="C":x.type!="C"&&(kind==0||x.type==(kind==1?"I":"F"))&&(view==0||view==1&&x.craft||view==2&&stars.Contains(x.key)||view==3&&Low(x)));
  if(terms.Length>0)a=a.Where(x=>{string k;aliases.TryGetValue(x.name,out k);string text=(x.name+" "+k).ToLowerInvariant();return terms.All(t=>t.StartsWith("@")?x.registry.StartsWith(t.Substring(1),StringComparison.OrdinalIgnoreCase):text.Contains(t));});
  if(sort==1)a=a.OrderByDescending(x=>x.count);if(sort==2)a=a.OrderBy(x=>x.name);if(sort==3)a=a.OrderBy(x=>x.registry);
  if(reverse)a=a.Reverse();if(pinned)a=a.OrderByDescending(x=>stars.Contains(x.key));
  shown=a.ToList();row=start?0:Math.Min(row,Limit);hover=-1;tip.Hide(this);lastTip="";Status();Invalidate();
 }
 int Columns{get{return listMode?1:9;}}
 int Limit{get{return Math.Max(0,(shown.Count+Columns-1)/Columns-11);}}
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
     string s=a.count==0&&a.craft?"제작":Stock.Short(a.count);
     var f=s=="제작"?small:qty;
     int width=Math.Min(w,TextRenderer.MeasureText(g,s,f,Size.Empty,TextFormatFlags.NoPadding).Width+4),height=Math.Min(h,f.Height+1);
     var box=new Rectangle(right-width,t+h-height,width,height);
     g.FillRectangle(bg,box);TextRenderer.DrawText(g,s,f,box,Color.White,flags|TextFormatFlags.HorizontalCenter);
     if(a.type=="F")g.FillRectangle(Brushes.LightSkyBlue,l,t,Math.Max(2,w/15),h/3);
    }
    if(Low(a))g.FillRectangle(Brushes.OrangeRed,right-8,t,8,8);
    if(stars.Contains(a.key))g.FillRectangle(Brushes.Gold,l,t,8,8);
    if(hover==i)g.DrawRectangle(focus,l,t,right-l-1,h-1);
   }
  }
  g.Restore(state);
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.TranslateTransform(left,top);g.ScaleTransform((float)z,(float)z);
  g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
  g.DrawImage(frame,0,0,705,720);
  g.DrawImage(bar,639,108+(Limit>0?543*row/Limit:0),36,45);
  DrawStock(g);
  if(cpu){g.FillRectangle(Brushes.Silver,132,64,175,35);using(var f=new Font("Consolas",23,FontStyle.Bold,GraphicsUnit.Pixel))g.DrawString("Crafting",f,Brushes.DimGray,135,68);}
  if(shown.Count==0){g.FillRectangle(Brushes.DimGray,207,309,296,41);g.DrawString(cpu?"진행 중인 제작 정보 없음":"표시할 품목 없음   ·   Esc 초기화",Font,Brushes.White,230,320);}
  bool[] active={sort!=1,view!=0,reverse,auto,remember,zoom!=0,kind==1,kind==2,pinned,cpu};
  for(int i=0;i<10;i++)if(active[i])g.FillRectangle(Brushes.LightGreen,i==9?630:i<6?63:9,i==9?94:120+i%6*60,42,3);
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
 void Detail(Stock a){
  if(a.type=="C"){MainError(Description(a));return;}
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
  return a.name+"\n"+(a.type=="C"?"제작 잔여량  ":"저장량  ")+a.count.ToString("N0")+" "+a.unit+(a.craft?"   ·   제작 가능":"")+"\n"+a.registry+(a.meta=="0"?"":"   #"+a.meta)+(stars.Contains(a.key)?"   ★":"")+(Low(a)?"\n목표까지 "+(goals[a.key]-a.count).ToString("N0")+" "+a.unit+" 부족":"");
 }
 void ScrollTo(int n){row=Math.Max(0,Math.Min(Limit,n));lastTip="";tip.Hide(this);Invalidate();}
 protected override void OnMouseMove(MouseEventArgs e){
  var p=At(e);if(drag){ScrollTo((int)Math.Round((p.Y-130)*Limit/543.0));return;}
  int i=Slot(p),t=Tool(p),j=i+row*Columns;
  string msg=t>=0?tools[t]+(t==0?" · "+orders[sort]:t==1?" · "+views[view]:""):i>=0&&j<shown.Count?Description(shown[j]):"";
  if(i!=hover){hover=i;Invalidate();}
  if(lastTip!=msg){tip.Hide(this);lastTip=msg;if(msg!="")tip.Show(msg,this,Math.Min(e.X+18,ClientSize.Width-275),Math.Max(3,e.Y-75),10000);}
 }
 protected override void OnMouseLeave(EventArgs e){hover=-1;lastTip="";tip.Hide(this);Invalidate();}
 protected override void OnMouseWheel(MouseEventArgs e){ScrollTo(row-Math.Sign(e.Delta));}
 protected override void OnMouseUp(MouseEventArgs e){drag=false;Capture=false;}
 protected override void OnMouseDown(MouseEventArgs e){
  var p=At(e);lastTip="";tip.Hide(this);ActiveControl=null;
  if(new Rectangle(636,105,42,594).Contains(p)){drag=Capture=true;OnMouseMove(e);return;}
  int i=Slot(p),t=Tool(p),j=i+row*Columns;
  if(i>=0&&j<shown.Count){
   var a=shown[j];if(e.Button==MouseButtons.Right){
    if(!stars.Remove(a.key))stars.Add(a.key);
    try{Stock.Write(pins,Encoding.UTF8.GetBytes(string.Join("\n",stars)));}catch{MainError("즐겨찾기를 저장할 수 없습니다.");}
    Filter(false);
   }else Detail(a);
   return;
  }
  if(t<0)return;
  int d=e.Button==MouseButtons.Right?-1:1;
  switch(t){
   case 0:sort=(sort+d+4)%4;break;
   case 1:view=(view+d+4)%4;cpu=false;break;
   case 2:reverse=!reverse;break;
   case 3:auto=!auto;if(auto)query.Focus();break;
   case 4:remember=!remember;SaveSearch();break;
   case 5:zoom=(zoom+d+3)%3;Place();break;
   case 6:case 7:kind=kind==t-5?0:t-5;cpu=false;break;
   case 8:pinned=!pinned;break;
   case 9:cpu=!cpu;query.Clear();break;
   case 10:
    var menu=new ContextMenuStrip();
    foreach(string n in new[]{"전체","아이템","유체","제작 가능","즐겨찾기","목표 미달","제작 CPU"}){
     string choice=n;
     menu.Items.Add(n,null,(s,a)=>{ResetFilters();kind=choice=="아이템"?1:choice=="유체"?2:0;view=choice=="제작 가능"?1:choice=="즐겨찾기"?2:choice=="목표 미달"?3:0;cpu=choice=="제작 CPU";Filter();});
    }
    menu.Closed+=(s,a)=>BeginInvoke(new Action(menu.Dispose));menu.Show(this,e.Location);return;
  }
  Filter();
 }
 protected override bool ProcessCmdKey(ref Message m,Keys key){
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
