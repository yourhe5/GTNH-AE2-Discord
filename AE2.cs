using System;
using System.Runtime.InteropServices;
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
[assembly: System.Reflection.AssemblyVersion("1.5.0.0")]
[assembly: System.Reflection.AssemblyTitle("GTNH 제작 알림")]
[assembly: System.Reflection.AssemblyProduct("GTNH 제작 알림")]
[assembly: System.Reflection.AssemblyDescription("GTNH AE2 자동 제작 완료 알림")]
public class Craft {
 public static string Parse(string line){
  var m=Regex.Match(Regex.Replace(line,"§[0-9a-fklmnor]","",RegexOptions.IgnoreCase),@"^(?:\[[^\]\r\n]{1,128}\]\s*){0,5}(?::\s*)?\[CHAT\]\s*(?:\[AE2\]\s*)?Crafting of\s+([\d,]+)\s*[*×x]\s*(.{1,400}?)\s+finished in\s+(.{1,80}?)\.?\s*$",RegexOptions.IgnoreCase);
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
    if(line.Length>8192||!line.Contains("[CHAT]"))continue;
    string msg=Parse(line);if(msg!=null)list.Add(msg);
   }
  }
  return list;
 }
}
public class App:Form {
 readonly string cfg=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GTNH-AE2-Discord","app.dat");
 TextBox path=new TextBox(), hook=new TextBox();
 Button browse=new Button(), test=new Button(),start=new Button();
 Timer timer=new Timer{Interval=900};
 HttpClient client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(12)};
 Craft craft=new Craft();
 bool watching,busy,waiting;
 static Color C(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
 static readonly Color bg=C(0x242529),ink=C(0xeeeeef),muted=C(0xb2b4bd),green=C(0x77d69c),red=C(0xff9a94),edge=C(0x393b40),dark=C(0x1e1f22);
 readonly Font strong=new Font("Malgun Gothic",10,FontStyle.Bold),tiny=new Font("Malgun Gothic",9),caption=new Font("Malgun Gothic",11,FontStyle.Bold);
 readonly ToolTip tips=new ToolTip();
 readonly Button find=new Button(),gear=new Button(),edit=new Button();
 readonly Label state=new Label(),heading=new Label(),lamp=new Label(),hint=new Label();
 readonly TextBox query=new TextBox();
 readonly Panel prefs=new Panel(),bottom=new Panel();
 readonly CheckBox updateBox=new CheckBox();
 readonly ToolStripMenuItem check=new ToolStripMenuItem("자동 업데이트");
 readonly Feed feed=new Feed();
 bool configuring,searching;
 string activePath="",activeHook="";
 string OffPath{get{return Path.Combine(Path.GetDirectoryName(cfg),"updates.off");}}
 bool Configured{get{return activePath.Length>0&&ValidHook(activeHook);}}
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int length);
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);
  try{int one=1;DwmSetWindowAttribute(Handle,20,ref one,4);}catch(DllNotFoundException){}
 }
 class Entry {
  public DateTime time=DateTime.Now;
  public string body,details="",payload,error;
  public bool sending;
 }
 class Feed:Panel {
  public Feed(){DoubleBuffered=true;AutoScroll=true;TabStop=true;AccessibleName="제작 알림 기록";}
 }
 readonly List<Entry> entries=new List<Entry>();
 readonly Dictionary<Entry,Rectangle> retryBoxes=new Dictionary<Entry,Rectangle>();
 readonly List<Tuple<Entry,int,int>> rows=new List<Tuple<Entry,int,int>>();
 const TextFormatFlags format=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl|TextFormatFlags.NoPadding;
 int Measure(string text,Font f,int width){return TextRenderer.MeasureText(text,f,new Size(width,32767),format).Height;}
 void Render(bool end=true){
  if(closing)return;
  rows.Clear();retryBoxes.Clear();
  int y=10;
  DateTime last=DateTime.MinValue;
  string q=searching?query.Text.Trim():"";
  foreach(var x in entries){
   if(q!=""&&x.body.IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)continue;
   if(last!=x.time.Date)y+=30;
   last=x.time.Date;
   int ht=Measure(x.body,Font,455);
   rows.Add(Tuple.Create(x,y,ht));
   y+=34+ht+(x.payload==null?8:30);
   if(x.error!=null)y+=34;
  }
  feed.AutoScrollMinSize=new Size(0,rows.Count==0?0:y+8);
  if(end)feed.AutoScrollPosition=new Point(0,y+8);
  feed.Invalidate();
 }
 void DrawFeed(object sender,PaintEventArgs e){
  var g=e.Graphics;
  int shift=feed.AutoScrollPosition.Y;
  retryBoxes.Clear();
  if(rows.Count==0){
   string empty=searching&&query.Text.Trim()!=""?"검색 결과가 없어요":!Configured?"아직 연결된 로그가 없어요":watching?"제작 완료를 기다리고 있어요":"감시가 중지됐어요";
   int cy=feed.Height/2;
   g.DrawIcon(Icon,new Rectangle(feed.Width/2-23,cy-59,46,46));
   TextRenderer.DrawText(g,empty,strong,new Rectangle(0,cy,feed.Width,25),ink,TextFormatFlags.HorizontalCenter);
   TextRenderer.DrawText(g,searching?"다른 아이템명으로 검색해 보세요.":!Configured?"설정에서 latest.log와 디스코드 웹후크를 연결하세요.":watching?"AE2에서 Follow로 지정한 제작이 완료되면 여기에 표시됩니다.":"감시 시작을 누르면 새 알림을 받을 수 있어요.",tiny,new Rectangle(0,cy+29,feed.Width,30),muted,TextFormatFlags.HorizontalCenter);
   return;
  }
  DateTime last=DateTime.MinValue;
  foreach(var r in rows){
   Entry x=r.Item1;int y=r.Item2+shift;
   bool date=last!=x.time.Date;last=x.time.Date;
   if(y+r.Item3+106<0||y>feed.Height+35)continue;
   if(date){
    int mid=feed.ClientSize.Width/2;
    using(var p=new Pen(edge)){g.DrawLine(p,18,y-18,mid-47,y-18);g.DrawLine(p,mid+47,y-18,feed.ClientSize.Width-18,y-18);}
    TextRenderer.DrawText(g,last==DateTime.Today?"오늘":last.ToString("yyyy-MM-dd"),tiny,new Rectangle(mid-46,y-27,92,22),muted,TextFormatFlags.HorizontalCenter);
   }
   g.DrawIcon(Icon,new Rectangle(18,y+3,35,35));
   TextRenderer.DrawText(g,"GTNH • AE2",strong,new Point(65,y),ink,TextFormatFlags.NoPadding);
   TextRenderer.DrawText(g,x.time.ToString("HH:mm"),tiny,new Point(162,y+2),muted,TextFormatFlags.NoPadding);
   if(x.body.StartsWith("제작 완료   ")&&Measure(x.body,Font,425)<=Font.Height+2){
    TextRenderer.DrawText(g,"제작 완료",strong,new Point(65,y+23),ink,TextFormatFlags.NoPadding);
    TextRenderer.DrawText(g,x.body.Substring("제작 완료   ".Length),Font,new Rectangle(136,y+23,384,r.Item3+2),ink,format);
   }else TextRenderer.DrawText(g,x.body,Font,new Rectangle(65,y+23,455,r.Item3+2),ink,format);
   int pos=y+27+r.Item3;
   if(x.payload!=null){
    string detail=x.details;
    TextRenderer.DrawText(g,detail,tiny,new Point(65,pos),muted,TextFormatFlags.NoPadding);
    int left=65+(detail==""?0:TextRenderer.MeasureText(detail,tiny).Width+10);
    if(x.error==null)TextRenderer.DrawText(g,x.sending?"전송 중…":"✓  전송 완료",tiny,new Point(left,pos),x.sending?muted:green,TextFormatFlags.NoPadding);
    else{
     TextRenderer.DrawText(g,"전송 실패 · "+x.error,tiny,new Rectangle(65,pos+17,358,24),red,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
     var box=new Rectangle(425,pos+12,98,28);
     retryBoxes[x]=box;
     TextRenderer.DrawText(g,"다시 전송",strong,box,busy?muted:red,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    }
   }
  }
 }
 Entry AddEntry(string body,string payload=null,string details=""){
  var x=new Entry{body=body,payload=payload,details=details,sending=payload!=null};
  entries.Add(x);if(entries.Count>200)entries.RemoveAt(0);
  Render();return x;
 }
 void Note(string text){if(!closing)AddEntry(text);}
 Entry CraftEntry(string message){
  var parts=message.Split('\n');
  return AddEntry("제작 완료   "+parts[1],message,parts[2]);
 }
 async Task Deliver(Entry x){
  if(closing)return;
  x.error=null;x.sending=true;Render(false);
  try{x.error=await Send(x.payload);}
  catch(Exception ex){x.error=Diagnose(ex);}
  finally{x.sending=false;Render();}
 }
 Entry RetryAt(Point pt){
  foreach(var box in retryBoxes)if(box.Value.Contains(pt))return box.Key;
  return null;
 }
 void Place(Control parent,Control c,string label,int x,int y,int w,int h=32){
  c.Text=label;c.SetBounds(x,y,w,h);c.ForeColor=ink;c.BackColor=parent.BackColor;
  var b=c as Button;
  if(b!=null){
   b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.BackColor=C(0x393b43);
   b.FlatAppearance.MouseOverBackColor=C(0x50535c);b.Cursor=Cursors.Hand;b.Font=tiny;
  }
  var l=c as Label;if(l!=null){l.TextAlign=ContentAlignment.MiddleLeft;l.UseMnemonic=false;}
  var input=c as TextBox;
  if(input!=null){input.BorderStyle=BorderStyle.FixedSingle;input.BackColor=C(0x191a1d);input.AutoSize=false;}
  parent.Controls.Add(c);
 }
 void ControlsUI(){
  BackColor=bg;ForeColor=ink;DoubleBuffered=true;KeyPreview=true;
  Place(this,heading,"제작 알림",18,6,390,36);heading.Font=caption;
  Place(this,find,"\uE721",482,7,36,34);Place(this,gear,"\uE713",524,7,36,34);
  find.Font=gear.Font=new Font("Segoe MDL2 Assets",13);find.BackColor=gear.BackColor=bg;
  find.AccessibleName="기록 검색";tips.SetToolTip(find,"기록 검색 (Ctrl+F)");
  Place(this,new Panel(),"",0,49,574,1);Controls[Controls.Count-1].BackColor=edge;
  Place(this,query,"",18,59,538,30);query.AccessibleName="아이템명 검색";query.Visible=false;
  Place(this,feed,"",0,50,574,322);
  feed.Paint+=DrawFeed;
  feed.Scroll+=(s,e)=>feed.Invalidate();
  feed.MouseMove+=(s,e)=>feed.Cursor=!busy&&RetryAt(e.Location)!=null?Cursors.Hand:Cursors.Default;
  feed.MouseClick+=async(s,e)=>{
   var x=RetryAt(e.Location);
   if(e.Button!=MouseButtons.Left||busy||x==null||x.error==null||!Configured)return;
   Lock(true);try{await Deliver(x);}finally{Lock(false);}
  };
  Place(this,prefs,"",0,50,574,322);prefs.Visible=false;
  Place(prefs,new Label(),"GTNH 클라이언트 로그",20,11,530,27);
  Place(prefs,path,"",20,42,449,30);path.ReadOnly=true;
  Place(prefs,browse,"변경",477,41,77);
  Place(prefs,new Label(),"디스코드 웹후크 URL",20,85,530,27);
  Place(prefs,hook,"",20,116,449,30);hook.UseSystemPasswordChar=true;hook.MaxLength=512;
  Place(prefs,edit,"수정",477,115,77);
  Place(prefs,auto,"윈도우 로그인 시 자동 감시",20,164,520,30);
  Place(prefs,updateBox,"자동 업데이트",20,197,520,30);
  Place(prefs,hint,"",20,239,532,65);hint.Font=tiny;hint.ForeColor=muted;
  Place(this,bottom,"",0,372,574,60);bottom.BackColor=dark;
  Place(bottom,lamp,"●",16,12,19,36);lamp.Font=tiny;
  Place(bottom,state,"",36,12,300,36);state.Font=tiny;
  Place(bottom,test,"테스트 전송",346,12,105,36);
  Place(bottom,start,"감시 시작",460,12,98,36);
  query.TextChanged+=(s,e)=>Render();
  find.Click+=(s,e)=>Search(!searching);
  gear.Click+=(s,e)=>Settings(!configuring);
  edit.Click+=(s,e)=>{hook.ReadOnly=false;hook.Focus();hook.SelectAll();};
  KeyDown+=(s,e)=>{
   if(e.Control&&e.KeyCode==Keys.F&&!configuring){Search(true);e.SuppressKeyPress=true;}
   if(e.KeyCode==Keys.Escape){if(configuring)Settings(false);else if(searching)Search(false);e.SuppressKeyPress=true;}
  };
 }
 void Search(bool show){
  searching=show;query.Visible=show;
  feed.SetBounds(0,show?98:50,574,show?274:322);
  if(show){query.Focus();query.SelectAll();}else query.Clear();
  Render();
 }
 void Settings(bool show){
  if(show==configuring)return;
  Search(false);configuring=show;dirty=show;
  path.Text=activePath;hook.Text=activeHook;hook.ReadOnly=activeHook!="";
  auto.Checked=File.Exists(link);updateBox.Checked=automatic;
  hint.Text="GTNH 제작 알림  "+current.ToString(3)+"\n로그 파일은 GTNH 클라이언트의 logs 폴더에서 선택하세요.";
  hint.ForeColor=muted;
  path.SelectionStart=path.TextLength;path.ScrollToCaret();tips.SetToolTip(path,path.Text);
  prefs.Visible=show;feed.Visible=find.Visible=!show;
  Lock(busy);Render();
 }
 void ErrorText(string text){hint.ForeColor=red;hint.Text=text;}
 void SaveSettings(){
  string url=hook.Text.Trim();
  if(!File.Exists(path.Text)){ErrorText("클라이언트의 latest.log를 선택하세요.");return;}
  if(!ValidHook(url)){ErrorText("디스코드 웹후크 URL을 확인하세요.");return;}
  try{
   bool change=!string.Equals(activePath,path.Text,StringComparison.OrdinalIgnoreCase);
   Craft replacement=null;
   if(change&&watching){replacement=new Craft();replacement.Begin(path.Text);}
   Directory.CreateDirectory(Path.GetDirectoryName(cfg));
   if(auto.Checked)UpdateShortcut(exePath);
   else if(File.Exists(link))File.Delete(link);
   if(automatic!=updateBox.Checked)SetUpdates(updateBox.Checked);
   var protectedData=ProtectedData.Protect(Encoding.UTF8.GetBytes(path.Text+"\n"+url),null,DataProtectionScope.CurrentUser);
   var tmp=cfg+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    File.WriteAllBytes(tmp,protectedData);
    if(File.Exists(cfg))File.Replace(tmp,cfg,null);else File.Move(tmp,cfg);
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
   bool first=!Configured;
   activePath=path.Text;activeHook=url;
   if(replacement!=null){craft=replacement;waiting=false;}
   Settings(false);
   if(first&&!watching)MonitorLog();else Note("설정을 저장했습니다.");
  }catch(Exception ex){ErrorText("설정을 모두 적용하지 못했습니다. "+ex.GetType().Name+" · 경로와 권한을 확인하세요.");}
 }
 void SetUpdates(bool enabled){
  Directory.CreateDirectory(Path.GetDirectoryName(cfg));
  if(enabled){File.Delete(OffPath);updates.Start();}else{File.WriteAllText(OffPath,"off");updates.Stop();}
  check.Checked=automatic=enabled;updateBox.Checked=enabled;
 }
 void Lock(bool b){
  busy=b;if(closing)return;
  heading.Text=configuring?"설정":"제작 알림";
  gear.Text=configuring?"\uE72B":"\uE713";gear.AccessibleName=configuring?"돌아가기":"설정";
  tips.SetToolTip(gear,gear.AccessibleName);
  state.Text=watching?(waiting?"로그 연결 대기":"감시 중"):Configured?"감시 중지됨":"설정 필요";
  lamp.ForeColor=watching?(waiting?C(0xffc46a):green):muted;
  tray.Text=DisplayName+" • "+state.Text;
  test.Text=configuring?"취소":"테스트 전송";test.Enabled=configuring||(!busy&&Configured);
  start.Enabled=!busy;
  start.Text=configuring?"저장":!Configured?"설정 열기":watching?"감시 중지":"감시 시작";
  start.BackColor=configuring||!watching?C(0x4854b8):C(0x393b43);
 }
 // GTNewHorizons organization logo, https://github.com/GTNewHorizons
 const string AvatarUrl="https://avatars.githubusercontent.com/u/12788076?v=4";
 // Offline Windows tray icon (32 and 16 px).
 const string LogoIco="AAABAAIAICAAAAEAIACoEAAAJgAAABAQAAABACAAaAQAAM4QAAAoAAAAIAAAAEAAAAABACAAAAAAAAAQAAAAAAAAAAAAAAAAAAAAAAAAKyANAC" +
  "sgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyAN" +
  "ACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKy" +
  "ANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0A" +
  "KyANACsgDQArIA0AKyANACsgDQAuIg4ASjoZAE07GQAvIw4AKyANACsgDQArIA0ALCENADssEQBiSRwAXEUaAAAAAAAAAAAAPi4RADorEAA3KR" +
  "AALCENACsgDQArIA0AKyANAC8jDgBQPRoASDcXAC4iDgArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0ALSIOAEksEQAHAAACBwAAAoMLAAAi" +
  "AwAAAAAAAAAAAAAAAAAAAAAAABcPAgR2URsLt3YqELp4Kg93URsLFg8DBAAAAAAAAAAAAAAAAAAAAAAZAwAAOwkBAAYAAAIHAAAClV4nAC0iDg" +
  "ArIA0AKyANACsgDQArIA0AKyANAC0hDQAAAP8AAgAACwB0kF0AfJhnAQEAEQMAAAgCAAAGVBUBB7N/NBrGmUlB3q5Zas+qXYmcmF2dnJlenMuo" +
  "XIraqldrxplJQbyGOBpWGAIHAQAABgMAAAcCAAARAXuWZQB1kV8CAAALAAD/AC0hDgArIA0AKyANACsgDQArIA0AXEQcADUAAAAAbIhVALTo6w" +
  "C97e8AgpybAJiymQCQpo4lgX6JrKBlq/LJf9f20ZHwrbyT+hva1P4a29X+rL+W+vfTlPDxyYDYsaNlqyeCfokAkKWNAJmzmQGCm5oAvOzuALXp" +
  "7AFuilgbAAABaE4fACsgDQArIA0AKyANACsgDQBQOxgANwAAAAFjfEkArt/eAMr+/wDL+P4A1P7/BtDv/0q3tf/BwZ7/9OC5/+vcuv+Vvqn/Bv" +
  "Ly/wXz9P+bxrH/8+TE//TivP/DwZz/TLSw/wfP7v8A1P7/AMv4/gDK/v8Art/fAWR+SyEAAABUPxkAKyANACsgDQArIA0AKyANACsgDQAAAAAA" +
  "AgAACgBogIQAwfP8ANH//xHH5v95s6b/2s2s/+/lx//q58r/19a1/4m3of8F8PL/BfL0/5LEr//l48X/6ufK/+3bt//au47/e6yZ/xLG5P8A0f" +
  "//AMLz/QBpgocCAAALAAAAACsgDQArIA0AKyANACsgDQArIA0ANScQAAD//wABLTgnAKDNxADK//8Pwuf/ibGg/+fXtv/s58r/4uPF/8jQqv++" +
  "w53/cral/wL09v8E8PL/frWb/9nevv/e48X/4c6i/+rDjv/nwJD/jKqT/xDB5f8Ayv//AKLPxgEwOygA//8ANigQACsgDQArIA0AKyANACsgDQ" +
  "AAAAAAAgAACACBpoYAwPj9BcT0/3Oupv/h0q//4d2//9TXt/+7xp7/sLyQ/5Gukf8f19f/AP7//wPw8f9uqIr/zdSx/9jgwf/a17H/3r6I/+nC" +
  "jP/mwJD/c6id/wXE8/8AwPn9AIKoiQIAAAkAAAAAKyANACsgDQArIA0ANScQAADs/wABOEkwAKjc2gDF//89sMH/1sqp/+zmyf/d4ML/u8af/5" +
  "Gkcf+EmG3/K7mz/wD2/v8A/f//BPDx/4Cxmv/EyKP/09Ou/9fUrf/YvIb/37V4/+rEkP/NuI//Pay8/wDF//8Aqd3cATtMMgD//wA3KRAAKyAN" +
  "ACsgDQAAAAAABgAAAwB1mnMAuvj8CLzv/5iyof/s4MD/zdGs/9HZt/+mt4n/d4pV/0inmv8D7Pj/APf//wD9//8F7/H/jLKd/+DXvP/Y17j/1s" +
  "qf/9a7hf/Zrm3/27mB/9zHm/+SqJP/CLvu/wC7+P0Ad511BQAAAwAAAAArIA0ANigQAAAABQABAAAQAJDArQC///8qsM7/0smq/9bUsf+otYX/" +
  "v8uk/4qaZ/9QjHH/B9bj/wDx/v8RyMv/AvHz/wXw8P+WnXz/58mq/9HIqv/QoGH/15RF/9SpZ//HtoH/ysOX/762kf8qrcr/AMD//wCRwrABAA" +
  "ARAAAIADcpEAA5LBIAAHWaAAEjLicAodnWAL7//1upr//n17b/0dKv/8TOqP+0wJf/XYNb/xXF0P8A7///GsrP/12Pfv8H7e7/Be/w/5h1QP/p" +
  "lVv/17GI/9OSUv/UjkL/1biC/8nNp//HvI3/zr2S/1ihpP8Av///AKLa2AEnMykAeZ4AMCQOAAFGYiYBa5deAWiPiACs6fEAu/n/gauj/+7hwf" +
  "/e38H/xsun/4SXbP8gqKf/AOf//wnZ5/9wlYP/lKqX/wfv8P8D8vT/XIxu/46DV/+LnYD/gZFx/3idhf+BpIr/gbep/3inlf98ppj/Rpmj/wC8" +
  "+/8AreryAWmQiQFrl18BSGYoAGGLbgCl8PYAsPr+ALn+/wO59f+SsaP/7t67/9rRq/+2r4b/QpuQ/wHb9v8C3/b/RJiM/8OojP+Srp3/B/Dy/w" +
  "D9//8C8fj/A+v3/wPn+f8C4fn/Atz5/wLW+P8C0fj/Acv4/wLG+P8Cwfr/AL///wC5/v8AsPr9AKbx9wBkknEAX4hoAJ/l7ACp7vYAuPz+A7n2" +
  "/5Gunv/tyZn/2rJ5/3mbhP4Kzer/AOH//zyjnP+3jmP/waSA/2KGa/8F7/D/APv+/wfk6P8L2uL/C9Xj/wvR5P8KzeX/Csnl/wrF5v8Lwun/DL" +
  "3q/we67f8Avv7/ALj8/gCp7vYAoOftAGKOawE5TRsAU3FDAFJubwCp5e0AvPv/fKee/+rCkP+nn3f+HbnO/wDd//8ew9P/qJRs/9KKS/+NdkD/" +
  "ZIlv/wTv8f8E8PH/bIdo/6eGXP+kdkL/oKCC/5qRZ/+YiVn+jJJq/ZSwmP+ntqP/VZeb/wC8+/8AqufuAFRwcQBTcUMBO1Abnn00AAAzQwABHC" +
  "QiAJ7V0QC///9Tpq7/wayH/z2uuP8A1f//C8rm/3+fh//YvJH/1ah3/8eRXP+Em4L/BO/x/wXv8P+YkWv/66x//+aZWv/guYj/08ab/7GrdP+r" +
  "sHz/2Ne1/+DPrP9Upaz/AL///wCg19MBICojADpMAJR2NQAuIg4AAAAAAAIAAA0AjLukAL///x2s0P9GnaX/A8z5/wLQ9/9dsq//ycOd/9rSrP" +
  "/ewpn/3Jhd/5aHWf8G7/D/BfL0/5azn//mvpj/372Q/9q5hP+7sXz/lqp3/8HIo//f2rv/w72c/ySv0P8AwP//AI69pwIAAA4AAAEALiIOACsg" +
  "DQD//9wACQAAAgBtkGgAuPT6AcH5/wLD9P8Az///Pa+3/7yyiv/WxZb/18uf/9jauv/LwJv/j5l1/wbu7v8F8PL/kZp1/92tdv/Zv47/2Nu5/9" +
  "LSrP+xvpP/zM+r/+DUsf+JrJ3/Bb3y/wC59foBb5NqCAAAAgAAAAArIA0AKyANADEkDwAAj8MAASo2JwCj1s8Axf//AMv//yG30v+uqIP/37V5" +
  "/9m7hP/Y1K7/1NSw/8bAmv+HpYj/Bu7v/wXx8/+LpIH/1LJ8/9bEk//W1rH/196+/8vQrP/KyaH/wLiV/zGyyP8Axf//AKTX0QEtOikAn9cAMS" +
  "UPACsgDQArIA0AKyANAAAAAAADAAAFAXeYdAC99PkAyv//Qqat/9e1hv/rxJH/4Ld7/9qydf/TvYr/y7iI/4mbdP4G7u//BPHz/3Smiv+xsYL/" +
  "yreE/8LClv/Q1LL/3Ni3/8y/mP9dq6n/Asf4/wC99fkAeJp3AwAABgAAAAArIA0AKyANACsgDQArIA0AMCQOAAB/rQABGh8dAJa/tADI/f8Ixv" +
  "D/cqud/9+9j//s06n/5MeW/962ev/arW7/jKJ8/QXv8P8E8PH/caWE/7jAl/+3wJf/tb2R/9bSrf/PwZv/bKqe/wjG7/8Ayf3/AJfAtgEcIx4A" +
  "lMkAMSQPACsgDQArIA0AKyANACsgDQAtIQ0AAAAVAAIAAA4AboqMAML0/QDR//8IzO//XbKr/8rFpf/u4cH/7OC//+TTrP+Ot57/BvDx/wXx8/" +
  "+HtZz/v8GZ/8LEm//Nxp7/ubWQ/1qvqf8IzO//ANH//wDD9f0AcYyPAQAADwAAGQAtIQ4AKyANACsgDQArIA0AKyANAF9HHQAvAAAAAG6KWAC1" +
  "6ewAyv//AMXy+QDQ+P0Czu77N7a5+La9mfv137T/8+C7/5q/qP8G8vP/BfP0/5K8pf/czKL/48yd/6yzjfs3srX4As3u+wDQ+f0AxfL5AMr//w" +
  "C26u0AcI1bGwAAAW1RIQArIA0AKyANACsgDQArIA0ASzgWAFEAAAABYHdFAK7e2wC14uMAbIF7AIGWdABzhGktb2Vns6Jgje7DdcL2zYbitLyM" +
  "8i3Wyvks18r4sbyM8vPJguLswHLDtaNhji5vZWcBc4NoAIGWdABsgXkAtOLhAK7f3QFheUgkAAAAUTwYACsgDQArIA0AKyANACsgDQAsIA0A/9" +
  "42AAMAAAYBYXZCAGd9SgIAAAkLAAABAwAAAVoCAAKNXSMOsIY9K9KiT07Rp1Zss5tXfbKaVn3NpFVsz6BOT6yDPCyPYSQOUQYAAgQAAAEMAAAB" +
  "AgAACABmfUgBYXdDAwAABv/qLwAsIA0AKyANACsgDQArIA0AKyANACsgDQAsIQ0AOSoRAF0AAAAqAAAAXUoxAP//vgCrgTQAiGUpAP/KVQAAAA" +
  "AAAAAAAS4ZAgRxQA0HajwMByAQAwQAAAABAAAAAP///wCAYSgAq38zAP//qADArI0ARgAAAGoAAAA6KxIALCENACsgDQArIA0AKyANACsgDQAr" +
  "IA0AKyANACsgDQAsIA0AQzIUAEc1FQAsIQ0AKyANACsgDQArIA0AKyANAC8jDgBAMBMAfV0iAHFUHwB/YiQAlHIpAEc1FQAvIw4AKyANACsgDQ" +
  "ArIA0AKyANACwhDQBGNBUAQjEUACwgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsg" +
  "DQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANAC" +
  "sgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyAN" +
  "ACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANACsgDQArIA0AKyANAAAAAAAAAAAAAAPAAADwDwAQAAAIAAAAAAAAAAAQAAAIEA" +
  "AACCAAAAQgAAAEQAAAAkAAAAJAAAACAAAAAAAAAAAAAAAAAAAAAEAAAAJAAAACAAAAAiAAAAQgAAAEEAAACBAAAAgAAAAAAAAAAAAAAAAAGBgA" +
  "AAGAAAAAAAAAAAAAKAAAABAAAAAgAAAAAQAgAAAAAAAABAAAAAAAAAAAAAAAAAAAAAAAACsgDQAsIA0ANikRADorEgAtIQ4AKR4MABYQBgAYEg" +
  "cAEw4FABENBQAoHgwALSEOADgqEQA2KREALCANACsgDQArIA0AegAAAAM0PAMCNj4DAj5IAP//aQCHWhMF0HYfD851HQ+BVA8F//9NAAM9RgAD" +
  "NT0DAzQ8A3wAAAArIA0AeCEAAAwAAAEAmcJlAKDIgwCWslN3m3tf6cJ/l33AnLx8wZ296cOBl3qdfF8Al7JTAKHHgwCZwmYLAAABhhwAAFsnAA" +
  "AA//8AAJW9dQDE9Psww9b7tMuy++XXsv9O2M3/Ud7U/+rduf+zwqP6MMDQ+gDE9PsAlb13AP//AGImAAAAXZYAAgMEBgCk1JUtv9z/v862/9nX" +
  "tP+qwJ7/KODc/0PVyf/S17b/5Myd/8G6k/8tvNf/AKTUlwIICwcAXZMAAJnMAAB8pjUJtObpmcW6/9rYtf+erYH/QLyv/wD2/f9L1Mj/0c6u/9" +
  "fCkf/huH3/k7im/wm05uoAfac3AJrPAAD//wAAkcVyLrbb/8zOsP+4wJb/U6eQ/xLT3P8Y19f/UsGt/9irgP/QnF3/zbR+/7q4kv8qsdX/AJLG" +
  "dOsAAAAAh8J+AKjq20240P/g06//i7KW/xDI1v9fsaj/S8vC/xnb1v9KvLH/RLy5/0TCyv9Aucj/Fbbm/wCp6tsAiMR/AIO7cgCm5tJNtsz/xr" +
  "WL/zC/y/9GuLj/roxf/zvBtP8e2tX/WLGh/1W4sP9Nsaz/UrrF/xq24/8ApubTAIS9cwD//wAAksZsJLHY/kq0v/8mxdv/tLub/9Kjcf9IwrD/" +
  "Ucu8/+God//PtIL/trWE/8fHqP8ps9j/AJPHbgD//wAAlMcAAHifMAC27eURwen/mrSZ/9rHmP/Pw5z/Ssq5/0vMu//Ut4b/0tKr/8rKo/+Mvr" +
  "T/B7Pm5gB5ojEAlsoAAF+uAAQAAAQAodCNGb7h/7O5l//lw5D/1LeD/0rMuv8/z8D/ubeL/8zKov+rwqn/JL3c/wCh0I4DAAAEAFylAHElAABG" +
  "AAAAAJfAegDD8/knwdX0q8Wr9erSp/5S2Mr/S9bJ/8/Dl/6buJv1Jb/U9ADD8/kAl8B8JgAAAH4iAABfIQAAEAAAAQCWvVoAmr9xAIulQXeZdk" +
  "3owHuFg8GZrIHAmKzju3WFeJh1TQCMpUEAmr9xAJa+Ww4AAAFnHgAAKyANAD0kCAAGGhsBBBocAQQcHgB8RgcAVjUIAt1dCAjZWQYIVTMFAn5I" +
  "BQAEHBwABBoaAQYaGgE9JAgAKyANACsgDQArIA0AOCoRADosEgAsIA0ALCANACEYCQA8LRIAOywRACMaCgAsIQ0AKyANADosEgA5KxEAKyANAC" +
  "sgDQABgAAADDAAAAAAAABAAgAAgAEAAIABAACAAAAAAAAAAAAAAACAAQAAgAEAAIABAAAAAAAAAAAAAAwwAAABgAAA";
 readonly MemoryStream logoStream=new MemoryStream(Convert.FromBase64String(LogoIco));
 readonly NotifyIcon tray=new NotifyIcon();
 readonly CheckBox auto=new CheckBox();
#if UPDATE_TEST
 readonly string link=Path.Combine(Path.GetDirectoryName(exePath),"test.lnk");
#else
 readonly string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"GTNH AE2 Discord.lnk");
#endif
 bool quitting,initialHide;
 void OpenSettings(){Show();WindowState=FormWindowState.Normal;Activate();}
 protected override void SetVisibleCore(bool value){
  if(value && initialHide){initialHide=false;value=false;}
  base.SetVisibleCore(value);
 }
 const string DisplayName="GTNH 제작 알림";
 static string exePath=Application.ExecutablePath;
 [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
 class ShellLink {}
 [ComImport, Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IShellLinkW {
  void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int count,IntPtr data,uint flags);
  void GetIDList(out IntPtr list);
  void SetIDList(IntPtr list);
  void GetDescription(IntPtr text,int count);
  void SetDescription([MarshalAs(UnmanagedType.LPWStr)]string text);
  void GetWorkingDirectory(IntPtr text,int count);
  void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)]string path);
  void GetArguments(IntPtr text,int count);
  void SetArguments([MarshalAs(UnmanagedType.LPWStr)]string args);
  void GetHotkey(out short key);
  void SetHotkey(short key);
  void GetShowCmd(out int cmd);
  void SetShowCmd(int cmd);
  void GetIconLocation(IntPtr path,int count,out int index);
  void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)]string path,int index);
  void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)]string path,uint reserved);
  void Resolve(IntPtr hwnd,uint flags);
  void SetPath([MarshalAs(UnmanagedType.LPWStr)]string path);
 }
 string ShortcutTarget(){
  var shortcut=(IShellLinkW)new ShellLink();
  try{
   ((System.Runtime.InteropServices.ComTypes.IPersistFile)shortcut).Load(link,0);
   var b=new StringBuilder(32768);
   shortcut.GetPath(b,b.Capacity,IntPtr.Zero,4);
   return b.ToString();
  }finally{Marshal.FinalReleaseComObject(shortcut);}
 }
 void UpdateShortcut(string target){
  var shortcut=(IShellLinkW)new ShellLink();
  try{
   shortcut.SetPath(target);shortcut.SetArguments("--tray");
   shortcut.SetWorkingDirectory(Path.GetDirectoryName(target));
   shortcut.SetDescription(DisplayName);shortcut.SetIconLocation(target,0);
   ((System.Runtime.InteropServices.ComTypes.IPersistFile)shortcut).Save(link,true);
  }finally{Marshal.FinalReleaseComObject(shortcut);}
 }
 void RenameDefault(){
  string old=exePath;
  if(!string.Equals(Path.GetFileName(old),"AE2Discord.exe",StringComparison.OrdinalIgnoreCase))return;
  string target=Path.Combine(Path.GetDirectoryName(old),DisplayName+".exe");
  for(int attempt=0;attempt<10;attempt++)try{
   if(File.Exists(target)){Note("같은 이름의 파일이 있어 기존 이름을 유지합니다.");return;}
   bool updateLink=File.Exists(link)&&string.Equals(ShortcutTarget(),old,StringComparison.OrdinalIgnoreCase);
   File.Move(old,target);exePath=target;
   if(updateLink){
    try{UpdateShortcut(target);}
    catch{File.Move(target,old);exePath=old;throw;}
   }
   return;
  }catch(Exception ex){
   if(attempt<9 && exePath==old){System.Threading.Thread.Sleep(150);continue;}
#if UPDATE_TEST
   File.WriteAllText(Path.Combine(Path.GetDirectoryName(old),"failed.txt"),ex.ToString());Environment.Exit(1);
#endif
   Note("이름 변경 보류 • "+ex.GetType().Name);return;
  }
 }
 void MonitorLog(){
  craft=new Craft();
  if(File.Exists(activePath))craft.Begin(activePath);
  watching=true;waiting=false;Lock(false);timer.Start();
  tray.Text="GTNH 제작 알림 • 감시 중";
  Render();
 }
 public class RepoOwner {public long id {get;set;}}
 public class Repo {public RepoOwner owner {get;set;} public long id {get;set;}}
 public class Asset {public string name {get;set;} public string digest {get;set;} public long size {get;set;}}
 public class Release {public string tag_name {get;set;} public bool prerelease {get;set;} public bool draft {get;set;} public Asset[] assets {get;set;}}
 static readonly Version current=typeof(App).Assembly.GetName().Version;
 readonly Timer updates=new Timer{Interval=21600000};
 bool checking,ready;
 static bool AllowedAsset(Uri uri){
  return uri.IsAbsoluteUri && uri.Scheme=="https" && uri.IsDefaultPort && uri.UserInfo.Length==0 &&
   (uri.Host=="github.com" || uri.Host=="release-assets.githubusercontent.com" || uri.Host=="objects.githubusercontent.com");
 }
 static async Task<byte[]> Download(HttpClient net,Uri url){
  for(int i=0;i<4;i++){
   if(!AllowedAsset(url))throw new InvalidDataException();
   using(var r=await net.GetAsync(url)){
    if((int)r.StatusCode>=300 && (int)r.StatusCode<400 && r.Headers.Location!=null){
     url=new Uri(url,r.Headers.Location);continue;
    }
    r.EnsureSuccessStatusCode();
    return await r.Content.ReadAsByteArrayAsync();
   }
  }
  throw new InvalidDataException();
 }
 static string Prefix(string key){return @"Local\AE2Discord-"+key;}
 static string OldFile(string key){return exePath+"."+key+".old";}
 static bool resume,hidden;
 static long offset,stamp;
 static string oldFile;
 bool automatic=true,dirty,closing,selecting;
 void Install(byte[] bytes,string digest,Version next){
  string exe=exePath;
  string key=Guid.NewGuid().ToString("N");
  string tmp=exe+"."+key+".tmp", backup=OldFile(key);
  using(var started=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,Prefix(key)+"-started"))
  using(var go=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,Prefix(key)+"-go")){
   using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    f.Write(bytes,0,bytes.Length);f.Flush(true);
   }
   try{
    var asm=System.Reflection.AssemblyName.GetAssemblyName(tmp);
    if(asm.Name!="AE2Discord"||asm.Version!=next||!Verified(File.ReadAllBytes(tmp),digest))throw new InvalidDataException();
    var launch=new System.Diagnostics.ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)};
    launch.Arguments="--upgrade "+key+" "+(watching?"1":"0")+" "+(Visible?"0":"1")+" "+craft.pos+" "+craft.created.Ticks;
    File.Move(exe,backup);
    try{
     File.Move(tmp,exe);
    }catch{File.Move(backup,exe);throw;}
    try{
     using(var guard=File.Open(exe,FileMode.Open,FileAccess.Read,FileShare.Read)){
      if(!Verified(File.ReadAllBytes(exe),digest))throw new InvalidDataException();
      using(var child=System.Diagnostics.Process.Start(launch)){
       if(child==null||!started.WaitOne(15000)||child.HasExited)throw new IOException("Restart failed");
       go.Set();
      }
     }
    }catch{
     File.Move(exe,tmp);
     try{File.Move(backup,exe);}catch{File.Move(tmp,exe);throw;}
     throw;
    }
    ready=true;updates.Stop();quitting=true;Close();
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
 }
 static bool ReadHandoff(string[] a){
  if(a.Length!=6||a[0]!="--upgrade"||!Regex.IsMatch(a[1],@"\A[a-f0-9]{32}\z")||
    !long.TryParse(a[4],out offset)||offset<0||!long.TryParse(a[5],out stamp)||stamp<0||stamp>DateTime.MaxValue.Ticks)return false;
  resume=a[2]=="1";hidden=a[3]=="1";oldFile=OldFile(a[1]);return true;
 }
 async void Cleanup(){
  if(oldFile==null)return;
  for(int i=0;i<20;i++){
   await Task.Delay(500);
   try{File.Delete(oldFile);return;}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  if(!closing)Note("이전 실행 파일 정리 지연 • 파일 잠금 상태 확인");
 }
 static bool Verified(byte[] bytes,string digest){
  using(var h=SHA256.Create()){
   return string.Equals("sha256:"+BitConverter.ToString(h.ComputeHash(bytes)).Replace("-",""),digest,StringComparison.OrdinalIgnoreCase);
  }
 }
 async Task Check(bool manual){
  if(checking||ready||closing)return;
  checking=true;
  try{
   using(var net=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(30),MaxResponseContentBufferSize=5242880}){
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
    var bytes=await Download(net,new Uri("https://github.com/yourhe5/GTNH-AE2-Discord/releases/download/"+r.tag_name+"/AE2Discord.exe"));
    if(bytes.Length!=a.size||!Verified(bytes,a.digest))throw new InvalidDataException();
    while(busy&&!closing)await Task.Delay(250);
    if(closing||(!manual&&!automatic))return;
    if(dirty||!Enabled||selecting){Note("업데이트 보류 • 설정 저장 후 다시 확인하세요.");return;}
    timer.Stop();
    try{Install(bytes,a.digest,next);}
    finally{if(!ready&&watching&&!closing)timer.Start();}
   }
  }catch(Exception e){if(!closing)Note("업데이트 보류 • "+e.GetType().Name+" • 실행 경로와 권한을 확인하세요.");}
  finally{checking=false;}
 }
 public App(){
  Font=new Font("Malgun Gothic",10);Text=DisplayName;ClientSize=new Size(574,432);
  StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
  ControlsUI();
  try{if(File.Exists(cfg)){
   var data=Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(cfg),null,DataProtectionScope.CurrentUser)).Split('\n');
   if(data.Length==2&&ValidHook(data[1])){activePath=data[0];activeHook=data[1];}
  }}catch{Note("저장된 설정을 읽지 못했습니다. 다시 입력하세요.");}
  client.DefaultRequestHeaders.UserAgent.ParseAdd("GTNH-AE2-Discord/1.5");
  Icon=new Icon(logoStream,32,32);tray.Icon=Icon;tray.Text="GTNH 제작 알림 • 대기";
  var menu=new ContextMenuStrip();
  menu.Items.Add("제작 알림 열기",null,(s,e)=>OpenSettings());
  menu.Items.Add("설정 열기",null,(s,e)=>{OpenSettings();Settings(true);});
  menu.Items.Add("업데이트 확인",null,async(s,e)=>{OpenSettings();if(configuring){ErrorText("설정을 저장하거나 취소한 후 다시 확인하세요.");return;}Search(false);await Check(true);});
  check.Checked=automatic=!File.Exists(OffPath);
  check.Click+=(s,e)=>{
   try{SetUpdates(!automatic);Note(automatic?"자동 업데이트 켜짐":"자동 업데이트 꺼짐");}
   catch{Note("업데이트 설정 저장 실패");}
  };
  menu.Items.Add(check);
  updates.Tick+=async(s,e)=>await Check(false);
