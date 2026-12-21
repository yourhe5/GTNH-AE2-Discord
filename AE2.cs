using Dict=System.Collections.Generic.Dictionary<string,object>;
using SocketClient=System.Net.WebSockets.ClientWebSocket;
using Cancel=System.Threading.CancellationToken;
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
[assembly: System.Reflection.AssemblyVersion("2.3.1.0")]
[assembly: System.Reflection.AssemblyTitle("GTNH 제작 알림")]
[assembly: System.Reflection.AssemblyProduct("GTNH 제작 알림")]
[assembly: System.Reflection.AssemblyDescription("GTNH AE2 자동 제작 완료 알림")]
public class Craft {
 static bool UnsafeText(string line){
  return string.IsNullOrEmpty(line)||line.Length>8192||
   Regex.IsMatch(line.TrimEnd('\r'),@"[\x00-\x08\x0a-\x1f\x7f\u202a-\u202e\u2066-\u2069]|://|www\.|discord\.gg/|/api/(?:v\d+/)?webhooks/",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 }
 public static string Parse(string line){
  if(UnsafeText(line))return null;
  line=line.TrimEnd('\r');
  var m=Regex.Match(Regex.Replace(line,"§[0-9a-fklmnor]","",RegexOptions.IgnoreCase),@"^(?:\[[^\]\r\n]{1,128}\]\s*){0,5}(?::\s*)?\[CHAT\]\s*(?:\[AE2\]\s*)?Crafting of\s+([\d,]{1,30})\s*[*×x]\s*(.{1,400}?)\s+finished in\s+(.{1,80}?)\.?\s*$",RegexOptions.IgnoreCase);
  if(!m.Success)return null;
  return "✅ **AE2 제작 완료**\n"+m.Groups[2].Value+" × "+m.Groups[1].Value+"\n소요 시간  "+m.Groups[3].Value;
 }
 // Only recognize game-generated lines. Never relay raw log lines or host addresses.
 static readonly Regex logPrefix=new Regex(@"^(?:\[[^\]\r\n]{1,128}\]\s*){1,5}:\s*(.*)$");
 static readonly Regex power=new Regex(@"^(?<name>[^<>\r\n]{1,140}?) at (?<coord>[^<>\r\n]{1,95}?) in (?<dim>[^<>\r\n]{1,60}?) powerfailed [\d,]+ times? .{1,70} ago[.!]?$",RegexOptions.IgnoreCase);
 public static string Alert(string line){
  if(UnsafeText(line))return null;
  string s=Regex.Replace(line.TrimEnd('\r'),"§[0-9a-fklmnor]","",RegexOptions.IgnoreCase);
  var p=logPrefix.Match(s);
  if(p.Success)s=p.Groups[1].Value;
  if(s.StartsWith("[CHAT] ")){
   string chat=s.Substring(7).Trim();
   if(chat.StartsWith("- ")||chat.StartsWith("<")||chat.Contains("[CHAT]"))return null;
   var m=power.Match(chat);
   if(m.Success){
    var nums=Regex.Matches(m.Groups["coord"].Value,@"-?\d[\d,]*");
    if(nums.Count!=3)return null;
    return "P\u001f"+m.Groups["name"].Value+"\u001f"+m.Groups["coord"].Value+" · "+m.Groups["dim"].Value;
   }
   if(Regex.IsMatch(chat,@"^(?:\[GT(?:5U)?\] )?Power ?Fail(?:ure)?[!.]?$",RegexOptions.IgnoreCase))
    return "P\u001f전력 부족\u001f기계 정보 없음";
   return null;
  }
  if(!p.Success||line.Contains("[CHAT]"))return null;
  if(Regex.IsMatch(s,@"^(?:\[[^\]]+\] )?Client side (?:modded|vanilla) connection established\b|^Connecting to .+, \d+$",RegexOptions.IgnoreCase))return "C";
  if(Regex.IsMatch(s,@"^(?:\[[^\]]+\] )?(?:Client side (?:modded|vanilla) connection closed|Disconnected from (?:the )?server|Lost connection to (?:the )?server|Connection lost|Disconnected:|Connection closed by remote host|Server disconnected|Kicked from server|Failed to connect to the server)(?:\b|\s|$)",RegexOptions.IgnoreCase))return "D";
  if(Regex.IsMatch(s,@"^(?:Reported exception thrown!|Unreported exception thrown!|#@!@# Game crashed!|Minecraft has crashed!|This crash report has been saved to:|Crash report saved to:)",RegexOptions.IgnoreCase))return "X";
  if(Regex.IsMatch(s,@"^(?:Stopping!|Stopping game!|Shutting down Minecraft[.!]?)\s*$",RegexOptions.IgnoreCase))return "Q";
  return null;
 }
 readonly Dictionary<string,DateTime> recent=new Dictionary<string,DateTime>();
 public bool Allow(string msg,DateTime now){
  if(msg=="C"){recent.Remove("D");recent.Remove("exit");return false;}
  if(msg.StartsWith("✅"))return true;
  string key=msg.StartsWith("P\u001f")?msg.Substring(msg.LastIndexOf('\u001f')):msg=="D"?"D":"exit";
  DateTime until;
  if(recent.TryGetValue(key,out until)&&until>now)return false;
  if(recent.Count>=1024)recent.Clear();
  recent[key]=now.AddSeconds(msg=="D"?30:60);return true;
 }
 // A held writer handle is evidence of a live log. Silence alone is never an exit.
 bool writer,ended;
 DateTime released;
 public bool WriterEnded(bool held,DateTime now){
  if(held){writer=true;released=default(DateTime);if(ended)recent.Remove("exit");ended=false;return false;}
  if(!writer||ended)return false;
  if(released==default(DateTime))released=now;
  if((now-released).TotalSeconds<15)return false;
  ended=true;return true;
 }
 DateTime nextPoll;
 public bool PollClosed(string path){
  var now=DateTime.UtcNow;
  if(now<nextPoll||Environment.OSVersion.Platform!=PlatformID.Win32NT)return false;
  nextPoll=now.AddSeconds(3);
  try{using(var f=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))return WriterEnded(false,now);}
  catch(IOException e){if((e.HResult&65535)==32)WriterEnded(true,now);}
  catch(UnauthorizedAccessException){}
  return false;
 }
 public long pos; public DateTime created;
 public void Begin(string path){
  var f=new FileInfo(path);created=f.CreationTimeUtc;pos=f.Length;
 }
 // AE2's logged stack size counts intermediate steps, not the requested output.
 static readonly Regex completed=new Regex(@"^(?:\[[^\]\r\n]{1,90}\]\s*)?\[Server thread/INFO\]\s*(?:\[AE2:S(?:/[^\]\r\n]{0,60})?\])?\s*:\s*Completed job for ([^\r\n]{1,500})\.\s*$",RegexOptions.IgnoreCase);
 public static string ServerDone(string line){
  if(UnsafeText(line)||line.Length>2048||line.Contains("[CHAT]"))return null;
  var m=completed.Match(line);
  if(!m.Success)return null;
  var item=Regex.Match(m.Groups[1].Value,@"^(?:-?\d+x)?([A-Za-z][A-Za-z0-9.:_/-]{0,85})(?:@([0-9]{1,9}))?$");
  if(!item.Success||item.Groups[1].Value.Contains("FluidStack"))return "AE2 작업";
  return item.Groups[1].Value+(item.Groups[2].Success?" #"+item.Groups[2].Value:"");
 }
 public List<string> Read(string path,bool server=false){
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
    if(line.Length>8192||line.Length==0)continue;
    if(server){string done=ServerDone(line);if(done!=null)list.Add(done);continue;}
    string msg=line.Contains("[CHAT]")?Parse(line):null;
    if(msg==null)msg=Alert(line);
    if(msg!=null&&Allow(msg,DateTime.UtcNow))list.Add(msg);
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
 readonly Button updateNow=new Button(),find=new Button(),gear=new Button(),edit=new Button();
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
  public string source; public string body,details="",payload,error;
  public bool sending,testOnly;
  public int kind;
  public string item,count,elapsed;
  public Bitmap icon;
 }
 // Exact English item labels mapped to pinned upstream GTNH textures.
 static readonly Dictionary<string,string> sprites=Catalog();
 static Dictionary<string,string> Catalog(){
  var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  const string gt="https://raw.githubusercontent.com/GTNewHorizons/GT5-Unofficial/280266dc81bd7dabefa0f0fb4fc7b20bbaae172b/src/main/resources/assets/gregtech/textures/items/gt.metaitem.";
  const string av="https://raw.githubusercontent.com/GTNewHorizons/Avaritia/07843654fdb1668709cd119aff63925166ed8010/src/main/resources/assets/avaritia/textures/items/resource_";
  foreach(string line in @"Copper GT Credit|01/0
Cupronickel GT Credit|01/1
Silver GT Credit|01/2
Gold GT Credit|01/3
Platinum GT Credit|01/4
Osmium GT Credit|01/5
Naquadah GT Credit|01/6
Neutronium GT Credit|01/7
Ancient Gold Coin|01/8
Doge Coin|01/9
Chocolate Coin|01/10
Iron Minecart Wheels|01/100
Steel Minecart Wheels|01/101
Compressed Fireclay|01/110
Firebrick|01/111
Empty Shape Plate|01/300
Mold (Plate)|01/301
Mold (Casing)|01/302
Mold (Gear)|01/303
Mold (Coinage)|01/304
Mold (Bottle)|01/305
Mold (Ingot)|01/306
Mold (Ball)|01/307
Mold (Block)|01/308
Mold (Nuggets)|01/309
Mold (Buns)|01/310
Mold (Bread)|01/311
Mold (Baguette)|01/312
Mold (Cylinder)|01/313
Mold (Anvil)|01/314
Mold (Name)|01/315
Mold (Arrow Head)|01/316
Mold (Small Gear)|01/317
Mold (Rod)|01/318
Mold (Bolt)|01/319
Mold (Round)|01/320
Mold (Screw)|01/321
Mold (Ring)|01/322
Mold (Long Rod)|01/323
Mold (Rotor)|01/324
Mold (Turbine Blade)|01/325
Mold (Tiny Pipe)|01/326
Mold (Small Pipe)|01/327
Mold (Normal Pipe)|01/328
Mold (Large Pipe)|01/329
Mold (Huge Pipe)|01/330
Mold (Drill Head)|01/331
Slicer Blade (Flat)|01/398
Slicer Blade (Stripes)|01/399
Empty Plastic Fuel Can|01/400
Plastic Fuel Can|01/401
Empty Spray Can|01/402
Empty Thermos Can|01/404
Large Steel Fluid Cell|01/405
Large Tungstensteel Fluid Cell|01/406
Large Aluminium Fluid Cell|01/407
Large Stainless Steel Fluid Cell|01/408
Large Titanium Fluid Cell|01/409
Large Rhodium-Plated Palladium Fluid Cell|01/410
Large Iridium Fluid Cell|01/411
Large Osmium Fluid Cell|01/412
Large Neutronium Fluid Cell|01/413
Empty Spray Can Solvent Canister|01/467
Match|01/471
Match Box|01/472
Match Box (Full)|01/473
Lighter (Empty)|01/474
Lighter|01/475
Lighter (Full)|01/476
Platinum Lighter (Empty)|01/477
Platinum Lighter|01/478
Platinum Lighter (Full)|01/479
Heavy Duty Alloy Ingot T1|01/462
Heavy Duty Alloy Ingot T2|01/463
Heavy Duty Alloy Ingot T3|01/464
Iridium Alloy Ingot|01/480
Printed Pages|01/481
Magic Paper|01/482
Enchanted Page|01/483
Enchanted Pages|01/484
Punch Card|01/485
Punched Card|01/486
Schematic|01/490
Schematic (Crafting)|01/491
Schematic (1x1)|01/495
Schematic (2x2)|01/496
Schematic (3x3)|01/497
Schematic (Dusts)|01/498
Schematic (Small Dusts)|01/492
Small Battery Hull|01/500
Medium Battery Hull|01/501
Large Battery Hull|01/502
Tantalum Capacitor|01/499
Small Acid Battery|01/510
Small Mercury Battery|01/511
Small Cadmium Battery|01/517
Small Lithium Battery|01/518
Small Sodium Battery|01/519
Medium Acid Battery|01/520
Medium Mercury Battery|01/521
Medium Cadmium Battery|01/527
Medium Lithium Battery|01/528
Medium Sodium Battery|01/529
Large Acid Battery|01/530
Large Mercury Battery|01/531
Large Cadmium Battery|01/537
Large Lithium Battery|01/538
Large Sodium Battery|01/539
Lapotronic Energy Orb|01/597
Zero Point Module|01/598
Lapotronic Energy Orb Cluster|01/599
Ultimate Battery|01/605
Really Ultimate Battery|01/609
Energy Module|01/736
Energy Cluster|01/737
Electric Motor (LV)|01/600
Electric Motor (MV)|01/601
Electric Motor (HV)|01/602
Electric Motor (EV)|01/603
Electric Motor (IV)|01/604
Electric Motor (LuV)|01/606
Electric Motor (ZPM)|01/607
Electric Motor (UV)|01/608
Electric Motor (UHV)|01/596
Electric Motor (UEV)|01/595
Electric Motor (UIV)|01/17
Electric Motor (UMV)|01/18
Electric Motor (UXV)|01/19
Electric Motor (MAX)|01/20
Giga Chad Token|01/416
Electric Piston (LV)|01/640
Electric Piston (MV)|01/641
Electric Piston (HV)|01/642
Electric Piston (EV)|01/643
Electric Piston (IV)|01/644
Electric Piston (LuV)|01/645
Electric Piston (ZPM)|01/646
Electric Piston (UV)|01/647
Electric Piston (UHV)|01/648
Electric Piston (UEV)|01/649
Electric Piston (UIV)|01/21
Electric Piston (UMV)|01/22
Electric Piston (UXV)|01/23
Electric Piston (MAX)|01/24
Electric Pump (LV)|01/610
Electric Pump (MV)|01/611
Electric Pump (HV)|01/612
Electric Pump (EV)|01/613
Electric Pump (IV)|01/614
Electric Pump (LuV)|01/615
Electric Pump (ZPM)|01/616
Electric Pump (UV)|01/617
Electric Pump (UHV)|01/618
Electric Pump (UEV)|01/619
Electric Pump (UIV)|01/25
Electric Pump (UMV)|01/26
Electric Pump (UXV)|01/27
Electric Pump (MAX)|01/28
Steam Valve (LV)|01/620
Steam Valve (MV)|01/621
Steam Valve (HV)|01/622
Steam Valve (EV)|01/623
Steam Valve (IV)|01/624
Fluid Regulator (LV)|01/660
Fluid Regulator (MV)|01/661
Fluid Regulator (HV)|01/662
Fluid Regulator (EV)|01/663
Fluid Regulator (IV)|01/664
Fluid Regulator (LuV)|01/665
Fluid Regulator (ZPM)|01/666
Fluid Regulator (UV)|01/667
Fluid Regulator (UHV)|01/49
Fluid Regulator (UEV)|01/50
Fluid Regulator (UIV)|01/51
Fluid Regulator (UMV)|01/52
Fluid Regulator (UXV)|01/53
Fluid Regulator (MAX)|01/54
Fluid Filter Cover|01/669
Filtered Conveyor Cover (Export)|01/270
Filtered Conveyor Cover (Import)|01/271
Item Filter Cover|01/273
Fluid Limiter Cover|01/272
Conveyor Module (LV)|01/630
Conveyor Module (MV)|01/631
Conveyor Module (HV)|01/632
Conveyor Module (EV)|01/633
Conveyor Module (IV)|01/634
Conveyor Module (LuV)|01/635
Conveyor Module (ZPM)|01/636
Conveyor Module (UV)|01/637
Conveyor Module (UHV)|01/638
Conveyor Module (UEV)|01/639
Conveyor Module (UIV)|01/29
Conveyor Module (UMV)|01/30
Conveyor Module (UXV)|01/31
Conveyor Module (MAX)|01/32
Robot Arm (LV)|01/650
Robot Arm (MV)|01/651
Robot Arm (HV)|01/652
Robot Arm (EV)|01/653
Robot Arm (IV)|01/654
Robot Arm (LuV)|01/655
Robot Arm (ZPM)|01/656
Robot Arm (UV)|01/657
Robot Arm (UHV)|01/658
Robot Arm (UEV)|01/659
Robot Arm (UIV)|01/33
Robot Arm (UMV)|01/34
Robot Arm (UXV)|01/35
Robot Arm (MAX)|01/36
Quantum Eye|01/724
Quantum Star|01/725
Gravi Star|01/726
Emitter (LV)|01/680
Emitter (MV)|01/681
Emitter (HV)|01/682
Emitter (EV)|01/683
Emitter (IV)|01/684
Emitter (LuV)|01/685
Emitter (ZPM)|01/686
Emitter (UV)|01/687
Emitter (UHV)|01/688
Emitter (UEV)|01/689
Emitter (UIV)|01/37
Emitter (UMV)|01/38
Emitter (UXV)|01/39
Emitter (MAX)|01/40
Sensor (LV)|01/690
Sensor (MV)|01/691
Sensor (HV)|01/692
Sensor (EV)|01/693
Sensor (IV)|01/694
Sensor (LuV)|01/695
Sensor (ZPM)|01/696
Sensor (UV)|01/697
Sensor (UHV)|01/698
Sensor (UEV)|01/699
Sensor (UIV)|01/41
Sensor (UMV)|01/42
Sensor (UXV)|01/43
Sensor (MAX)|01/44
Field Generator (LV)|01/670
Field Generator (MV)|01/671
Field Generator (HV)|01/672
Field Generator (EV)|01/673
Field Generator (IV)|01/674
Field Generator (LuV)|01/675
Field Generator (ZPM)|01/676
Field Generator (UV)|01/677
Field Generator (UHV)|01/678
Field Generator (UEV)|01/679
Field Generator (UIV)|01/45
Field Generator (UMV)|01/46
Field Generator (UXV)|01/47
Field Generator (MAX)|01/48
Hyper-Stable Self-Healing Adhesive|01/427
Superconductor Rare-Earth Composite|01/428
Black Body Naquadria Supersolid|01/429
Vacuum Tube|01/700
Integrated Logic Circuit|01/701
Good Electronic Circuit|01/702
Processor Assembly|01/703
Workstation|01/704
Mainframe|01/705
Nano Mainframe|01/706
Data Orb|01/707
Cover Copy/Paste tool|01/709
Coated Circuit Board|01/710
Epoxy Circuit Board|01/711
Multilayer Fiber-Reinforced Circuit Board|01/712
Engraved Crystal Chip|01/713
Engraved Lapotron Chip|01/714
Living Crystal Chip|01/668
Diode|01/715
Resistor|01/716
Transistor|01/717
Capacitor|01/718
Phenolic Circuit Board|01/719
Fiber-Reinforced Circuit Board|01/720
Diamond Sawblade|01/721
Diamond Grinding Head|01/722
Tungsten Grinding Head|01/723
Lock Upgrade|01/728
Item Filter|01/729
Machine Controller Cover|01/730
Activity Detector Cover|01/731
Fluid Detector Cover|01/732
Item Detector Cover|01/733
Energy Detector Cover|01/734
Player Detector Cover|01/735
Fluid Storage Monitor Cover|01/577
Basic Item Holder|01/380
Good Item Holder|01/381
Advanced Item Holder|01/382
Debug Wireless Energy Cover|01/397
Computer Monitor Cover|01/740
Crafting Table Cover|01/744
Drain Module Cover|01/745
Shutter Module Cover|01/749
Solar Panel|01/750
Solar Panel (8V)|01/751
Solar Panel (LV)|01/752
Solar Panel (MV)|01/753
Solar Panel (HV)|01/754
Solar Panel (EV)|01/755
Solar Panel (IV)|01/756
Solar Panel (LuV)|01/757
Solar Panel (ZPM)|01/758
Solar Panel (UV)|01/759
Debug Scanner|01/761
Portable Scanner|01/762
GregTech Sensor Kit|01/763
BrainTech Aerospace Advanced Reinforced Duct Tape FAL-84|01/764
Mc Guffium 239|01/765
Redstone Transmitter|01/741
Redstone Receiver|01/746
Wireless Machine Controller Cover|01/747
Advanced Wireless Machine Controller Cover|01/760
Needs Maintenance Cover|01/748
Steam Regulator (LV)|01/332
Steam Regulator (MV)|01/333
Steam Regulator (HV)|01/334
Steam Regulator (EV)|01/335
Steam Regulator (IV)|01/336
Black Hole Seed|01/418
Black Hole Collapser|01/419
Superstable Black Hole Seed|01/420
Supermassive Black Hole Seed|01/421
Wetware Lifesupport Circuit Board|03/6
Plastic Circuit Board|03/7
Bio Circuit Board|03/8
SMD Resistor|03/11
Glass Tube|03/12
Small Coil|03/14
SMD Diode|03/16
SMD Transistor|03/18
SMD Capacitor|03/20
Glass Fiber|03/21
Petri Dish|03/22
Reinforced Glass Tube|03/23
Advanced SMD Resistor|03/24
Advanced SMD Diode|03/25
Advanced SMD Transistor|03/26
Advanced SMD Capacitor|03/27
Optical SMD Resistor|03/178
Optical SMD Diode|03/179
Optical SMD Transistor|03/180
Optical SMD Capacitor|03/181
SMD Inductor|03/182
Advanced SMD Inductor|03/183
Optical SMD Inductor|03/184
Monocrystalline Silicon Boule|03/30
Phosphorus doped Monocrystalline Silicon Boule|03/31
Naquadah doped Monocrystalline Silicon Boule|03/32
Europium doped Monocrystalline Silicon Boule|03/150
Americium doped Monocrystalline Silicon Boule|03/152
Optically Enriched Crystalline Boule|03/721
Wafer|03/33
Phosphorus doped Wafer|03/34
Naquadah doped Wafer|03/35
Europium doped Wafer|03/151
Americium doped Wafer|03/153
Photonically Prepared Wafer|03/722
Photonically Enhanced Wafer|03/723
Infinite Wafer|03/276
Logic IC (Wafer)|03/36
Logic IC|03/37
Random Access Memory Chip (Wafer)|03/38
Random Access Memory Chip|03/39
NAND Memory Chip (Wafer)|03/40
NAND Memory Chip|03/41
NOR Memory Chip (Wafer)|03/42
NOR Memory Chip|03/43
Central Processing Unit (Wafer)|03/44
Central Processing Unit|03/45
SoC Wafer|03/46
SoC|03/47
ASoC Wafer|03/48
ASoC|03/49
PIC Wafer|03/50
Power IC|03/51
HPIC Wafer|03/52
High Power IC|03/53
NanoCPU Wafer|03/54
Nanocomponent Central Processing Unit|03/55
QBit Wafer|03/56
QBit Processing Unit|03/57
UHPIC Wafer|03/58
Ultra High Power IC|03/59
Simple SoC Wafer|03/60
Simple SoC|03/61
ULPIC Wafer|03/62
Ultra Low Power IC|03/63
LPIC Wafer|03/64
Low Power IC|03/65
NPIC Wafer|03/160
Nano Power IC|03/161
PPIC Wafer|03/162
Piko Power IC|03/163
QPIC Wafer|03/164
Quantum Power IC|03/165
Living Bio Wafer|03/188
Living Bio Chip|03/189
Raw Advanced Crystal Chip|03/68
Raw Crystal Chip|03/69
Crystal Processing Unit|03/70
Crystal SoC|03/71
Neuro Processing Unit|03/72
Stemcells|03/73
Raw Crystal Chip Parts|03/74
Biocells|03/76
Bio Processing Unit|03/77
Raw Exposed Optical Chip|03/724
NAND Chip|03/75
Microprocessor|03/78
Integrated Processor|03/80
Good Integrated Circuit|03/79
Nano Processor|03/82
Nano Assembly|03/83
Nano Supercomputer|03/84
Quantum Processor|03/85
Quantum Assembly|03/86
Quantum Supercomputer|03/87
Quantum Mainframe|03/88
Crystal Processor|03/89
Crystal Assembly|03/96
Crystal Supercomputer|03/90
Crystal Mainframe|03/91
Wetware Processor|03/92
Wetware Assembly|03/93
Wetware Supercomputer|03/94
Wetware Mainframe|03/95
Bioware Processor|03/97
Bioware Assembly|03/98
Bioware Supercomputer|03/99
Bioware Mainframe|03/120
Circuit Board|03/100
Good Circuit Board|03/101
Advanced Circuit Board|03/102
More Advanced Circuit Board|03/103
Elite Circuit Board|03/104
Extreme Wetware Lifesupport Circuit Board|03/105
Better Circuit Board|03/106
Ultra Bio Mutated Circuit Board|03/107
Optical Circuit Board|03/728
Exotic Circuit Board|03/729
Cosmic Circuit Board|03/730
Temporally Transcendent Circuit Board|03/731
Optical Processor|03/154
Optical Assembly|03/155
Optical Supercomputer|03/156
Optical Mainframe|03/157
Exotic Processor|03/166
Exotic Assembly|03/167
Exotic Supercomputer|03/168
Exotic Mainframe|03/169
Cosmic Processor|03/170
Cosmic Assembly|03/171
Cosmic Supercomputer|03/172
Cosmic Mainframe|03/173
Temporally Transcendent Processor|03/174
Temporally Transcendent Assembly|03/175
Temporally Transcendent Supercomputer|03/176
Temporally Transcendent Mainframe|03/177
Tube Wires|03/110
Solar Panel (UHV)|03/130
Solar Panel (UEV)|03/131
Solar Panel (UIV)|03/132
Ultra Low Voltage Coil|03/140
Low Voltage Coil|03/141
Medium Voltage Coil|03/142
High Voltage Coil|03/143
Extreme Voltage Coil|03/144
Insane Voltage Coil|03/145
Ludicrous Voltage Coil|03/146
ZPM Voltage Coil|03/147
Ultimate Voltage Coil|03/148
Highly Ultimate Voltage Coil|03/149
Extremely Ultimate Voltage Coil|03/259
Insanely Ultimate Voltage Coil|03/260
Mega Ultimate Voltage Coil|03/261
Extended Mega Ultimate Voltage Coil|03/262
Maximum Voltage Coil|03/263
Gallium Arsenide Crystal|03/190
Small Gallium Arsenide Crystal|03/191
Kevlar Fiber|03/192
Woven Kevlar|03/193
Spinneret|03/194
Upgrade Frame|03/199
Acceleration Upgrade x2|03/200
Acceleration Upgrade x4|03/201
Acceleration Upgrade x8|03/202
Acceleration Upgrade x16|03/203
Acceleration Upgrade x32|03/204
Acceleration Upgrade x64|03/205
Acceleration Upgrade x128|03/206
Acceleration Upgrade x256|03/207
Upgraded Acceleration Upgrade x256|03/208
Production Upgrade|03/209
Plains Emulation Upgrade|03/210
Light Upgrade|03/211
Flowering Upgrade|03/212
Winter Emulation Upgrade|03/213
Dryer Upgrade|03/214
Automation Upgrade|03/215
Humidifier Upgrade|03/216
HELL Emulation Upgrade|03/217
Pollen Scrubber Upgrade|03/218
Desert Emulation Upgrade|03/219
Cooler Upgrade|03/220
Lifespan Upgrade|03/221
Seal Upgrade|03/222
Genetic Stabilizer Upgrade|03/223
Jungle Emulation Upgrade|03/224
Territory Upgrade|03/225
Ocean Emulation Upgrade|03/226
Open Sky Upgrade|03/227
Heater Upgrade|03/228
Sieve Upgrade|03/229
Night Upgrade|03/231
Nuclear Star|03/230
Pseudo Star|03/264
Metrics Transmitter Cover|03/232
Activated Carbon Filter Mesh|03/233
Empty Quark Release Catalyst Housing|03/234
Up Quark Releasing Catalyst|03/235
Down Quark Releasing Catalyst|03/236
Strange Quark Releasing Catalyst|03/237
Charm Quark Releasing Catalyst|03/238
Bottom Quark Releasing Catalyst|03/239
Top Quark Releasing Catalyst|03/240
Unaligned Quark Releasing Catalyst|03/241
Optical CPU Containment Housing|03/727
Optically Perfected CPU|03/726
Optically Compatible Memory|03/725
Timepiece|03/757
Transdimensional Alignment Matrix|03/758
Thermal Superconductor|03/759
Relativistic Heat Capacitor|03/760
Phononic Seed Crystal|03/761
Harmonic Compound|03/762
Heavy Hellish Mud|03/242
Netherite Scrap Seed|03/243
Brittle Netherite Scrap|03/244
Netherite Nanoparticles|03/245
Intensely Bonded Netherite Nanoparticles|03/246
Hot Netherite Scrap|03/247
Beryllium Shielding Plate|03/255
Alumina Support Ring|03/253
Raw Alumina Support Ring|03/254
Prismarine Precipitate|03/248
Dim Prismarine|03/265
Prismatic Crystal|03/249
Radiation-Proof Prismatic Naquadah Composite Sheet|03/250
Naquarite Universal Insulator Foil|03/251
Manafly|03/252
Basic Armor Chip|03/256
Advanced Armor Chip|03/257
Exotic Armor Chip|03/258
Stable Baryon Containment Unit|03/300
Stable Lepton Containment Unit|03/301
Stable Meson Containment Unit|03/302
Stable Boson Containment Unit|03/303
Stable Empty Containment Unit|03/304
Basic Electronic Circuit|03/305
Advanced Integrated Circuit|03/306
FPIC Wafer|03/266
Femto Power IC|03/267
APIC Wafer|03/268
Atto Power IC|03/269
ZPIC Wafer|03/270
Zepto Power IC|03/271
YPIC Wafer|03/272
Yocto Power IC|03/273
PlPIC Wafer|03/274
Planck Power IC|03/275
Gravitational Lens|03/277
Calabi-Yau Manifold|03/278
Raw Manifold Bud|03/279
Blossoming Manifold Bud|03/280
Pulsating Microcosmic Wire Strands|03/281
Unbound Microcosmic Wire Strands|03/282
Macrocosmic Wire Strands|03/283
Isolated Macrocosmic Wire Strands|03/284
Lost Quantum Mainframe Rack|03/285
Realized Quantum Mainframe Rack|03/286".Split('\n')){
   var v=line.Trim().Split('|');if(v.Length==2)map[v[0]]=gt+v[1]+".png";
  }
  map["Cosmic Neutronium Ingot"]=av+"neutronium_ingot_clean.png";
  map["Crystal Matrix Ingot"]=av+"crystal_matrix_ingot.png";
  map["Cosmic Neutronium Nugget"]=av+"neutron_nugget.png";
  map["Pile of Cosmic Neutrons"]=av+"neutron_pile.png";
  map["Neutronium Gear"]=av+"neutronium_gear.png";
  map["Infinity Ingot"]=av+"infinity_ingot.png";
  map["Infinity Catalyst"]=av+"infinity_catalyst.png";
  return map;
 }
 static string ItemUrl(string name){
  string url;return sprites.TryGetValue(name.Trim().Trim('[',']'),out url)?url:null;
 }
 readonly HttpClient art=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(3),MaxResponseContentBufferSize=131072};
 readonly Dictionary<string,Bitmap> cache=new Dictionary<string,Bitmap>();
 static Bitmap Frame(byte[] bytes){
  if(bytes.Length<32||BitConverter.ToUInt32(bytes,0)!=0x474e5089||bytes[16]!=0||bytes[17]!=0||bytes[18]!=0||bytes[19]<8||bytes[19]>64||bytes[20]!=0||bytes[21]!=0||bytes[22]>16)return null;
  using(var stream=new MemoryStream(bytes))
  using(var original=new Bitmap(stream)){
   if(original.Height<original.Width)return null;
   var image=new Bitmap(48,48);
   using(var g=Graphics.FromImage(image)){
    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
    g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
    g.DrawImage(original,new Rectangle(0,0,48,48),0,0,original.Width,original.Width,GraphicsUnit.Pixel);
   }
   return image;
  }
 }
 async Task<Bitmap> LoadIcon(string name){
  var url=ItemUrl(name);if(url==null)return null;
  Bitmap image;
  if(cache.TryGetValue(url,out image))return image;
#if !UPDATE_TEST
  try{
   var bytes=await art.GetByteArrayAsync(url);
   if(closing)return null;
   image=Frame(bytes);
   if(image!=null)cache[url]=image;
   return image;
  }catch{return null;}
#else
  await Task.Yield();return null;
#endif
 }
 static string Limited(string text){
  if(text.Length<=256)return text;
  return text.Substring(0,char.IsHighSurrogate(text[254])?254:255)+"…";
 }
 static object Field(string key,string text){return new{name=key,value=text,inline=true};}
 static string Embed(Entry x,bool image){
  string author=x.item??x.body;
  var fields=new List<object>();
  if(x.item!=null){
   fields.Add(Field("제작 수량",x.count));fields.Add(Field("소요 시간",x.elapsed));
   if(author.Length>256)fields.Add(Field("전체 이름",author));
  }else if(x.details.Length>0)fields.Add(Field(x.kind==1?"위치":"상태",x.details));
  int[] colors={0x50c897,0xf05f61,0xf39b52,0x8099dd,0xe25676,0x50c897};
  string[] labels={"AE2 제작 완료","Power Fail","서버 연결","게임 종료","비정상 종료","서버 로그"};
  object by=image?(object)new{name=Limited(author),icon_url="attachment://item.png"}:new{name=Limited(author)};
  var embed=new{author=by,color=colors[x.kind],fields=fields.ToArray(),footer=new{text=(x.testOnly?"테스트 · ":"")+labels[x.kind]+"  ·  "+x.time.ToString("HH:mm:ss")}};
  return new JavaScriptSerializer().Serialize(new{username="GTNH • AE2",avatar_url=AvatarUrl,embeds=new[]{embed},allowed_mentions=new{parse=new string[0]}});
 }
 static HttpContent RequestBody(Entry x,bool attach){
  var body=new StringContent(Embed(x,attach),Encoding.UTF8,"application/json");
  if(!attach)return body;
  var multi=new MultipartFormDataContent();
  multi.Add(body,"payload_json");
  using(var ms=new MemoryStream()){
   x.icon.Save(ms,System.Drawing.Imaging.ImageFormat.Png);
   var image=new ByteArrayContent(ms.ToArray());
   image.Headers.ContentType=new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
   multi.Add(image,"files[0]","item.png");
  }
  return multi;
 }
 readonly CheckBox[] alerts={new CheckBox(),new CheckBox(),new CheckBox(),new CheckBox(),new CheckBox()};
 string flags="11111";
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
   int ht=x.item!=null?Math.Max(23,Measure(x.item+" × "+x.count,Font,354)):Measure(x.body,Font,455);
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
   if(x.item!=null){
    TextRenderer.DrawText(g,x.testOnly?"테스트":"제작 완료",strong,new Point(65,y+23),ink,TextFormatFlags.NoPadding);
    if(x.icon!=null)g.DrawImage(x.icon,133,y+21,22,22);
    int leftItem=x.icon==null?135:161;
    TextRenderer.DrawText(g,x.item+" × "+x.count,Font,new Rectangle(leftItem,y+23,354,r.Item3+3),ink,format);
   }else TextRenderer.DrawText(g,x.body,Font,new Rectangle(65,y+23,455,r.Item3+2),x.kind==1||x.kind==4?red:x.kind==2?C(0xffc46a):ink,format);
   int pos=y+27+r.Item3;
   if(x.payload!=null){
    string detail=x.details;
    TextRenderer.DrawText(g,detail,tiny,new Rectangle(65,pos,320,21),muted,TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
    int left=65+(detail==""?0:Math.Min(330,TextRenderer.MeasureText(detail,tiny).Width+10));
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
  var x=new Entry{source=activePath,body=body,payload=payload,details=details,sending=payload!=null};
  entries.Add(x);if(entries.Count>200)entries.RemoveAt(0);
  Render();return x;
 }
 void Note(string text){if(!closing)AddEntry(text);}
 Entry CraftEntry(string message){
  var parts=message.Split('\n');
  var split=parts[1].LastIndexOf(" × ",StringComparison.Ordinal);
  string name=parts[1].Substring(0,split).Trim().Trim('[',']');
  string count=parts[1].Substring(split+3);
  long number;
  if(long.TryParse(count.Replace(",",""),out number))count=number.ToString("N0",System.Globalization.CultureInfo.InvariantCulture);
  var x=AddEntry("제작 완료   "+name+" × "+count,message,parts[2]);
  x.item=name;x.count=count;x.elapsed=parts[2].Substring("소요 시간  ".Length);
  return x;
 }
 Entry EventEntry(string msg){
  int kind=msg.StartsWith("P\u001f")?1:msg=="D"?2:msg=="X"?4:msg=="Q"||msg=="W"?3:0;
  if(kind==0)MatchDone(msg);
  if(flags[kind==4?3:kind]!='1')return null;
  if(kind==0)return CraftEntry(msg);
  Entry x;
  if(kind==1){
   var p=msg.Split('\u001f');x=AddEntry("Power Fail · "+p[1],msg,p[2]);
  }else if(kind==2)x=AddEntry("서버 연결 끊김",msg,"연결 종료 로그 감지");
  else if(kind==4)x=AddEntry("게임 비정상 종료 징후",msg,"충돌 로그 감지");
  else if(msg=="W")x=AddEntry("게임 종료 추정",msg,"로그 기록이 끝났습니다.");
  else x=AddEntry("게임 종료",msg,"게임 종료 로그 감지");
  x.kind=kind;return x;
 }
 async Task Deliver(Entry x){
  if(closing)return;
  x.error=null;x.sending=true;Render(false);
  try{
   if(x.item!=null&&flags[4]=='1'&&x.icon==null)x.icon=await LoadIcon(x.item);
   if(!closing){Render(false);x.error=await Send(x);}
  }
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
  Place(this,heading,"제작 알림",18,6,332,36);heading.Font=caption;
  Place(this,updateNow,"업데이트 확인",360,7,114,34);
  updateNow.AccessibleName="업데이트 확인";
  tips.SetToolTip(updateNow,"현재 버전 "+current.ToString(3)+" · 새 버전이 있으면 설치 후 자동 재시작");
  updateNow.Click+=ManualUpdate;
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
  Place(prefs,auto,"로그인 시 자동 감시",20,152,233,29);
  Place(prefs,updateBox,"자동 업데이트",273,152,245,29);
  Place(prefs,new Label(),"디스코드 알림",20,184,220,25);
  string[] options={"제작 완료","Power Fail","서버 연결 끊김","게임 종료 · 충돌","아이템 아이콘"};
  for(int j=0;j<5;j++)Place(prefs,alerts[j],options[j],20+(j%3)*179,211+(j/3)*27,175,26);
  Place(prefs,hint,"",20,266,532,52);hint.Font=tiny;hint.ForeColor=muted;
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
  for(int j=0;j<5;j++)alerts[j].Checked=flags[j]=='1';
  hint.Text="GTNH 제작 알림  "+current.ToString(3)+"\nPower Fail은 게임 채팅 알림이 켜져 있어야 감지됩니다.";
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
   string selected="";foreach(var option in alerts)selected+=option.Checked?"1":"0";
   var protectedData=ProtectedData.Protect(Encoding.UTF8.GetBytes(path.Text+"\n"+url+"\n"+selected),null,DataProtectionScope.CurrentUser);
   var tmp=cfg+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    File.WriteAllBytes(tmp,protectedData);
    if(File.Exists(cfg))File.Replace(tmp,cfg,null);else File.Move(tmp,cfg);
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
   bool first=!Configured;
   activePath=path.Text;activeHook=url;flags=selected;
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
 // Only process completion markers from a deliberately selected local server log.
 readonly ToolStripMenuItem serverMenu=new ToolStripMenuItem("AE2 서버 완료 알림 · 꺼짐");
 readonly ToolStripMenuItem serverOff=new ToolStripMenuItem("서버 로그 연결 해제");
 string ServerFile{get{return Path.Combine(Path.GetDirectoryName(cfg),"server-log.dat");}}
 string serverPath="";
 Craft serverReader;
 bool serverWaiting;
 DateTime serverDeadline;
 readonly List<string> finished=new List<string>();
 void TrackServer(string file,bool save){
  if(file!=""&&(!Path.IsPathRooted(file)||file.StartsWith(@"\\")||!Regex.IsMatch(Path.GetFileName(file),@"^(latest|fml-server-latest)\.log$",RegexOptions.IgnoreCase)||string.Equals(file,activePath,StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException();
  var reader=new Craft();
  if(file!=""&&File.Exists(file))reader.Begin(file);
  if(save){
   Directory.CreateDirectory(Path.GetDirectoryName(cfg));
   if(file=="")File.Delete(ServerFile);
   else File.WriteAllBytes(ServerFile,ProtectedData.Protect(Encoding.UTF8.GetBytes(file),null,DataProtectionScope.CurrentUser));
  }
  serverPath=file;serverReader=reader;serverOff.Enabled=file!="";
  serverWaiting=false;finished.Clear();
  serverMenu.Text=file==""?"AE2 서버 완료 알림 · 꺼짐":"AE2 서버 완료 알림 · 연결";
 }
 void InitServer(ContextMenuStrip menu){
  menu.Items.Add(serverMenu);
  serverMenu.DropDownItems.Add("서버 로그 선택…",null,(s,e)=>{
   if(busy)return;
   selecting=true;
   try{
    using(var d=new OpenFileDialog{Filter="AE2 서버 로그|latest.log;fml-server-latest.log",Title="로컬 서버의 logs 폴더에서 선택"}){
     if(d.ShowDialog()!=DialogResult.OK)return;
     if(MessageBox.Show(this,"서버에서 CraftingLog를 켜야 합니다. 선택한 로그의 모든 AE2 완료 기록이 기존 디스코드 웹후크에 전송됩니다. Follow를 켜지 않은 자동 제작과 다른 플레이어의 제작도 포함됩니다. 연결할까요?","AE2 서버 완료 알림",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
     TrackServer(d.FileName,true);
     Note("서버 로그 연결 · 새 Completed job for 기록부터 감지합니다.");
    }
   }catch{Note("서버 로그 연결 실패 · 클라이언트와 다른 서버 로그를 선택하세요.");}finally{selecting=false;}
  });
  serverMenu.DropDownItems.Add(serverOff);serverOff.Enabled=false;
  serverOff.Click+=(s,e)=>{try{TrackServer("",true);}catch{Note("서버 로그 연결 해제 실패");}};
#if !UPDATE_TEST
  try{
   if(File.Exists(ServerFile))TrackServer(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(ServerFile),null,DataProtectionScope.CurrentUser)),false);
  }catch{Note("AE2 서버 로그를 다시 선택하세요.");}
#endif
 }
 Entry ServerPoll(){
  if(serverPath=="")return null;
  try{
   var batch=serverReader.Read(serverPath,true);
   if(serverWaiting){serverWaiting=false;serverMenu.Text="AE2 서버 완료 알림 · 연결";}
   if(flags[0]!='1'){finished.Clear();return null;}
   if(batch.Count>0){
    if(finished.Count==0)serverDeadline=DateTime.UtcNow.AddSeconds(8);
    finished.AddRange(batch);
    serverMenu.Text="AE2 서버 완료 알림 · 감지 "+DateTime.Now.ToString("HH:mm:ss");
   }
  }catch{
   if(!serverWaiting){serverWaiting=true;serverMenu.Text="AE2 서버 완료 알림 · 파일 대기";Note("서버 로그 연결 대기 · Follow 감시 유지");}
  }
  if(flags[0]!='1'){finished.Clear();return null;}
  if(finished.Count==0||DateTime.UtcNow<serverDeadline)return null;
  int n=finished.Count;
  var shown=finished.GetRange(0,Math.Min(7,n));
  finished.Clear();
  string detail=string.Join("\n",shown.ToArray())+(n>7?"\n외 "+(n-7)+"건":"");
  var entry=AddEntry("AE2 서버 제작 완료 · "+n+"건","server",detail);
  entry.kind=5;return entry;
 }
 void MonitorLog(){
  if(serverPath!=""){finished.Clear();if(File.Exists(serverPath))serverReader.Begin(serverPath);}
  craft=new Craft();
  if(File.Exists(activePath))craft.Begin(activePath);
  watching=true;waiting=false;Lock(false);timer.Start();
  tray.Text="GTNH 제작 알림 • 감시 중";
  Render();
 }
 public class RepoOwner {public long id {get;set;}}
 public class Repo {public RepoOwner owner {get;set;} public long id {get;set;}}
 public class Asset {public RepoOwner uploader {get;set;} public string state {get;set;} public string name {get;set;} public string digest {get;set;} public long size {get;set;}}
 public class Release {public RepoOwner author {get;set;} public string target_commitish {get;set;} public string tag_name {get;set;} public bool prerelease {get;set;} public bool draft {get;set;} public Asset[] assets {get;set;}}
 const string Origin="https://api.github.com/repos/yourhe5/GTNH-AE2-Discord";
 const string WorkflowBlob="8a8f88be43031808836371430826a42411085662";
 const long ActionsBot=41898282L;
 static bool TrustedRelease(Release r,Asset a){
  return r!=null&&!r.draft&&!r.prerelease&&r.author!=null&&r.author.id==ActionsBot&&
   Regex.IsMatch(r.target_commitish??"",@"\A[0-9a-f]{40}\z")&&a!=null&&a.name=="AE2Discord.exe"&&
   a.uploader!=null&&a.uploader.id==ActionsBot&&a.state=="uploaded"&&a.size>=1024&&a.size<=5242880&&
   Regex.IsMatch(a.digest??"",@"\Asha256:[0-9a-fA-F]{64}\z");
 }
 static bool SignedSource(Dict commit,string sha){
  var sig=Sub(Sub(commit,"commit"),"verification");
  return Str(commit,"sha")==sha&&Str(Sub(commit,"author"),"id")=="371410982"&&
   Str(sig,"verified")=="True"&&Str(sig,"reason")=="valid";
 }
 static bool FromMain(Dict run,string sha){
  return Str(run,"workflow_id")=="461300812"&&Str(run,"head_sha")==sha&&Str(run,"head_branch")=="main"&&
   Str(run,"event")=="push"&&Str(run,"conclusion")=="success"&&Str(Sub(run,"actor"),"id")=="371410982"&&
   Str(Sub(run,"head_repository"),"id")=="1504296387";
 }
 static async Task<bool> CheckSource(HttpClient net,string sha,string tag){
  var json=new JavaScriptSerializer{MaxJsonLength=5242880};
  var commit=json.Deserialize<Dict>(await net.GetStringAsync(Origin+"/commits/"+tag+"?per_page=1"));
  if(!SignedSource(commit,sha))return false;
  var file=json.Deserialize<Dict>(await net.GetStringAsync(Origin+"/contents/.github/workflows/release.yml?ref="+sha));
  if(Str(file,"sha")!=WorkflowBlob||Str(file,"type")!="file")return false;
  var runs=json.Deserialize<Dict>(await net.GetStringAsync(Origin+"/actions/workflows/461300812/runs?head_sha="+sha+"&event=push&per_page=5"));
  object raw;
  if(runs!=null&&runs.TryGetValue("workflow_runs",out raw)&&raw is System.Collections.IEnumerable)
   foreach(var run in (System.Collections.IEnumerable)raw)if(FromMain(run as Dict,sha))return true;
  return false;
 }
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
  if(!File.Exists(exe))throw new FileNotFoundException();
  if(!Verified(bytes,digest)||next<=current||(File.GetAttributes(exe)&FileAttributes.ReparsePoint)!=0||
     File.Exists(exe+".config")||File.Exists(exe+".local")||Directory.Exists(exe+".local"))throw new InvalidDataException();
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
 async void ManualUpdate(object sender,EventArgs e){
  if(sender!=updateNow)OpenSettings();
  if(configuring){ErrorText("설정을 저장하거나 취소한 후 다시 확인하세요.");return;}
  if(checking||ready||closing)return;
  Search(false);
  await Check(true);
 }
 void Checking(bool active){
  checking=active;
  if(closing||IsDisposed)return;
  updateNow.Enabled=!active&&!ready;
  updateNow.Text=active?"확인 중…":"업데이트 확인";
 }
 async Task Check(bool manual){
  if(checking||ready||closing)return;
  Checking(true);
  try{
   using(var net=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(30),MaxResponseContentBufferSize=5242880}){
    net.DefaultRequestHeaders.UserAgent.ParseAdd("GTNH-AE2-Discord/"+current.ToString(3));
    var json=new JavaScriptSerializer();
    var repo=json.Deserialize<Repo>(await net.GetStringAsync("https://api.github.com/repos/yourhe5/GTNH-AE2-Discord"));
    if(repo.owner.id!=371410982L || repo.id!=1504296387L)throw new InvalidDataException();
    var r=json.Deserialize<Release>(await net.GetStringAsync("https://api.github.com/repos/yourhe5/GTNH-AE2-Discord/releases/latest"));
    if(r.draft||r.prerelease||!Regex.IsMatch(r.tag_name,@"\Av[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z"))throw new InvalidDataException();
    var next=new Version(r.tag_name.Substring(1)+".0");
    if(next<=current){if(manual)Note("최신 버전입니다.");return;}
    var a=Array.Find(r.assets,x=>x.name=="AE2Discord.exe");
    if(!TrustedRelease(r,a)||!await CheckSource(net,r.target_commitish,r.tag_name)){
     if(!closing)Note("업데이트 보류 • 게시자, 커밋 서명 또는 빌드 검증 실패. 기존 버전을 유지합니다.");return;
    }
    var bytes=await Download(net,new Uri("https://github.com/yourhe5/GTNH-AE2-Discord/releases/download/"+r.tag_name+"/AE2Discord.exe"));
    if(bytes.Length!=a.size||!Verified(bytes,a.digest))throw new InvalidDataException();
    while(busy&&!closing)await Task.Delay(250);
    if(closing||(!manual&&!automatic))return;
    if(dirty||!Enabled||selecting){Note("업데이트 보류 • 설정 저장 후 다시 확인하세요.");return;}
    timer.Stop();
    try{Install(bytes,a.digest,next);}
    finally{if(!ready&&watching&&!closing)timer.Start();}
   }
  }catch(FileNotFoundException){if(!closing)Note("업데이트 보류 • 실행 파일이 없거나 이동됐어요. 이동했다면 트레이에서 종료 후 새 위치에서 다시 실행하세요.");}
  catch(InvalidDataException){if(!closing)Note("업데이트 보류 • 파일 검증 실패. 기존 버전을 유지합니다.");}
  catch(Exception e){if(!closing)Note("업데이트 보류 • "+e.GetType().Name+" • 실행 경로와 권한을 확인하세요.");}
  finally{Checking(false);}
 }
 // Discord commands run on the WinForms synchronization context, like the log reader.
 // Local, read-only OpenOS telemetry. Never execute commands from the world folder.
 sealed class Snapshot {
  public int cpus;
  public string[] jobs;
  public DateTime utc;
  public static Snapshot Read(string path,DateTime utc){
   if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
   using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
    if(f.Length>65536)throw new InvalidDataException();
    var lines=new List<string>();
    using(var reader=new StreamReader(f,new UTF8Encoding(false,true),false)){
     string line;
     while((line=reader.ReadLine())!=null){
      if(lines.Count>=2056||line.Length>200)throw new InvalidDataException();
      lines.Add(line);
     }
    }
    return Parse(lines.ToArray(),utc);
   }
  }
  public static Snapshot Parse(string[] lines,DateTime utc){
   if(lines.Length<8||lines[0]!="GTNH2"||lines[lines.Length-1]!="END")throw new InvalidDataException();
   if(!Regex.IsMatch(lines[1],@"\A(?:-1|[0-9]{1,4})\z"))throw new InvalidDataException();
   for(int i=2;i<7;i++)if(!Regex.IsMatch(lines[i],@"\A(?:-|[0-9]{1,22})\z"))throw new InvalidDataException();
   var p=new Snapshot{utc=utc,cpus=int.Parse(lines[1])};
   if(p.cpus< -1||p.cpus>2048||lines.Length-8>Math.Max(0,p.cpus))throw new InvalidDataException();
   p.jobs=new string[lines.Length-8];
   for(int i=0;i<p.jobs.Length;i++){
    var t=lines[i+7];
    if(!Regex.IsMatch(t,@"\ACPU [0-9]{1,4}  .{1,180}\z")||Regex.IsMatch(t,@"[\p{Cc}\p{Cf}]|://|/api/webhooks/",RegexOptions.IgnoreCase))throw new InvalidDataException();
    p.jobs[i]=Clean(t).Replace("No Crafting Monitor","제작 모니터 없음").Replace("Item unavailable","품목 정보 없음").Replace("  left ","  잔여 ");
   }
   return p;
  }
  public string Crafts(){
   if(cpus<0)return "ME Interface 연결을 확인하세요.";
   var sb=new StringBuilder("작동 중인 CPU  "+jobs.Length+" / "+cpus+"\n");
   for(int i=0;i<jobs.Length;i++){
    if(sb.Length>3100){sb.Append("외 "+(jobs.Length-i)+"건");break;}
    sb.AppendLine(jobs[i]);
   }
   return sb.ToString();
  }
 }
 Snapshot lastOC;
 string ocPath="";
 DateTime firstOC,seenOC;
 bool liveOC;
 readonly ToolStripMenuItem ocMenu=new ToolStripMenuItem("OC 연결");
 readonly ToolStripMenuItem ocPick=new ToolStripMenuItem("gtnh-status.txt 선택…");
 readonly ToolStripMenuItem ocOff=new ToolStripMenuItem("연결 해제");
 string OCFile{get{return Path.Combine(Path.GetDirectoryName(cfg),"oc.dat");}}
 void SetOC(string file,bool write){
  if(file!=""&&(!Path.IsPathRooted(file)||file.StartsWith(@"\\")||!string.Equals(Path.GetFileName(file),"gtnh-status.txt",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException();
  if(write){
   Directory.CreateDirectory(Path.GetDirectoryName(cfg));
   if(file=="")File.Delete(OCFile);
   else File.WriteAllBytes(OCFile,ProtectedData.Protect(Encoding.UTF8.GetBytes("0"+file),null,DataProtectionScope.CurrentUser));
  }
  if(ocPath!=file){lastOC=null;seenOC=firstOC=DateTime.MinValue;liveOC=false;}
  ocPath=file;ocOff.Enabled=file!="";
  ocMenu.Text=file==""?"OC 연결 · 꺼짐":"OC 연결 · 확인 중";
 }
 void InitOC(ContextMenuStrip menu){
  ocMenu.DropDownItems.AddRange(new ToolStripItem[]{ocPick,ocOff});menu.Items.Add(ocMenu);
  SetOC("",false);
  ocPick.Click+=(s,e)=>{
   selecting=true;
   try{
    using(var d=new OpenFileDialog{Filter="OC 상태 파일|gtnh-status.txt",Title="서버 월드 → opencomputers → OC HDD → gtnh-status.txt"}){
     if(d.ShowDialog()!=DialogResult.OK)return;
     var f=new FileInfo(d.FileName);
     if(f.Length>65536)throw new InvalidDataException();
     Snapshot.Read(d.FileName,f.LastWriteTimeUtc);
     SetOC(d.FileName,true);Note("OC 연결 · 갱신 확인 중");
    }
   }catch{Note("OC 파일을 읽을 수 없습니다. gtnh-status.txt를 확인하세요.");}
   finally{selecting=false;}
  };
  ocOff.Click+=(s,e)=>{try{SetOC("",true);}catch{Note("OC 설정 삭제 실패");}};
#if !UPDATE_TEST
  try{
   if(File.Exists(OCFile)){
    string v=Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(OCFile),null,DataProtectionScope.CurrentUser));
    SetOC(v.Substring(1),false);
   }
  }catch{Note("OC 상태 파일을 다시 선택하세요.");}
#endif
 }
 bool RecentOC{get{return lastOC!=null&&liveOC&&lastOC.utc<=DateTime.UtcNow.AddSeconds(2)&&lastOC.utc>DateTime.UtcNow.AddSeconds(-45);}}
 void PollOC(){
  if(ocPath=="")return;
  try{
   var f=new FileInfo(ocPath);
   if(!f.Exists||f.Length>65536)throw new InvalidDataException();
   if(f.LastWriteTimeUtc!=seenOC){
    var snap=Snapshot.Read(ocPath,f.LastWriteTimeUtc);
    if(firstOC==DateTime.MinValue)firstOC=snap.utc;
    if(snap.utc>firstOC&&(snap.utc-seenOC).TotalSeconds<=45)liveOC=true;
    else liveOC=false;
    lastOC=snap;seenOC=snap.utc;
   }
   ocMenu.Text=RecentOC?"OC 연결 · 정상":"OC 연결 · 갱신 대기";
  }catch{lastOC=null;liveOC=false;seenOC=DateTime.MinValue;ocMenu.Text="OC 연결 · 파일 대기";}
 }
 object OCAnswer(){
  string title="AE2 · 제작 현황";
  string detail=ocPath==""?"트레이 → OC 연결에서 gtnh-status.txt를 선택하세요.":!watching?"감시를 시작하세요.":!RecentOC?"새 데이터 대기 중 · OC 프로그램과 서버의 bufferChanges 설정을 확인하세요.":"";
  if(detail=="")detail=lastOC.Crafts();
  string foot=lastOC==null?"OpenComputers":"파일 갱신 "+lastOC.utc.ToLocalTime().ToString("MM/dd HH:mm:ss");
  foot+=" · %는 첫 감지 수량 기준 추정치";
  return new{flags=64,embeds=new[]{new{title=title,description=detail,color=0x6688ed,footer=new{text=foot}}},allowed_mentions=new{parse=new string[0]}};
 }
 public class Job { public string name,count; public DateTime time; }
 public class BotConfig {
  public string token="",server="",owner="",source="";
  public List<Job> jobs=new List<Job>();
 }
 BotConfig bot=new BotConfig();
 string BotFile{get{return Path.Combine(Path.GetDirectoryName(cfg),"commands.dat");}}
 readonly ToolStripMenuItem commands=new ToolStripMenuItem("디스코드 명령어 · 꺼짐");
 System.Threading.CancellationTokenSource botStop;
 static bool Snow(string s){return s!=null&&Regex.IsMatch(s,@"\A[0-9]{16,20}\z");}
 static bool ValidBot(BotConfig b){
  return b!=null&&Snow(b.server)&&Snow(b.owner)&&b.token!=null&&Regex.IsMatch(b.token,@"\A[A-Za-z0-9._-]{40,250}\z")&&b.jobs!=null;
 }
 void WriteBot(BotConfig b){
  Directory.CreateDirectory(Path.GetDirectoryName(cfg));
  string tmp=BotFile+".tmp";
  var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(b));
  File.WriteAllBytes(tmp,ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
  if(File.Exists(BotFile))File.Replace(tmp,BotFile,null);else File.Move(tmp,BotFile);
 }
 void StopBot(){
  if(botStop!=null){botStop.Cancel();botStop.Dispose();botStop=null;}
 }
 void StartBot(){
  StopBot();
  if(!ValidBot(bot)){commands.Text="디스코드 명령어 · 꺼짐";return;}
  botStop=new System.Threading.CancellationTokenSource();
  RunBot(bot,botStop.Token);
 }
 void EditBot(){
  using(var f=new Form{Text="디스코드 명령어",Font=Font,ClientSize=new Size(454,335),BackColor=bg,ForeColor=ink,FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterScreen,MaximizeBox=false,MinimizeBox=false,Icon=Icon}){
   var inputs=new TextBox[3];
   string[] labels={"봇 토큰","서버 ID","내 사용자 ID"},values={bot.token,bot.server,bot.owner};
   f.Controls.Add(new Label{Text="지정한 계정만 /제작 · /기록 · /파워페일 사용 가능",Bounds=new Rectangle(18,17,420,26)});
   for(int i=0;i<3;i++){
    f.Controls.Add(new Label{Text=labels[i],Bounds=new Rectangle(18,58+i*46,109,26)});
    inputs[i]=new TextBox{Text=values[i],UseSystemPasswordChar=i==0,Bounds=new Rectangle(132,55+i*46,302,30),BackColor=dark,ForeColor=ink};
    f.Controls.Add(inputs[i]);
   }
   var info=new Label{Text="전용 봇을 서버에 초대한 뒤 입력하세요. 토큰은 이 PC에 암호화해 저장합니다. 연결 해제 시 등록 목록도 삭제됩니다.",Bounds=new Rectangle(18,194,418,75),ForeColor=muted};
   f.Controls.Add(info);
   var save=new Button{Text="저장 및 연결",Bounds=new Rectangle(302,278,132,38),FlatStyle=FlatStyle.Flat};
   var off=new Button{Text="연결 해제",Bounds=new Rectangle(18,278,110,38),FlatStyle=FlatStyle.Flat};
   f.Controls.AddRange(new Control[]{off,save});f.AcceptButton=save;
   save.Click+=(s,e)=>{
    var b=new BotConfig{token=inputs[0].Text.Trim(),server=inputs[1].Text.Trim(),owner=inputs[2].Text.Trim()};
    if(!ValidBot(b)){info.Text="봇 토큰과 숫자로 된 서버 ID, 사용자 ID를 확인하세요.";info.ForeColor=red;return;}
    if(b.server==bot.server&&b.owner==bot.owner){b.source=bot.source;b.jobs=bot.jobs;}
    else if(bot.jobs.Count>0&&MessageBox.Show(f,"계정이나 서버를 변경하면 등록 목록이 초기화됩니다. 계속할까요?",f.Text,MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    try{WriteBot(b);}catch{info.Text="설정을 저장할 수 없습니다.";return;}
    bot=b;StartBot();f.Close();
   };
   off.Click+=(s,e)=>{
    if(bot.jobs.Count>0&&MessageBox.Show(f,"등록 목록과 봇 설정을 삭제할까요?",f.Text,MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    try{File.Delete(BotFile);}catch{info.Text="설정 파일을 지울 수 없습니다.";return;}
    bot=new BotConfig();StartBot();f.Close();
   };
   selecting=true;try{f.ShowDialog();}finally{selecting=false;}
  }
 }
 static string Clean(string s){
  s=Regex.Replace(s??"",@"[\p{C}<>@*_~|`\\\[\]]"," ").Trim();
  return s.Length>100?s.Substring(0,99)+"…":s;
 }
 static string ItemKey(string s){return s.Trim().Trim('[',']').Trim();}
 static bool RemoveDone(List<Job> jobs,string name,string count){
  int i=jobs.FindIndex(j=>string.Equals(ItemKey(j.name),ItemKey(name),StringComparison.OrdinalIgnoreCase)&&j.count==count.Replace(",",""));
  if(i<0)return false;
  jobs.RemoveAt(i);return true;
 }
 void MatchDone(string msg){
  if(bot.jobs.Count==0||bot.source!=activePath)return;
  var line=msg.Split('\n')[1];int i=line.LastIndexOf(" × ",StringComparison.Ordinal);
  if(i>0&&RemoveDone(bot.jobs,line.Substring(0,i),line.Substring(i+3))){
   try{WriteBot(bot);}catch{Note("디스코드 제작 목록 저장 실패");}
  }
 }
 string Jobs(Dict opts){
  string name=ItemKey(Str(opts,"품목")),count=Str(opts,"수량"),del=Str(opts,"삭제"),notice="";
  if(!Configured)return "먼저 앱에서 로그 경로와 웹후크를 설정하세요.";
  var list=bot.source==activePath?new List<Job>(bot.jobs):new List<Job>();
  int n;
  if(del!=""){
   if(name!=""||count!=""||!int.TryParse(del,out n)||n<1||n>list.Count)return "삭제할 항목 번호만 입력하세요. /제작 으로 번호를 확인할 수 있어요.";
   notice="목록에서 제외 · "+Clean(list[n-1].name)+"\n";list.RemoveAt(n-1);
  }else if(opts.Count>0){
   if(Clean(name)==""||name.Length>80||!int.TryParse(count,out n)||n<1)return "품목과 수량을 함께 입력하세요. 예) /제작 품목:Cosmic Neutronium Ingot 수량:64";
   if(list.Count>=15)return "등록 한도 15건에 도달했어요. 완료된 항목을 삭제하세요.";
   list.Add(new Job{name=name,count=n.ToString(),time=DateTime.Now});notice="목록에 등록했어요. 게임에서 제작을 시작하는 기능은 없어요.\n";
  }
  if(opts.Count>0){
   var old=bot.jobs;string source=bot.source;bot.source=activePath;bot.jobs=list;
   try{WriteBot(bot);}catch{bot.jobs=old;bot.source=source;return "저장 실패 · 목록을 변경하지 못했어요.";}
  }
  var sb=new StringBuilder(notice);
  for(int i=0;i<list.Count;i++){
   var j=list[i];sb.AppendLine("**"+(i+1)+". "+Clean(j.name)+" × "+j.count+"**  ·  "+j.time.ToString("MM/dd HH:mm")+" 등록");
  }
  if(list.Count==0)sb.AppendLine("등록한 제작이 없어요. /제작 에 품목과 수량을 넣어 등록하세요.");
  return sb+"\n수동 등록 목록 · Follow 완료 로그의 품목과 수량이 일치하면 1건씩 제거돼요. 취소한 항목은 삭제해 주세요.";
 }
 string History(bool powerOnly){
  var sb=new StringBuilder();int count=0;
  for(int i=entries.Count-1;i>=0&&count<10;i--){
   var x=entries[i];
   if(x.source==activePath&&!powerOnly&&x.kind==5){
    sb.AppendLine("**"+x.time.ToString("MM/dd HH:mm:ss")+"**  "+x.body+" · "+Clean(x.details));count++;continue;
   }
   if(x.source!=activePath||x.testOnly||(powerOnly?x.kind!=1:x.item==null))continue;
   sb.AppendLine("**"+x.time.ToString("MM/dd HH:mm:ss")+"**  "+(powerOnly?Clean(x.body)+"\n"+Clean(x.details):Clean(x.item)+" × "+Clean(x.count)+" · "+Clean(x.elapsed)));count++;
  }
  return count==0?"이번 실행에 기록된 알림이 없어요.":sb.ToString();
 }
 static string Str(Dict d,string key){object v;return d!=null&&d.TryGetValue(key,out v)&&v!=null?v.ToString():"";}
 static Dict Sub(Dict d,string key){object v;return d!=null&&d.TryGetValue(key,out v)?v as Dict:null;}
 static bool Authorized(BotConfig config,Dict d){
  return ValidBot(config)&&Str(d,"guild_id")==config.server&&Str(Sub(Sub(d,"member"),"user"),"id")==config.owner;
 }
 object Answer(Dict d){
  if(!Authorized(bot,d))return new{flags=64,content="이 계정에는 조회 권한이 없어요."};
  var data=Sub(d,"data");string cmd=Str(data,"name");var opts=new Dict();
  object raw;
  if(data!=null&&data.TryGetValue("options",out raw)&&raw is System.Collections.IEnumerable)
   foreach(var o in (System.Collections.IEnumerable)raw)opts[Str(o as Dict,"name")]=Str(o as Dict,"value");
  bool power=cmd=="파워페일",jobs=cmd=="제작";
  if(cmd=="상태"||(jobs&&opts.Count==0&&ocPath!=""))return OCAnswer();
  if(!power&&!jobs&&cmd!="기록")return new{flags=64,content="지원하지 않는 명령어예요."};
  string detail=jobs?Jobs(opts):History(power);
  string status=!watching?"감시 중지":waiting?"로그 연결 대기":"감시 중";
  var embed=new{title=jobs?"AE2 · 등록한 제작":power?"Power Fail · 최근 경고":"AE2 · 최근 제작 완료",description=detail,color=jobs?0x6688ed:power?0xf05f61:0x50c897,footer=new{text=status+(jobs?" · 실시간 CPU 조회 불가":" · 이번 실행 중 최근 10건")}};
  return new{flags=64,embeds=new[]{embed},allowed_mentions=new{parse=new string[0]}};
 }
 const string Api="https://discord.com/api/v10/";
 static StringContent JsonBody(object data){return new StringContent(new JavaScriptSerializer().Serialize(data),Encoding.UTF8,"application/json");}
 static object[] Definitions(){
  return new object[]{
   new{name="상태",description="AE2 제작 CPU 및 진행 상황 조회"},
   new{name="제작",description="OC 제작 현황 또는 등록 목록 조회 · 품목과 수량으로 추가하거나 번호로 삭제",options=new object[]{
    new{type=3,name="품목",description="Follow 완료 메시지와 같은 영문 이름",max_length=80},
    new{type=4,name="수량",description="제작 수량",min_value=1,max_value=int.MaxValue},
    new{type=4,name="삭제",description="목록에서 지울 번호 (게임 제작은 유지)",min_value=1,max_value=15}}},
   new{name="기록",description="최근 AE2 제작 완료 최대 10건"},
   new{name="파워페일",description="최근 Power Fail 경고 최대 10건"}
  };
 }
 class BotError:Exception{public BotError(string s):base(s){}}
 static async Task Register(HttpClient net,BotConfig b,string app,Cancel ct){
  if(!Snow(app))throw new InvalidDataException();
  string endpoint=Api+"applications/"+app+"/guilds/"+b.server+"/commands";
  // Only retire this app's previous guild command. Leave unrelated commands intact.
  using(var get=new HttpRequestMessage(HttpMethod.Get,endpoint)){
   get.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bot",b.token);
   using(var result=await net.SendAsync(get,ct)){
    if(result.IsSuccessStatusCode){
     var commands=new JavaScriptSerializer().Deserialize<List<Dict>>(await result.Content.ReadAsStringAsync());
     foreach(var command in commands){
      string id=Str(command,"id");
      if(Str(command,"name")!="전력"||Str(command,"type")!="1"||!Snow(id)||
         Str(command,"description")!="LSC 충전율 및 5분 평균 입출력 조회")continue;
      using(var remove=new HttpRequestMessage(HttpMethod.Delete,endpoint+"/"+id)){
       remove.Headers.Authorization=get.Headers.Authorization;
       using(var deleted=await net.SendAsync(remove,ct)){
        if(deleted.StatusCode!=System.Net.HttpStatusCode.NotFound)deleted.EnsureSuccessStatusCode();
       }
      }
     }
    }
   }
  }
  foreach(object def in Definitions()){
   using(var req=new HttpRequestMessage(HttpMethod.Post,endpoint)){
    req.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bot",b.token);
    req.Content=JsonBody(def);
    using(var res=await net.SendAsync(req,ct)){
     int code=(int)res.StatusCode;
     if(code>=400&&code<500&&code!=429)throw new BotError("등록 실패 "+code+" · 서버 ID와 봇 초대를 확인하세요");
     res.EnsureSuccessStatusCode();
    }
   }
  }
 }
 async Task Reply(HttpClient net,Dict d,Cancel ct){
  string id=Str(d,"id"),token=Str(d,"token");
  if(Str(d,"type")!="2"||!Snow(id)||token.Length<1||token.Length>1024||ct.IsCancellationRequested)return;
  try{
   using(var body=JsonBody(new{type=4,data=Answer(d)}))
   using(var response=await net.PostAsync(Api+"interactions/"+id+"/"+Uri.EscapeDataString(token)+"/callback",body,ct))response.EnsureSuccessStatusCode();
  }catch{if(!ct.IsCancellationRequested)Note("디스코드 명령어 응답 실패 · /제작 으로 현재 목록을 확인하세요.");}
 }
 static Task Packet(SocketClient ws,int op,object data,Cancel ct){
  byte[] bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(new{op=op,d=data}));
  return ws.SendAsync(new ArraySegment<byte>(bytes),System.Net.WebSockets.WebSocketMessageType.Text,true,ct);
 }
 static async Task<Dict> ReceivePacket(SocketClient ws,Cancel ct){
  using(var stream=new MemoryStream()){
   var bytes=new byte[8192];
   while(true){
    var r=await ws.ReceiveAsync(new ArraySegment<byte>(bytes),ct);
    if(r.CloseStatus.HasValue){
     int code=(int)r.CloseStatus.Value;
     if(code==4004)throw new BotError("토큰을 확인하세요");
     if(code>=4010&&code<=4014)throw new BotError("Gateway 설정 오류 "+code);
     throw new IOException();
    }
    if(r.Count+stream.Length>4194304)throw new InvalidDataException();
    stream.Write(bytes,0,r.Count);
    if(r.EndOfMessage)return new JavaScriptSerializer{MaxJsonLength=4194304}.Deserialize<Dict>(Encoding.UTF8.GetString(stream.ToArray()));
   }
  }
 }
 async void RunBot(BotConfig b,Cancel stop){
  using(var net=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(8)}){
   net.DefaultRequestHeaders.UserAgent.ParseAdd("DiscordBot (https://github.com/yourhe5/GTNH-AE2-Discord, 2.3)");
   bool registered=false;
   int retry=10;
   while(!stop.IsCancellationRequested){
    try{
     commands.Text="디스코드 명령어 · 연결 중";
     using(var ws=new SocketClient())
     using(var life=System.Threading.CancellationTokenSource.CreateLinkedTokenSource(stop)){
      var ct=life.Token;life.CancelAfter(25000);
      await ws.ConnectAsync(new Uri("wss://gateway.discord.gg/?v=10&encoding=json"),ct);
      var hello=await ReceivePacket(ws,ct);
      int interval=int.Parse(Str(Sub(hello,"d"),"heartbeat_interval"));
      if(Str(hello,"op")!="10"||interval<1000||interval>120000)throw new InvalidDataException();
      await Packet(ws,2,new{token=b.token,intents=0,properties=new{os="windows",browser="GTNH",device="GTNH"}},ct);
      object seq=null;bool ack=true;string applicationId=null;
      Task due=Task.Delay(new Random().Next(interval),ct);
      var read=ReceivePacket(ws,ct);
      while(true){
       await Task.WhenAny(read,due);ct.ThrowIfCancellationRequested();
       if(due.IsCompleted){
        if(!ack)throw new IOException();
        await Packet(ws,1,seq,ct);ack=false;due=Task.Delay(interval,ct);
       }
       if(!read.IsCompleted)continue;
       var packet=await read;string op=Str(packet,"op");
       if(op=="7"||op=="9")throw new IOException();
       if(op=="11")ack=true;
       if(op=="1")await Packet(ws,1,seq,ct);
       if(op=="0"){
        seq=packet["s"];var d=Sub(packet,"d");
        if(Str(packet,"t")=="READY"){
         life.CancelAfter(-1);
         applicationId=Str(Sub(d,"application"),"id");
         if(!Snow(applicationId))throw new InvalidDataException();
         if(!registered){await Register(net,b,applicationId,ct);registered=true;}
         ct.ThrowIfCancellationRequested();retry=10;commands.Text="디스코드 명령어 · 연결됨";
        }else if(Str(packet,"t")=="INTERACTION_CREATE"&&applicationId!=null&&Str(d,"application_id")==applicationId&&ReferenceEquals(bot,b)&&!ct.IsCancellationRequested)await Reply(net,d,ct);
       }
       read=ReceivePacket(ws,ct);
      }
     }
    }catch(BotError e){
     if(!stop.IsCancellationRequested){commands.Text="디스코드 명령어 · 연결 실패";Note("디스코드 봇 · "+e.Message);}return;
    }catch{
     if(stop.IsCancellationRequested)return;
     commands.Text="디스코드 명령어 · 재연결 대기";
     try{await Task.Delay(retry*1000,stop);}catch(OperationCanceledException){return;}
     retry=Math.Min(300,retry*2);
    }
   }
  }
 }
 public App(){
  Font=new Font("Malgun Gothic",10);Text=DisplayName;ClientSize=new Size(574,432);
  StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
  ControlsUI();
  try{if(File.Exists(cfg)){
   var data=Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(cfg),null,DataProtectionScope.CurrentUser)).Split('\n');
   if(data.Length>=2&&ValidHook(data[1])){activePath=data[0];activeHook=data[1];if(data.Length==3&&Regex.IsMatch(data[2],"^[01]{5}$"))flags=data[2];}
  }}catch{Note("저장된 설정을 읽지 못했습니다. 다시 입력하세요.");}
  client.DefaultRequestHeaders.UserAgent.ParseAdd("GTNH-AE2-Discord/2.3");
  Icon=new Icon(logoStream,32,32);tray.Icon=Icon;tray.Text="GTNH 제작 알림 • 대기";
  var menu=new ContextMenuStrip();
  menu.Items.Add("제작 알림 열기",null,(s,e)=>OpenSettings());
  menu.Items.Add("설정 열기",null,(s,e)=>{OpenSettings();Settings(true);});
  menu.Items.Add("업데이트 확인",null,ManualUpdate);
  check.Checked=automatic=!File.Exists(OffPath);
  check.Click+=(s,e)=>{
   try{SetUpdates(!automatic);Note(automatic?"자동 업데이트 켜짐":"자동 업데이트 꺼짐");}
   catch{Note("업데이트 설정 저장 실패");}
  };
  menu.Items.Add(check);
  InitOC(menu);InitServer(menu);
  menu.Items.Add(commands);commands.Click+=(s,e)=>EditBot();
#if !UPDATE_TEST
  var botHandle=Handle; BeginInvoke(new Action(()=>{
   try{
    if(File.Exists(BotFile)){
     bot=new JavaScriptSerializer().Deserialize<BotConfig>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(BotFile),null,DataProtectionScope.CurrentUser)));
     if(!ValidBot(bot))throw new InvalidDataException();
     StartBot();
    }
   }catch{bot=new BotConfig();Note("디스코드 명령어 설정을 다시 입력하세요.");}
  }));
#endif
  updates.Tick+=async(s,e)=>await Check(false);
#if !UPDATE_TEST
  if(check.Checked){updates.Start();var delay=new Timer{Interval=5000};delay.Tick+=async(s,e)=>{delay.Stop();delay.Dispose();if(check.Checked)await Check(false);};delay.Start();}
#endif
  menu.Items.Add("완전히 종료",null,(s,e)=>{quitting=true;Close();});
  tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>OpenSettings();tray.Visible=true;
  FormClosing+=(s,e)=>{if(!quitting&&watching&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
  FormClosed+=(s,e)=>{closing=true;StopBot();updates.Stop();timer.Stop();tray.Visible=false;tray.Dispose();client.Dispose();art.Dispose();foreach(var sprite in cache.Values)sprite.Dispose();logoStream.Dispose();tips.Dispose();tiny.Dispose();strong.Dispose();caption.Dispose();};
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
   try{
    var sample=CraftEntry(Craft.Parse("[CHAT] Crafting of 1024 * Cosmic Neutronium Ingot finished in 01:32:15."));
    sample.testOnly=true;await Deliver(sample);
   }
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
    PollOC();
    var serverEntry=ServerPoll();
    if(serverEntry!=null){Lock(true);await Deliver(serverEntry);if(closing)return;}
    var messages=craft.Read(activePath);
    if(craft.PollClosed(activePath)&&craft.Allow("W",DateTime.UtcNow))messages.Add("W");
    if(waiting){Note("로그 다시 연결됨");waiting=false;Lock(false);}
    if(messages.Count==0)return;Lock(true);foreach(var msg in messages){if(closing)break;var x=EventEntry(msg);if(x!=null)await Deliver(x);}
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
 async Task<string> Send(Entry x){
  try{
#if UPDATE_TEST
   await Task.Yield();return simulatedFailure?"HTTP 404":null;
#else
   bool attach=x.icon!=null&&flags[4]=='1';
   bool plain=false;
   for(int i=0;i<3;i++){
    using(var body=plain?(HttpContent)new StringContent(new JavaScriptSerializer().Serialize(new{username="GTNH • AE2",avatar_url=AvatarUrl,content=(x.testOnly?"[테스트] ":"")+x.body+"\n"+x.details,allowed_mentions=new{parse=new string[0]},flags=4}),Encoding.UTF8,"application/json"):RequestBody(x,attach))
    using(var r=await client.PostAsync(activeHook+"?wait=true",body)){
     int code=(int)r.StatusCode;
     if(r.IsSuccessStatusCode)return null;
     if(i<2&&(code==400||code==413||code==403)&&!plain){
      if(attach)attach=false;else plain=true;
      continue;
     }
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
 static void SecurityTests(string dir){
  var sha=new string('a',40);
  var botId=new RepoOwner{id=ActionsBot};
  var rel=new Release{author=botId,target_commitish=sha};
  var asset=new Asset{uploader=botId,name="AE2Discord.exe",state="uploaded",size=4096,digest="sha256:"+new string('0',64)};
  if(!TrustedRelease(rel,asset))throw new Exception("Release fixture");
  asset.uploader=new RepoOwner{id=1};
  if(TrustedRelease(rel,asset))throw new Exception("Wrong uploader");
  asset.uploader=botId;rel.target_commitish="main";
  if(TrustedRelease(rel,asset))throw new Exception("Unpinned release");
  var json=new JavaScriptSerializer();
  var commit=json.Deserialize<Dict>(json.Serialize(new{sha=sha,author=new{id=371410982},commit=new{verification=new{verified=true,reason="valid"}}}));
  var run=json.Deserialize<Dict>(json.Serialize(new{workflow_id=461300812,head_sha=sha,head_branch="main",@event="push",conclusion="success",actor=new{id=371410982},head_repository=new{id=1504296387}}));
  if(!SignedSource(commit,sha)||!FromMain(run,sha))throw new Exception("Source fixture");
  Sub(Sub(commit,"commit"),"verification")["verified"]=false;run["head_branch"]="other";
  if(SignedSource(commit,sha)||FromMain(run,sha))throw new Exception("Untrusted source");
  if(AllowedAsset(new Uri("https://user@github.com/"))||AllowedAsset(new Uri("https://github.com:444/"))||
     ValidHook("https://discord.com/api/webhooks/123/test\n")||
     Craft.Parse("[CHAT] Crafting of 2 * https://example.invalid finished in 1s.")!=null||
     Craft.Parse("[CHAT] Crafting of 2 * abc\u202Edef finished in 1s.")!=null)throw new Exception("Input filtering");
  string file=Path.Combine(dir,"invalid-oc.txt");
  File.WriteAllBytes(file,new byte[65537]);
  try{Snapshot.Read(file,DateTime.UtcNow);throw new Exception("OC size");}catch(InvalidDataException){}finally{File.Delete(file);}
  try{Snapshot.Parse(new[]{"GTNH2","1","-","-","-","-","-","CPU 1  https://example.invalid","END"},DateTime.UtcNow);throw new Exception("OC link");}catch(InvalidDataException){}
  var data=new byte[]{1,2,3};
  string digest;
  using(var h=SHA256.Create())digest="sha256:"+BitConverter.ToString(h.ComputeHash(data)).Replace("-","");
  if(!Verified(data,digest))throw new Exception("Valid hash");
  data[0]=0;
  if(Verified(data,digest))throw new Exception("Changed file");
 }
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
    SecurityTests(dir);
    if(!updateNow.Visible||!updateNow.Enabled||heading.Right>updateNow.Left||updateNow.Right>find.Left)throw new Exception("Update button layout");
    Checking(true);
    if(updateNow.Enabled||updateNow.Text!="확인 중…")throw new Exception("Duplicate check");
    Checking(false);
    if(!updateNow.Enabled||updateNow.Text!="업데이트 확인")throw new Exception("Check reset");
    UpdateShortcut(exePath);
    File.WriteAllText(logPath,"history\n");
    start.PerformClick();
    if(!configuring)throw new Exception("First run");
    updateNow.PerformClick();
    if(checking||!configuring||!hint.Text.Contains("저장하거나"))throw new Exception("Protect edits");
    auto.Checked=true;
    path.Text=logPath;hook.Text="https://discord.com/api/webhooks/123/test";
    start.PerformClick();
    if(!watching)throw new Exception("Monitor did not start");
    timer.Stop();
    Settings(true);hook.Text="invalid";Settings(false);
    if(!Configured||hook.Text!=activeHook||!watching)throw new Exception("Settings cancel");
    string power=Craft.Alert("[20:22:14] [Client thread/INFO]: [CHAT] Mega Blast Furnace at X=-120 Y=64 Z=350 in Dimension 0 powerfailed 2 times 0s ago");
    var jobs=new List<Job>{new Job{name="Circuit",count="64"},new Job{name="Circuit",count="64"}};
    if(RemoveDone(jobs,"Circuit","1")||!RemoveDone(jobs,"[CIRCUIT]","64")||jobs.Count!=1)throw new Exception("Job matching");
    var serializer=new JavaScriptSerializer();
    var config=new BotConfig{token=new string('a',60),owner="123456789012345678",server="234567890123456789"};
    var interaction=serializer.Deserialize<Dict>(serializer.Serialize(new{guild_id=config.server,member=new{user=new{id=config.owner}},data=new{name="기록"}}));
    var stranger=serializer.Deserialize<Dict>(serializer.Serialize(new{guild_id=config.server,member=new{user=new{id="923456789012345678"}},data=new{name="제작"}}));
    if(Authorized(config,stranger)||Authorized(config,new Dict())||Authorized(config,null))throw new Exception("Reject non-owner");
    if(!Authorized(config,interaction)||!serializer.Serialize(Answer(interaction)).Contains("권한"))throw new Exception("Command authorization");
    bot=config;
    var add=serializer.Deserialize<Dict>(serializer.Serialize(new{guild_id=config.server,member=new{user=new{id=config.owner}},data=new{name="제작",options=new object[]{new{name="품목",value="Circuit"},new{name="수량",value=64}}}}));
    if(!serializer.Serialize(Answer(add)).Contains("Circuit")||bot.jobs.Count!=1)throw new Exception("Register job");
    if(!serializer.Serialize(Answer(interaction)).Contains("\"flags\":64"))throw new Exception("Ephemeral");
    MatchDone(Craft.Parse("[CHAT] Crafting of 64 * Circuit finished in 1s."));
    if(bot.jobs.Count!=0)throw new Exception("Complete job");
    File.Delete(BotFile);bot=new BotConfig();
    interaction["guild_id"]="123";
    if(Authorized(config,interaction)||Definitions().Length!=4)throw new Exception("Command scope");
    DateTime now=DateTime.UtcNow;
    if(Craft.ServerDone("[23:21:10] [Server thread/INFO] [AE2:S]: Completed job for 100xitem.Test@24.")!="item.Test #24"||
       Craft.ServerDone("[23:21:10] [Server thread/INFO]: Completed job for 4xitem.Test@1.")!="item.Test #1"||
       Craft.ServerDone("[23:21:10] [Server thread/INFO]: <player> Completed job for 4xitem.Test@1.")!=null||
       Craft.ServerDone("[23:21:10] [Server thread/INFO]: Completed job for <private>.")!="AE2 작업")throw new Exception("Server filters");
    var sampleOC=Snapshot.Parse(new[]{"GTNH2","12","1655876105372","1857600000000","4026551","27826408","750","CPU 3  Motor  ~37/100 (37%)","CPU 8  No Crafting Monitor","CPU 11  Plate  left 52","END"},now);
    if(!sampleOC.Crafts().Contains("3 / 12")||!sampleOC.Crafts().Contains("37%"))throw new Exception("OC parse");
    lastOC=sampleOC;liveOC=true;ocPath="demo";
    string statusJson=serializer.Serialize(OCAnswer());
    if(!statusJson.Contains("Motor")||statusJson.Contains("EU")||statusJson.Contains("LSC"))throw new Exception("OC status");
    sampleOC.utc=now.AddMinutes(-2);
    if(serializer.Serialize(OCAnswer()).Contains("Motor"))throw new Exception("OC stale");
    lastOC=null;liveOC=false;ocPath="";
    string fakeOC=Path.Combine(dir,"gtnh-status.txt");
    File.WriteAllLines(fakeOC,new[]{"GTNH2","1","-","-","-","-","-","CPU 1  Motor  left 12","END"});
    SetOC(fakeOC,false);firstOC=seenOC=File.GetLastWriteTimeUtc(fakeOC).AddSeconds(-10);
    PollOC();
    if(!RecentOC||!lastOC.Crafts().Contains("Motor"))throw new Exception("AE2 only");
    SetOC("",false);File.Delete(fakeOC);
    string fakeServer=Path.Combine(dir,"fml-server-latest.log");
    string completedLine="[23:21:10] [Server thread/INFO] [AE2:S]: Completed job for 100xitem.Test@24."+Environment.NewLine;
    File.WriteAllText(fakeServer,completedLine);
    TrackServer(fakeServer,false);ServerPoll();
    if(finished.Count!=0)throw new Exception("Replayed old server jobs");
    File.AppendAllText(fakeServer,completedLine+completedLine);
    ServerPoll();serverDeadline=DateTime.MinValue;
    var grouped=ServerPoll();
    if(grouped==null||!grouped.body.Contains("2건")||!Embed(grouped,false).Contains("item.Test #24")||ServerPoll()!=null)throw new Exception("Server batch");
    entries.Remove(grouped);TrackServer("",false);File.Delete(fakeServer);
    if(power==null||!craft.Allow(power,now)||craft.Allow(power,now)||!craft.Allow(power,now.AddSeconds(61)))throw new Exception("Power warning");
    if(!Embed(EventEntry(power),false).Contains("X=-120"))throw new Exception("Coordinates");
    if(Craft.Alert("[CHAT] <player> Power Fail")!=null||Craft.Alert("[10:10] [Client thread/INFO]: Stopping!")!="Q")throw new Exception("Event filter");
    if(Craft.Alert("[10:10] [Client thread/INFO]: Disconnected from server")!="D"||Craft.Alert("[10:10] [Client thread/FATAL]: Unreported exception thrown!")!="X")throw new Exception("Game events");
    if(ItemUrl("Cosmic Neutronium Ingot")==null||ItemUrl("Electric Motor (UHV)")==null||ItemUrl("unknown")!=null)throw new Exception("Catalog");
    if(!History(true).Contains("X=-120"))throw new Exception("Power history");
    flags="10001";if(EventEntry(power)!=null||EventEntry("X")!=null||EventEntry("D")!=null)throw new Exception("Disabled");
    flags="11111";
    var testEntry=CraftEntry(Craft.Parse("[CHAT] Crafting of 1024 * Cosmic Neutronium Ingot finished in 1s."));
    if(!History(false).Contains("Cosmic Neutronium"))throw new Exception("Craft history");
    testEntry.testOnly=true;
    if(History(false).Contains("Cosmic Neutronium"))throw new Exception("Test history");
    testEntry.testOnly=false;
    using(var mock=new Bitmap(16,16)){
     testEntry.icon=mock;
     using(var request=RequestBody(testEntry,true)){
      string post=await request.ReadAsStringAsync();
      if(!post.Contains("attachment://item.png")||!post.Contains("1,024")||!post.Contains("allowed_mentions"))throw new Exception("Embed");
     }
     testEntry.icon=null;
    }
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
