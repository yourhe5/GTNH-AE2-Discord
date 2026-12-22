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

public class Stock {
 public string type,name,registry,meta;
 public long count;
 public bool craft;
 public string key {get{return type+"\t"+name+"\t"+registry+"\t"+meta;}}
 public string unit {get{return type=="F"?"mL":type=="C"?"":"개";}}
 public static List<Stock> Parse(byte[] src){
  if(src.Length>16777216)throw new InvalidDataException();
  var lines=new UTF8Encoding(false,true).GetString(src).TrimEnd('\r','\n').Split('\n');
  if(lines.Length<2||lines.Length>100002||lines[0].TrimEnd('\r')!="ME1"||lines[lines.Length-1]!="END\t"+(lines.Length-2))throw new InvalidDataException();
  var output=new List<Stock>();
  for(int i=1;i<lines.Length-1;i++){
   string[] p=lines[i].TrimEnd('\r').Split('\t');long n;
   if(p.Length!=6||p.Any(v=>v.Length>520||v.Any(char.IsControl))||!new[]{"I","F","C"}.Contains(p[0])||
    !long.TryParse(p[1],NumberStyles.None,CultureInfo.InvariantCulture,out n)||p[3].Trim()==""||(p[2]!="0"&&p[2]!="1"))throw new InvalidDataException();
   output.Add(new Stock{type=p[0],name=Regex.Replace(p[3],"§[a-fA-F0-9klmnor]","").Trim(),registry=p[4],meta=p[5],count=n,craft=p[2]=="1"});
  }
  return output;
 }
 public static string Short(long n){
  if(n<10000)return n.ToString();
  long d=n>=1000000000000?1000000000000:n>=1000000000?1000000000:n>=1000000?1000000:1000;
  string u=d==1000?"k":d==1000000?"M":d==1000000000?"G":"T";
  return (n<10*d?(n/d)+"."+(n%(d)/(d/10)):(n/d).ToString())+u;
 }
 public static void Write(string target,byte[] value){
  string temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.WriteAllBytes(temp,value);if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);}
  finally{if(File.Exists(temp))File.Delete(temp);}
 }
}
public static class Feed{
 public const string Current="0.2.0";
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
 public static async Task<byte[]> Download(){
  using(var h=new System.Net.Http.HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})
  using(var c=new System.Net.Http.HttpClient(h)){
   c.Timeout=TimeSpan.FromSeconds(25);c.MaxResponseContentBufferSize=8388608;
   c.DefaultRequestHeaders.UserAgent.ParseAdd("METerminal/"+Current);
   string hash=NewHash(await c.GetStringAsync(url+"stable.txt"));
   if(hash==null)return null;
   byte[] data=await c.GetByteArrayAsync(url+"METerminal.exe?v="+hash);
   Verify(data,hash);return data;
  }
 }
}
class Terminal:Form{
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
   Feed.Verify(File.ReadAllBytes(tmp),Feed.Hash(data));
   Process.Start(new ProcessStartInfo(tmp,"--apply "+Process.GetCurrentProcess().Id+" "+id){UseShellExecute=false,WorkingDirectory=root});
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
   File.Copy(Application.ExecutablePath,copy);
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
   MainError("업데이트를 적용하지 못해 기존 버전을 실행합니다.\n"+e.Message);
   Process.Start(target,"--skip");
  }finally{try{File.Delete(copy);}catch{}}
 }

 static readonly string root=AppDomain.CurrentDomain.BaseDirectory,assets=Path.Combine(root,"assets"),local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GTNH-ME-Terminal");
 static readonly string cfg=Path.Combine(local,"source.txt"),cache=Path.Combine(local,"last.tsv"),pins=Path.Combine(local,"pins.txt");
 static string Asset(string n){return Path.Combine(assets,n);}
 readonly Dictionary<string,int> index=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
 readonly Dictionary<string,string> aliases=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 readonly Dictionary<int,byte[]> pages=new Dictionary<int,byte[]>();
 readonly Dictionary<int,Bitmap> images=new Dictionary<int,Bitmap>();
 readonly Dictionary<string,long> goals=new Dictionary<string,long>();
 readonly string targets=Path.Combine(local,"goals.txt");
 readonly HashSet<string> stars=new HashSet<string>();
 readonly Bitmap frame=new Bitmap(Asset("frame.png")),bar=new Bitmap(Asset("thumb.png"));
 readonly TextBox query=new TextBox{BorderStyle=BorderStyle.None,BackColor=Color.FromArgb(140,140,140),ForeColor=Color.White,MaxLength=120};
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
  int id;if(!index.TryGetValue(name,out id))return null;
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
  b.Text=title;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.ForeColor=Color.Gainsboro;b.BackColor=Color.FromArgb(48,50,54);b.Click+=(s,e)=>act();Controls.Add(b);
 }
 public Terminal(){
  Directory.CreateDirectory(local);LoadIndex();
  Text="GTNH ME Terminal   ·   0.2.0";Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  DoubleBuffered=true;KeyPreview=true;BackColor=Color.FromArgb(26,27,30);Font=new Font("Malgun Gothic",9);StartPosition=FormStartPosition.CenterScreen;
  MinimumSize=new Size(490,575);AutoScaleMode=AutoScaleMode.None;var area=Screen.PrimaryScreen.WorkingArea;ClientSize=new Size(Math.Min(824,area.Width-18),Math.Min(842,area.Height-48));
  Btn(update,"업데이트",async()=>await CheckUpdate(true));Btn(phone,"폰용 저장",Export);Controls.Add(query);Controls.Add(status);Btn(connect,"재고 연결",Connect);Btn(sample,"예시 창고",Swap);Btn(files,"OC 파일",()=>Process.Start("explorer.exe","\""+Path.Combine(root,"OC")+"\""));Btn(help,"사용법",()=>Process.Start("notepad.exe","\""+Path.Combine(root,"README.txt")+"\""));
  query.TextChanged+=(s,e)=>{Filter();if(remember)SaveSearch();};
  query.ContextMenuStrip=new ContextMenuStrip();query.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Right)query.Clear();};
  Resize+=(s,e)=>Place();Place();
  if(File.Exists(targets))foreach(string l in File.ReadAllLines(targets)){int i=l.IndexOf('\t');long g;if(i>0&&long.TryParse(l.Substring(0,i),out g)&&g>0)goals[l.Substring(i+1)]=g;}
  if(File.Exists(pins))foreach(string k in File.ReadAllLines(pins))stars.Add(k);
  string search=Path.Combine(local,"search.txt");if(File.Exists(search)){remember=true;query.Text=File.ReadAllText(search);}
  if(File.Exists(cfg))watch=File.ReadAllText(cfg);
  if(watch!=""){
   try{stock=Stock.Parse(File.ReadAllBytes(cache));stamp=File.GetLastWriteTimeUtc(cache);Filter();}catch{note="첫 재고 대기";Filter();}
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
    string html=File.ReadAllText(Asset("mobile.tpl"));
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
  double room=Math.Min((ClientSize.Width-12)/705.0,(ClientSize.Height-83)/720.0);
  z=Math.Min(room,zoom==0?1:zoom==1?.75:2);
  left=(ClientSize.Width-(int)(705*z))/2;top=Math.Max(3,(ClientSize.Height-76-(int)(720*z))/2);
  query.SetBounds(left+(int)(363*z),top+(int)(70*z),(int)(254*z),(int)(26*z));
  float font=(float)Math.Max(10,21*z);if(Math.Abs(query.Font.SizeInPoints*96/72-font)>0.5)query.Font=new Font("Consolas",font,GraphicsUnit.Pixel);
  int y=top+(int)(720*z)+7;
  var bs=new[]{connect,sample,files,phone,help,update};int w=Math.Min(118,(ClientSize.Width-18)/6);
  for(int i=0;i<6;i++)bs[i].SetBounds((ClientSize.Width-6*w)/2+w*i,y,w-4,30);
  status.SetBounds(4,y+32,ClientSize.Width-8,27);Invalidate();
 }
 void SaveSearch(){try{string s=Path.Combine(local,"search.txt");if(remember)File.WriteAllText(s,query.Text);else if(File.Exists(s))File.Delete(s);}catch{}}
 void Demo(){
  if(reading)return;watch="";cpu=false;stock=Stock.Parse(File.ReadAllBytes(Asset("demo.tsv")));note="예시 창고";fault="";sample.Text=File.Exists(cfg)?"내 창고 복귀":"예시 창고";ResetFilters();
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
  status.Text=text+"  ·  "+(cpu?"CPU":kind==1?"아이템":kind==2?"유체":views[view])+" "+shown.Count+"  ·  "+orders[sort]+(reverse?" ↑":" ↓")+(fault==""?"":"  ·  "+fault);
 }
 void Filter(bool start=true){
  var terms=query.Text.ToLowerInvariant().Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
  IEnumerable<Stock> a=stock.Where(x=>cpu?x.type=="C":x.type!="C"&&(kind==0||x.type==(kind==1?"I":"F"))&&(view==0||view==1&&x.craft||view==2&&stars.Contains(x.key)||view==3&&Low(x)));
  if(terms.Length>0)a=a.Where(x=>{string k;aliases.TryGetValue(x.name,out k);string text=(x.name+" "+k).ToLowerInvariant();return terms.All(t=>t.StartsWith("@")?x.registry.StartsWith(t.Substring(1),StringComparison.OrdinalIgnoreCase):text.Contains(t));});
  if(sort==1)a=a.OrderByDescending(x=>x.count);if(sort==2)a=a.OrderBy(x=>x.name);if(sort==3)a=a.OrderBy(x=>x.registry);
  if(reverse)a=a.Reverse();if(pinned)a=a.OrderByDescending(x=>stars.Contains(x.key));
  shown=a.ToList();row=start?0:Math.Min(row,Limit);hover=-1;tip.Hide(this);lastTip="";Status();Invalidate();
 }
 int Limit{get{return Math.Max(0,(shown.Count+8)/9-11);}}
 void Amount(Graphics g,string s,int right,int bottom){
  if(s.Length>5)s=">999T";
  float k=1.5f;
  int width=(int)Math.Round((s.Sum(t=>t=='.'?2:6)-1)*k);
  for(int pass=1;pass>=0;pass--){
   float x=right-width+pass*2;
   foreach(char t in s){
    int idx="0123456789kMGT.".IndexOf(t);int w=t=='.'?1:5;
    string bits=idx<0?"10080402040810":nums[idx];
    for(int j=0;j<7;j++){int n=Convert.ToInt32(bits.Substring(j*2,2),16);
     for(int i=0;i<w;i++)if((n&(1<<(w-1-i)))!=0){
      int x0=(int)Math.Round(x+i*k),x1=(int)Math.Round(x+(i+1)*k);
      int y0=(int)Math.Round(j*k),y1=(int)Math.Round((j+1)*k);
      g.FillRectangle(pass==1?Brushes.DimGray:Brushes.White,x0,bottom-11+y0+pass*2,x1-x0,y1-y0);
     }}
    x+=(w+1)*k;
   }
  }
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.TranslateTransform(left,top);g.ScaleTransform((float)z,(float)z);
  g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
  g.DrawImage(frame,0,0,705,720);
  g.DrawImage(bar,639,108+(Limit>0?543*row/Limit:0),36,45);
  for(int i=0;i<99&&i+row*9<shown.Count;i++){
   Stock a=shown[i+row*9];int x=141+54*(i%9),y=108+54*(i/9);
   Bitmap b=null;try{b=IconFor(a.name);}catch(IOException){}catch(InvalidDataException){}
   if(b!=null)g.DrawImage(b,x,y,48,48);
   else{
    g.FillRectangle(a.type=="F"?Brushes.SteelBlue:Brushes.DarkSlateGray,x+5,y+4,38,35);
    g.DrawString(a.name.Substring(0,Math.Min(2,a.name.Length)),Font,Brushes.White,x+10,y+9);
   }
   if(Low(a))g.FillRectangle(Brushes.OrangeRed,x+42,y,6,6);
   if(stars.Contains(a.key))g.FillRectangle(Brushes.Gold,x,y,6,6);
   if(a.count==0&&a.craft)g.DrawString("Craft",Font,Brushes.White,x+5,y+29);
   else Amount(g,Stock.Short(a.count),x+46,y+45);
   if(hover==i)using(var brush=new SolidBrush(Color.FromArgb(68,Color.White)))g.FillRectangle(brush,x,y,48,48);
  }
  if(cpu){g.FillRectangle(Brushes.Silver,132,64,175,35);using(var f=new Font("Consolas",23,FontStyle.Bold,GraphicsUnit.Pixel))g.DrawString("Crafting",f,Brushes.DimGray,135,68);}
  if(shown.Count==0){g.FillRectangle(Brushes.DimGray,207,309,296,41);g.DrawString(cpu?"진행 중인 제작 정보 없음":"표시할 품목 없음   ·   Esc 초기화",Font,Brushes.White,230,320);}
  bool[] active={sort!=1,view!=0,reverse,auto,remember,zoom!=0,kind==1,kind==2,pinned,cpu};
  for(int i=0;i<10;i++)if(active[i])g.FillRectangle(Brushes.LightGreen,i==9?630:i<6?63:9,i==9?94:120+i%6*60,42,3);
 }
 Point At(MouseEventArgs e){return new Point((int)((e.X-left)/z),(int)((e.Y-top)/z));}
 int Slot(Point p){int x=p.X-138,y=p.Y-105;return x>=0&&x<486&&y>=0&&y<594?x/54+y/54*9:-1;}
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
   var pic=new PictureBox{Left=14,Top=14,Size=new Size(48,48),SizeMode=PictureBoxSizeMode.StretchImage};
   try{var img=IconFor(a.name);if(img!=null)pic.Image=new Bitmap(img);}catch{}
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
  int i=Slot(p),t=Tool(p),j=i+row*9;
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
  int i=Slot(p),t=Tool(p),j=i+row*9;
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
   try{stock=Stock.Parse(File.ReadAllBytes(cache));stamp=File.GetLastWriteTimeUtc(cache);}catch{}
   ResetFilters();timer.Start();
  }else Demo();
 }
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 [STAThread]public static void Main(string[] args){
  try{
   int pid;
   if(args.Length==3&&args[0]=="--apply"&&int.TryParse(args[1],out pid)&&Regex.IsMatch(args[2],"^[0-9a-f]{32}$")){Apply(pid,args[2]);return;}
   SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Terminal());}
  catch(Exception ex){MainError("프로그램을 시작하거나 실행하는 중 문제가 발생했습니다. 압축을 모두 풀고 assets 폴더를 확인하세요.\n"+ex.Message);}
 }
}