#if !UPDATE_TEST
  if(check.Checked){updates.Start();var delay=new Timer{Interval=5000};delay.Tick+=async(s,e)=>{delay.Stop();delay.Dispose();if(check.Checked)await Check(false);};delay.Start();}
#endif
  menu.Items.Add("완전히 종료",null,(s,e)=>{quitting=true;Close();});
  tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>OpenSettings();tray.Visible=true;
  FormClosing+=(s,e)=>{if(!quitting&&watching&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
  FormClosed+=(s,e)=>{closing=true;updates.Stop();timer.Stop();tray.Visible=false;tray.Dispose();client.Dispose();logoStream.Dispose();tips.Dispose();tiny.Dispose();strong.Dispose();caption.Dispose();};
  Resize+=(s,e)=>{if(watching&&WindowState==FormWindowState.Minimized)Hide();};
  browse.Click+=(s,e)=>{
   selecting=true;
   try{
    using(var d=new OpenFileDialog{Filter="Minecraft 로그|latest.log",Title="GTNH 클라이언트 로그 선택"})
     if(d.ShowDialog()==DialogResult.OK){
      path.Text=d.FileName;path.SelectionStart=path.TextLength;path.ScrollToCaret();tips.SetToolTip(path,path.Text);
     }
   }finally{selecting=false;}
  };
  test.Click+=async(s,e)=>{
   if(configuring){Settings(false);return;}
   if(busy||!Configured)return;
   Search(false);Lock(true);
   try{await Deliver(AddEntry("테스트 메시지","🧪 **테스트 알림**\n"+Craft.Parse("[CHAT] Crafting of 1024 * Cosmic Neutronium Ingot finished in 01:32:15.")));}
   finally{Lock(false);}
  };
  start.Click+=(s,e)=>{
   if(busy)return;
   if(configuring){SaveSettings();return;}
   if(!Configured){Settings(true);return;}
   if(watching){timer.Stop();watching=false;Lock(false);Note("감시가 중지됐어요. 새 제작 완료 알림은 전송되지 않아요.");return;}
   try{MonitorLog();}catch(Exception ex){Note("로그 연결 실패 • "+ex.GetType().Name);}
  };
  timer.Tick+=async(s,e)=>{
   if(busy)return;
   try{
    var messages=craft.Read(activePath);
    if(waiting){Note("로그 다시 연결됨");waiting=false;Lock(false);}
    if(messages.Count==0)return;Lock(true);foreach(var msg in messages){if(closing)break;await Deliver(CraftEntry(msg));}
   }catch(Exception ex){if(!waiting)Note("로그 대기 중 • "+ex.GetType().Name);waiting=true;Lock(false);}
   finally{if(busy)Lock(false);}
  };
  if(oldFile!=null){
   var handle=Handle;
   if(resume){
    if(!Configured)throw new InvalidDataException();
    watching=true;Lock(false);timer.Start();tray.Text="GTNH 제작 알림 • 감시 중";craft.pos=offset;craft.created=new DateTime(stamp,DateTimeKind.Utc);
    initialHide=hidden;
   }
   Note("업데이트 완료 • "+current.ToString(3));
  }
  else if(Array.IndexOf(Environment.GetCommandLineArgs(),"--tray")>=0 && Configured){
   try{var handle=Handle;MonitorLog();initialHide=true;}catch{Note("자동 감시 시작 실패. 로그 경로를 확인하세요.");}
  }
  Lock(false);Render();
 }
 static bool ValidHook(string url){
  return url.Length<=512 && Regex.IsMatch(url,@"^https://(?:canary\.|ptb\.)?discord(?:app)?\.com/api/(?:v[0-9]+/)?webhooks/[0-9]+/[A-Za-z0-9_-]+\z");
 }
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
 async Task<string> Send(string msg){
  try{
#if UPDATE_TEST
   await Task.Yield();return simulatedFailure?"HTTP 404":null;
#else
   var json=new JavaScriptSerializer().Serialize(new{username="GTNH • AE2",avatar_url=AvatarUrl,content=msg,allowed_mentions=new{parse=new string[0]},flags=4});
   for(int i=0;i<3;i++){
    using(var body=new StringContent(json,Encoding.UTF8,"application/json"))
    using(var r=await client.PostAsync(activeHook+"?wait=true",body)){
     int code=(int)r.StatusCode;
     if(r.IsSuccessStatusCode)return null;
     if(i<2&&(code==429||code>=500)){await Task.Delay(3000*(i+1));continue;}
     string reason=code==404?"웹후크를 찾을 수 없습니다. URL을 다시 복사하세요.":code==401?"웹후크 인증 실패":code==403?"접근 거부":code==429?"요청 제한. 잠시 후 다시 시도하세요.":code>=500?"서버 오류":"웹후크와 채널을 확인하세요.";
     return "HTTP "+code+" · "+reason;
    }
   }
   return "응답을 확인하세요.";
#endif
  }catch(Exception ex){return Diagnose(ex);}
 }
#if UPDATE_TEST
 bool simulatedFailure;
 // CI only. No external connections or real settings.
 async void TestUpgrade(bool child){
  try{
   updates.Stop();automatic=false;
   var dir=Path.GetDirectoryName(exePath);
   var logPath=Path.Combine(dir,"latest.log");
   if(!child){
    if(Craft.Parse("[20:21:32] [Client thread/INFO] [minecraft/GuiNewChat]: [CHAT] Crafting of 24 * 회로 finished in 1s.")==null ||
       Craft.Parse("[CHAT] <player> [CHAT] Crafting of 24 * Spam finished in 1s.")!=null ||
       ValidHook("https://discord.com.example.org/api/webhooks/123/test")||
       AllowedAsset(new Uri("http://github.com/"))||AllowedAsset(new Uri("https://github.com.example.org/")))throw new Exception("Filters");
    UpdateShortcut(exePath);
    File.WriteAllText(logPath,"history\n");
    start.PerformClick();
    if(!configuring)throw new Exception("First run");
    auto.Checked=true;
    path.Text=logPath;hook.Text="https://discord.com/api/webhooks/123/test";
    start.PerformClick();
    if(!watching)throw new Exception("Monitor did not start");
    timer.Stop();
    Settings(true);hook.Text="invalid";Settings(false);
    if(!Configured||hook.Text!=activeHook||!watching)throw new Exception("Settings cancel");
    var testEntry=CraftEntry(Craft.Parse("[CHAT] Crafting of 1024 * Cosmic Neutronium Ingot finished in 1s."));
    simulatedFailure=true;await Deliver(testEntry);
    using(var screen=new Bitmap(feed.Width,feed.Height))feed.DrawToBitmap(screen,feed.ClientRectangle);
    if(testEntry.error==null||retryBoxes.Count!=1)throw new Exception("Retry control");
    simulatedFailure=false;await Deliver(testEntry);
    if(testEntry.error!=null)throw new Exception("Retry failed");
    Search(true);query.Text="cosmic";if(rows.Count!=1)throw new Exception("Search match");
    query.Text="unmatched";if(rows.Count!=0)throw new Exception("Search miss");
    Search(false);
    AddEntry(new string('X',360));
    if(rows[rows.Count-1].Item3<=Font.Height)throw new Exception("Long item wrapping");
    Hide();
    File.AppendAllText(logPath,"[CHAT] Crafting of 2 * Circuit finished in 2s.\n");
    var b=File.ReadAllBytes(Path.Combine(dir,"next.bin"));
    string digest;
    using(var h=SHA256.Create())digest="sha256:"+BitConverter.ToString(h.ComputeHash(b)).Replace("-","");
    try{Install(b,"sha256:bad",current);throw new Exception("Bad checksum accepted");}catch(InvalidDataException){}
    Install(b,digest,System.Reflection.AssemblyName.GetAssemblyName(Path.Combine(dir,"next.bin")).Version);
   }else{
    timer.Stop();
    if(Path.GetFileName(exePath)!=DisplayName+".exe"||!File.Exists(exePath)||File.Exists(Path.Combine(dir,"AE2Discord.exe")))throw new Exception("File rename: "+exePath+"; files="+string.Join(",",Directory.GetFiles(dir)));
    var startupPath=ShortcutTarget();
    if(!string.Equals(startupPath,exePath,StringComparison.OrdinalIgnoreCase))throw new Exception("Shortcut rename");
    var alerts=craft.Read(logPath);
    if(!watching||!hidden||Visible||alerts.Count!=1||!alerts[0].Contains("Circuit")||craft.Read(logPath).Count!=0)throw new Exception("Resume");
    await Task.Delay(2300);
    if(File.Exists(oldFile)||Directory.GetFiles(dir,"*.tmp").Length>0)throw new Exception("Cleanup");
    File.WriteAllText(Path.Combine(dir,"passed.txt"),current.ToString());
    quitting=true;Close();
   }
  }catch(Exception e){File.WriteAllText(Path.Combine(Path.GetDirectoryName(exePath),"failed.txt"),e.ToString());Environment.Exit(1);}
 }
#endif
 [STAThread]public static void Main(string[] args){
  System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.SystemDefault;
  System.Net.ServicePointManager.Expect100Continue=false;
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  bool upgrade=args.Length>0&&args[0]=="--upgrade";
  App app=null;
  using(var single=new System.Threading.Mutex(false,@"Local\GTNH-AE2-Discord-12")){
   if(upgrade){
    if(!ReadHandoff(args))return;
    try{
     using(var started=System.Threading.EventWaitHandle.OpenExisting(Prefix(args[1])+"-started"))
     using(var go=System.Threading.EventWaitHandle.OpenExisting(Prefix(args[1])+"-go")){
      app=new App();started.Set();
      if(!go.WaitOne(20000)){app.tray.Dispose();return;}
     }
    }catch{return;}
   }
   bool acquired;
   try{acquired=single.WaitOne(upgrade?20000:0);}catch(System.Threading.AbandonedMutexException){acquired=true;}
   if(!acquired){
    if(args.Length==0)MessageBox.Show("이미 실행 중입니다. 트레이 아이콘을 확인하세요.");
    return;
   }
   try{
    if(app==null)app=new App();
#if UPDATE_TEST
    if(upgrade){System.Threading.Thread.Sleep(500);app.RenameDefault();}
#else
    if(upgrade)System.Threading.Thread.Sleep(500);
    app.RenameDefault();
#endif
    if(upgrade)app.Cleanup();
#if UPDATE_TEST
    var t=new Timer{Interval=150};t.Tick+=(s,e)=>{t.Stop();app.TestUpgrade(upgrade);};t.Start();
#endif
    Application.Run(app);
   }finally{single.ReleaseMutex();}
  }
 }
}
