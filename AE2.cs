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
[assembly: System.Reflection.AssemblyVersion("2.5.3.0")]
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
 // A server completion marker has no follower identity. Accept only client Follow chat.
 DateTime reconnectUntil;
 public DateTime ReconnectUntil{get{return reconnectUntil;}}
 public bool Reconnecting{get{return DateTime.UtcNow<reconnectUntil;}}
 public List<string> Read(string path,bool followOnly=false){
  var list=new List<string>();
  using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   var stamp=File.GetCreationTimeUtc(path);
   if((Environment.OSVersion.Platform==PlatformID.Win32NT&&stamp!=created)||pos>f.Length){pos=0;created=stamp;}
   if(pos==f.Length)return list;
   f.Position=pos;var buf=new byte[followOnly?16384:262144];int n=f.Read(buf,0,buf.Length);
   if(n==0)return list;
   int last=Array.LastIndexOf(buf,(byte)10,n-1,n);
   if(last<0){if(n==buf.Length)pos+=n;return list;}
   pos+=last+1;
   foreach(var line in Encoding.UTF8.GetString(buf,0,last+1).Split('\n')){
    if(line.Length>8192||line.Length==0)continue;
    string msg=line.Contains("[CHAT]")?Parse(line):null;
    if(followOnly&&(msg==null||!Regex.IsMatch(line,@"^\[CHAT\] Crafting of [0-9]{1,19} \* .{1,400} finished in [0-9]{2,12}:[0-5][0-9]:[0-5][0-9]\.\r?$")))continue;
    if(msg==null&&!followOnly)msg=Alert(line);
    if(msg=="D"||msg=="Q"||msg=="X")reconnectUntil=DateTime.MinValue;
    if(msg=="C")reconnectUntil=DateTime.UtcNow.AddMinutes(2);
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
  public PendingFollow pending;
  public bool sending,testOnly;
  public int kind;
  public string item,count,elapsed;
  public Bitmap icon; public string iconNote="";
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
 readonly HttpClient art=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(3),MaxResponseContentBufferSize=600000};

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
 // 2.9.2 icon pages. Never put a log-derived name into a path or URL.
 static readonly Lazy<Dictionary<string,int>> localIcons = new Lazy<Dictionary<string,int>>(ReadIconIndex);
 const string IconRevision="cadb34615b2a9a8f5e29d928895292b294084fa9";
 static readonly string[] pageHashes={"a92cd9de468c0dca290644bed4c312e935de6643d9bca726d470b20fbe5002fd",
"dadfc732d881c785ceeabc160c52e8e02b6b113cfef015e70ef12c24baa8a8c3",
"f9cfc0a2e52f1cd92e7e10559ade3a18b0506520da58ae0ae795ac43db73e2be",
"e4a8e96b5cf640df02e2b1ba84bd6c45e66dc534eab947e01f09e09fe55b680d",
"306e149e6bfc009e0e6bb737b9e2e4746ba4d5036b976faa6d3962da56182dbe",
"35c90af45fb6d41a8135a3f2a311db4e247819be9e7077cb579ea691ef3128d8",
"bda71560b93d332424703289701825b331cc383765e48463ef5f329b1fb83c4e",
"12b9b43d2b4cbe31bf84f05ecbec620249e6b55eb140f740e2060d0e563873e5",
"8144e0505cd210761db1666e64f3f47415b0c9fa3735e6f2f455319c64e99616",
"09abbda3c899a4e60184cd50f1468e991586243e13d83f1ff3047a75d9909ebb",
"ad16171450ab64111e0f1a08694ca7688ebf8a7fa95dae617acde3a52d5a7026",
"3f7d9d282c0c9de75e9b5685717070ae179268654fa0b5776700c9d956e6e8a8",
"35695a90da510dc71532f1a5337a846f7fb0fc95e8157bc613cf16165adb6e9c",
"f2cd6ff9b365a5cb66d6a4582bc1f3f02e5f43a3d01336365fe43974e3e670c0",
"533a8d7149b3725e5dc88692754f8b2b57125c03214848e585f1a9fbce3307ca",
"fdc6f790143a13402af491123d7b242218f948a7e9d216d6b061f952fc2f5b2d",
"185692db7e60462c3e4a2875109406fae2cfe216d39f0a815c55fe225a452346",
"f18a0d1cea150e32326338b7f28074939d2566e302a58ccdc6594e1913553709",
"e22ee63fcee699c6f84a505d1bebeb3f5f66f453e466dfb1dda292f211b83c74",
"5dff64ead18c58be06c8a8a1660730174c45ce9ac5002b97b05a81d306099d0f",
"6f5c77b2108485278ce002ec4f215721366d1f806eafd6ab461ba07731f31798",
"597ca406b5985a53c6bf4e31378f6a951d95ca37be3c158dc6d1afbb42b56a6c",
"79e7937e79188b7ffc34efe20bf6fbf0b733dd759fcd79d3d9080b97d0f26558",
"41a5dbd2a6ce8224cf7056f26640a55eca8c8632f824f2d1bc184bf70f2e3c96",
"6d23c2bcd1f50e7bafdabf617ba5eeed8e00fb76204f72e8aea131e3315e6689",
"99eb2804fff580168131d7a6e0dfa3e9f90389ed7d5b1ae386f131baf275c4da",
"48c69c304cfc7c25be8509088b69d2382458c6c122052783b13f4c1fcb4f40d0",
"7673f8279433358e9c0cd870799a133d551a9a4f97f4eca6ab9811f26338d453",
"48b91686158de22a7f68b2931d620227a24372547ab6b5eec4eb5343eea70904",
"ddeb8269db8f038d5e9b6e8cd93e7efbf3f8947365bd9a9418919a87adf0fcb7",
"4b46fe1d543ba9ab783e6c2bb180dede9b50a0f2057d419b1ce500a6ca6c2773",
"ee353d4c74cfb98c021c8249f3bb341316ab01f9445d5e3ca65026d6e4a4a03b",
"bf4ee5dde477cfb2db4ad86b164d953633728f6b1ed5a901b406363cfa918cb9",
"a1ddd275448ba6c1b650692c2dc6c9c278fa49f1abe898a7a58c43b28823b10e",
"55905a37bbc0b527a439ebedb5f2c2fcd2475d6f1795eeffc94103cad8966882",
"f3a845cd40922be55454e312a2d02b696fe2787fb3f1e05590c1954049fa4ba3",
"6573dbfe8a30764495ddf2f3885536c35da2cf8f8e210a500c375ca5db6b2ad9",
"0bc2730ec9cd71c00e99c28b296f467d564fe95c9352106b6ce951c9b1a72573",
"5de2b4d36b486efbb2a604cd52429e03b2e2c0ef6a402172f52453a0c8370bf8",
"f8cf08f1e72f8d224d19a2e9037edce4444b2bf88128e58862d2ae2ed09689c5",
"9d5994c95597cdf47a9dfd74e107660d6d2948df61f5079c62a8fc51586d046b",
"8314f4d7f71c4a79bcdbb053328df783c5029c2b03dceb4f56fb5922d90fd247",
"0d6159ef18f700af7c7aa1838343591051f7c1f7366d5c604285bb92dd938535",
"a0ca65b3f945c95c1f4f36da51553afd263f3a9d986d74a992f4ed7d86501b5d",
"9ee845780c08ed0775220336ef789af39efa07acc03731d9d768faed21e6bb6d",
"466550c17e1c89442602973990a42fd629354baeb1f849f03a130741ac9eb996",
"2e02eecb1f919026eda727361276f68918f25e697794f93544acbdfef41383cb",
"541f2f55214a3c3cbb0cc5b709acd94bf2949aa70137760008f953ae9ce438b2",
"28741a10140b184f7365bb2deb0dc76f401a907f54ce0f10e3a6f2469bf308ab",
"39427572ef9c9d25af6232b67e50f5cb77941edfdffd933949002bbfccbb1ec3",
"1f5a1b095ca32deca8cb0cfd65a56accad7b6f4c9ebbb7b5c0c2d20957efa369",
"c96e3ac55a6a61457cb24a0c886c0dedc111dd4c5bf93e52cab113e57d23eb96"};
 static readonly Dictionary<string,string> bundled=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
  {"Basic World Accelerator","iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAFbklEQVR4nJ2Xz4scxxXHP91T7DazjdSQxh7sRbvEwgRHNmshxB58ENhHGZQcnKtPJgFjEvB9ev8HH3KM9BfkoIMPOuQozASGsIeJGMwgGtOIYqmIYlUZva3OoX9M987sapUHxUx3Vb/v571XVd0V/Ombb2gsiiIA/vjttwA8efKk7VNKtQ0gAD766LcZwKNHD7OSvi2dwwOKzfbn77+v/F5F/Lx98OsPMmBcFAUAX331hzFwBGTdcQ8fPbzQR2PqbcT3buxlCsbGGIwxiAgiQlHkJEk6TpNkLCJrIJdZeBXxvRt72d6NvdI5Oy60xhgD+Lbfe9BaczybUWg9FiidyJUggr98992F4u++826mlBo31yIOEfDe470g4hGR9n/zC0KSpCRJwkUZ+fiTjyuAfz97tib+q2vXM5QaR1GEUgoRAXyd8krIe38hQNUPIkKSJCRJAufmyKe3PwUg7IrvbG1nO8OdMo7jcZIk7dy42Pwb+4zRzOdztC7GzrnSWptZa9tRYSP+6vRVKcg4TVOiOO65CsPwDSCXYPiqZFpr8jwHZGy0bldtuwxnsxlxHKO1IU1T0jTtZMDj/WXRXm5KKba2hjjnmEwmGGP58ve/6wM09c7zHK11W7s0TRkOu6XwdWRXA1JKYe0pP//8DK0NIq7dzHoAzeA4jhERtC4wxqC15tq1uAYZXklURFgul1h7yi+/5BjzEu+X9SSGKNoAUM108P6shonwXjDGcHpqa5Brl4KICNa+5OTE8OLFC6x9Wa+GZT0XAqC/aavzDsIwIM8tee64ezcByhau2QGHw2EPxFqLMS85OdEUxQuWS9eWqNozgvrXA2eAbAIQ8tzy/Pl/ef78FXnu8B7u3r2OyFkNFxJFEc45FotFvTpCTk40Wp+wXDqUalZMI1rivacsS8qy5OwMZKXfLQEsFo6ffvoP3ldpevrUcPv2TieSJc45tra2iOOYMAyZTv+F94JSWyilmM1O8V748MMdynKV7gbgvPUW+OFhwoMHI3Z3o1oUfvghbx1AQFmCcw6tNUopnLNEUcRgULnS2jGfO2az1WYzn7s14TWAps67u6oFaOzpU3MuktX4bjpnM4vWgvcl87njxx8NWjsWC8dkYjFGAGmfXctAd3I0dv9+SlFUDvLc1ZnxPegm8irqKs1JorhzJ2IycXgfYgxMp47Foq/RAZBONKtBu7uKg4OYycRSFK5++fieeBN91w4PY+bz/pgqu/1vpBZg305p0tP1/fix5vFjQ1nCZOKYTldCzQdJA5Omq9Jp7eqU1/73Ffv7jfiGEsQu587ir8Qu7xF2nQIUhVAU65Pq8DAhSVbRTSauI9i1foAtgCbFqhEAD27OeHBzBsDBQcTXXyf1qICigDzvR77JvvgiXgM4n90egAAmGmEaiN/M+Nv9v3N+YqYpHB+v7vXLcDFQ3zbthD00IY8O0Cpde3Q0Unz++aAV32SHoxyRmwRB0ANt4u3thNvb2+2Fcw4Z1vuBmxKrEdPo/Y1Cm+7txpb7d/6JVQnzzv04rhqsny9agO3t7cCJjIuiyN7bciyiWxg1ulA8CFbpT+ycsoTrsadgH0vSjrt1SxHHoFT1ZRWGg0wpddQAhIPBgE47GgwGgYhk++6YRIpWNE03R/4ZE1I3x6lKdOQWjGTR9idJJa6UypRSQSPetLB5TZ5rR977YN8dZ85Vm8+9e4p799QayJSbANgaoFD7zKOD7irJqE5yR2upBMLXr19zSTsCAhHJlFKMRhXA6j0gGOl/wMYYDuw/kOpgcqFwC+Cc47JW21HtLOueFbrlaMbHYq4k/LYAPZAoirI07S9Ra+1bCTd20en5TXZUt3Hn+v+y/wGWUsHr2OJxLgAAAABJRU5ErkJggg=="},
  {"Advanced World Accelerator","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"},
  {"Advanced World Accelerator II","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"},
  {"Advanced World Accelerator III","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"},
  {"Advanced World Accelerator IV","iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAFE0lEQVR4nJ2Xz2vbZhjHP1JeguiEMZnJTAkhAxVyyGgOoQx23cEFF7ydC2Olh0AvPfRu5z/YYYcddtihHbsUMvAhveXoBtGWUqhaxPCMcJVgNi0VQTOPpR1sKZZ/td4DwtarR8/zeb/v8z6StKdPn7LIvv32G/oSkwwEESGOY0QEy7J4/vx5Y+TWALj93W1WWAFAKUWSJAtjA6goij7oNGnv379vAPX0XsMw6sBBCrKMaU+ePFnocOfO95kCp6enDaAuIkRRhIgAICKYpolhGCwLoosMpZ13AHidPxunp6eJiNSjKCKKIuI4Bsh+wzDE933CMKwDycdCaI8fP557sVKpNJRS9fQ8rYF5x2AwQNO0TBHTNBGRhYpojx49mhqsVqsNoG4YBrquL0w670iBPwSSK8JarZYlVkoBlxIva+NLEwQBpmnWDcOoMwGier1eOutERCgWi1nyZW3WthsHCcOQYrFY99rtOqAB6Knj8fExx8fHOI5DEARZAS5jmqbNvWYYBkEQ8PDhQx7+9ls2nk1VKUUURdi2jeu6WJZFqVSiUCiwurq6NMy49Xo9Wq0W7XYbEckpPKW1UoowDLFtm2KxyObmJuvr60uDiAjdbpeTkxM6nU6m6GRNTQFomkaSJBnIq1evKBQKbG5usra2thBEROj3+3Q6HU5OTuh2u9muSJIkq5Hx5Z1ZbY7Tw3F6VKsWmqYRBAEXFxdcuXKFq1evToFEUcTFxUWW+OzsLJtpmnTecyEH4Dg93rw55fXrv3Gc4e64desaSZIQRRH9fp/z83MKhQLr6+usra0RxzGdTodnz57R7XZz6kwmT5KEwWCQ88kARATH6fH77+5ILjg8dLh161p2s4ig6zpBEGQgL1++5OzsjNXVVZRStFoecRxz48bVqeSzVNDHT6pViwcPvsSySqOb4O7dZi7AYDCg3+8TRRFhGOJ5Xq6qPS/Etn1s28vGbNufKf8UAMD2dont7VJu7PDQyck6bz1t26PbPSdJEk5OzvjpJxvPC7Btn2bTxfPCDwMM7bJK79/fw3V7NJtuVhfAVKPyvIBWy8/gymWTatWi2WwD4PshR0dtXrzwc/fqkwEnA1tWiUplm2bTxXUDYPbzodXKy1yrWVPS7+6W2Nkp58ayxTPcI2SnNtVOf/ihxdu3fwEazeawQG/e/HwKIJ31u3fvM0V8PyRJ9FHyMtevf0ocC3C5Cy6XoOdgNPeh5+SCpgWZWtojJq1Ws9jYMLPzZrPN7m55ym/SLpeguAVFaxjMcqhZQ5BqdYsff/x65KXxxx/nuG4wd8lSu3t3h729ZQAAKVlICrHt8Ev1cEZNFDk6an8w8CKb3YpzeQSxKhnMJMC9e9cXvnJ/WfaAL6bg00Y2bmq8ieTI3CMoWfTXrs2VeXwZdF1nwwz4aq+FmGX+HfMrl01KJWM8ada81NgfLRKp/9PrNT4TIdmqEJWmFUjflsefbMq3ieOYsqkjn+wh5uXaVypblMsGcayzspKg63pDKXWQ5p1sRAeAJiIN1T5CBW42S8sqzlSh5PwKng2jpMq3Ub6dQZbLxmiCNJRSWpo8PeZ0wiGI4R410hnv7++wv7+TAxERgo3hDhFzA4CovEtkVcdjNRi+/x3MSjQPIAcyCoJlFdnaMnOdUIx8n1Chj/niZ0RkYeKPBciBKKUa6St79vU0chh+qkWo0P+oxMsCTIGYppm78LEznrT/9wEwTHIA1MfO/5f9Bz8qQhfDVW7rAAAAAElFTkSuQmCC"},
  {"Elite World Accelerator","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"},
  {"Elite World Accelerator II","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"},
  {"Ultimate Time Anomaly","iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAFkklEQVR4nKWXoW8cSRaHv3ZKcwUaFCjQoMGABgN80gCDAIMAA4MFgQEBCw0PLPeY7x+wwGDB/QEBAQMCRrro5OyNogEDBoxWfVbL6kStVSWqWJXZyvSBcZWnPd5LvPuk1mi6u+p97/devapOvnz5wl+w0Z3fB9veX3DcOudOrbWnQPtnIZIHKjACTr33GGOw1gIgpSRNU9I0BTh7CEzy+fPnb3IshDj13uO9x1qLMSY4xDmHlBIhBGmaIqXEe/9NIMmnT5++6hjAWkvTNNGZ1hrnHABCCLz3cZD3PiryNZDkw4cP9zoGTqWUANR1TV3XCCHQWqOUwhiD9x4hBEKIzuBwzzlHmqYB8F6Q5N27d9sDR8BpmqZYa1kulyil6Pf7WGuRUlLXNcaY6OTutV6v2dvb1HZIkTGGLMuw1u6AJG/evAkvt1prvPcsl0uEEBRFgTGGpmkYDAZRDefc/QCPBOt2AxCCkFJGxZqmQSlFWVYASQdgOp22WmsGgwFZluG9ZzabURQFSimstTGipmk68m8D7D3aY29vLz4P9SOEoK5rXr9+TVVVPHv2PAGIyQs5m06nKKUoioLhcIgxhqqqyPM8FBVKqZ3CA5B/k+w92qPX62Gtjcu0rmsuLi4oy7ID1gGo6xrvfcxVAOn3+2itYwTWWrTWAB0V1ut1vPfx40ecc9FxVVWEJey9JxR3ByDLMowxsfC01lhrmc/npGlKnuedFRDWfJC41+ux+rxi9fuKy8tLptMpVVUBmz4RnO+smG0FpJQMh0MmkznjccnTpwOUUrH5pGlKlmVorZFSxmYkhMBay+V/L/nlP7/w/v37qEboFUAn8h0ArTXTacmLFwuMESwWBilLnjzJYqsNIHVdo7WOKpVlydu3b7l6d0XvUS++FyJO05TVavX/FXDOUVWOiwsDQNvCZFLz5EkW5QvRBAdN0zCbzWiahl5v4/jf/7pkvV6xv69jcYdivesc7uyGh4eaZ8/65HkaIUajWUc6Y0zciIIa3vvYLavKMp9b5nODUgqA2azecbwDIIQgz3MODwsGA9V5aTKpI0SYdDu3oX7qWvDbbyvatmU+N/z004yqMkynDeNxSVXZnaUbNQkPpJSdiL//fsBkUuGcY39fk+fpTv/v9/v8+ut7phc1LS0AWkuGQ82rVxVt23J1dc3VVclwqHn8OL8foCzLGGGwokgRIuf8fHHTnnWsiWBlWXJx8bEz7ugoYzLpSn9wkHFwkHXuxRSoakKeb8hCBwM4P19wfr6gbWE8Lnn5ctmZwHtPv9+PUQdrGkddO9q2jc6HQ91JXQeAZoF8eYK0ZWwwGwW6iiyXhuXSdFLQNA1HR3ksXoBXr2qGQ90BhbBD3o6NAF71QRV47znOZzwtFgAcH/f58cdDYLMqAsB2CtI0RWvVgXr+fNABCHWz6Q+3KtwCAE4VCD1ASsnTwYKfv3uxU3BFoRiPyw5AeN691xGusw/cuxnhN/+c9wjvaItjvCq4a0Wh+OGHx9FZaFDX19fxncdZhRB/74zbPiVt251j+S2hWI6R5fjeI1co0u2IlVLkqeUfBxccDLqdL8tSlBJx3P0KQOK8P7XGjLT3tP1jnC5I7g4QAqVUJ5LUzFldr8jSNV4d4NMsjjk+7pNlkiRJwvgRm6P7fQpwBiTe+5EoxwizjBKH1eCciyccALX4J1RThM4RQiLqKaKexnFZFpfm6Gbus23l/ujL6AxI5HI8Cnv5yck+Jyf77O/nSCnjHm/zo01ahAY8Lhviiu+20zMCkrZtz9q2JVxfA+iA3ExCUSiy7PZDBMDJ210PQNiadHaO934EJEmSnCVJwt3rWwE6IEKI0c1XT/wuCBZPPLYe3UCf/cFcHXvox2kE2e6WNwAPchxs94Tw7SBnwOnW/z9l/wOmcWXQGXgjlgAAAABJRU5ErkJggg=="},
  {"Void Miner III","iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAGyElEQVR4nK2XTW/byBmAH1IjZ9amXMamAx2IQMhyUdXxQUASrA85bAsf0qKH/Ij9Admeeigg+Rd0T4seiqIogp6DtkCBIu3m4INT+KBuFEMNjIKLqFklYZ1ZdZJM5BHZAylaip0mKfoCBAQNZ95n3m86X/ziCwC8RY9ZsdaWD4AQonymcvG7FztZVuE3v/1Vh/eUn3/+OT/57DPE2189KZVKpaO1bt/6wy2yrML6+nq7Vqtt3717971B3Pd5+eHDbzpZlmVKqbbWmiiKiKIIpTRKqfaVK5ezc2tr7wXxTgCe53WCoJ41wrDtSQ9PekSNCCklUkqazSae9JDSIwzD9vc/2co+vvTxO4G8xQWi02pttD3PZzgckh0dTYEw1lJx8+3GGDzPIy3WtNa80Lp96dKVtjF2G3gjzKkWqAjRObI201q3p//5vk+j0cD3ffKwtDM7LLYAUUphjClXjNHtLDvKaosLndriAtPnVID+/oMOaZoppdpKKer1+hyYsRbf94kaDcJ6CAiSJMEYg9a5YmPs3J4gCFBKobRuj9NJ9tX+/c5X+/fLdWeahhfOR9n+/j6JSlhdWSEMG1SBRhQBkFqLk2UFc8pwOOSPf7oNWKKPPqRWq5GllOtZmpIWAEdHGY++ecjh4b/w/YAPL5wHcO7c+fI4Bm7evMny8jIbG03OLCxwcHDAWhBQNwYpZW5oa0G4aD0C4Pr16wyHA0S1wuTVhJdjg7UW1wUHkFKilOLp06esrK6SphN2d3f4/e+ecOPGDWAmCI01jNWYbrfL6rlz+H5wIja00Sg1wtoxAC/HOZydHCGkxF+UGDPmxQs9t89ay87OHR49eozWmop77PkSQErJ4eEhSimejUYIEfO95gaNRgOtNSOVMCldkEuapjPHWCCvlL7v81xrhsMhcRxz79490izDdR2EEKcDAGitUUnCs8VFosL3e3t7KJVwoRFRPVMBXKwdU6+HvDIvSvjHj/9ZpKXLaKT4Oo55cNAHRJ6iBYAxhqwEfw3AWktjMyBzU/bu7PF1HHPt2o8xxrC7t0ttaYlmcx0pFuj1epz1lwEY/ftb1s6u8Uwr9nb/yuFIseYHgMAhw3EdXKeC6zon3HrsAiGQQmCsYekHC/hXBfFP41k6rLV0u12CYCUvRkW+a635+/37PHw0RAgXf9kvtzmOQ5qmOG5GmrpIITg6zQJBUOfJ4SE73GGJBQYknDXHB+11u9SWlvD9FbQeobXmh1s/Ih7E/OXLP1OtVqm4giA4N9cx0zTFdV2yLCNLJ7hCIE+LAd/3EQhkLEniETTmTZVsDnlcyfBvryDlAo1GxM7uDoPBoPTzmQVZpuzr4jgOjuOQZVnZ4mEmpIfDIdYa5IGg/suA+q/nq+Dl4SZhGHLwswcM/SFCCKSUM3OCxPM8XBfsjIld1yVN05mM4XQAi8UUC9IY/O5xPRciL7mX48t8uvMpfhBgrS26oSh+Hw8r00M97/QhZ1bcE4vGgNagFADdbjc3sZTlgUESzPl5ao3ZW2qtGQwGGGPKsyeTyZsBphFtphDlQYperwtQNh6gLFDaGIIgQJBbYmr+eBBjTF4R0zRlMpmUsG+0QCNsELVaDH0fXQST5/kAHMQxplCWv2/yhmxzU1vS/PAZM0t57ALXdcFxSEnnrDCHM0yGhPU6F9fX6fd6/K3XYzgc0Gw2+Uccc/v2bXw/B6LVIggCjNblBV4Zg01TFoQg8IOiL+YZMHvRWTluRsUw0e/1+M7KCs1mk4+aTfr9Prdu3WIlCIiiJkolpSscxkgpefFS8+rVEQ4UN8zL87jwf7VazTOlWkU/PzrdAqZou0IIBoMBSZKwFgQ0m02iKGK/38fJKgRBQFBkwcSmJCrBzRwqboUsy6g4Lmk6wcEpfe4WhWc2IE8AhPWQw8Mn+BsbPD0cMRjEJUgQBJwPG5xdXaXf72EBKSQf+IsopRgfTXKlzslaPzX7eDzGTibgVI7d+FoMOELIdhB4naXlZaKowbdK0ev3GQwGPEkS1lZXMcZQr9ex1hIXgItLH1AVVQCyLJtXDlSEQKQpXq2Gfv6yA2xP118fSrcBx/O8jrWWMAy5trXF5uYmUkgGg0HespUiUYrA98speParKR/GcpFiWqhkh3xQ2p5V+Kbvgu3cIqJjrcX3A7a2trh69ROEEMRxjMUWSo/NfDwNi+L2b1b8NoA5ELAFiEer1aLVaiGKKWgaTlprlNZFoBks9r8qfleAORBrbaderxOGIdZakiRBK421thzFbP4R8lbF7wswB+J5XgfA9+tlf3ibqf9fAHMgYVjvBEHwPymeyn8AhwObjaO0HpgAAAAASUVORK5CYII="},
  {"Void Miner II","iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAEfUlEQVR4nLWXsYvcRhTGfzN+WYZDBGGOsMUVV+QPcOHCRQr/XbHJagsHHLjAuTAp/IekcGFSp0xhUl1hwhbCVsxwDOu3oxSamZW0e+eLQx4Mq5VG+r73zffeSOblLy8BqE4qxqGqZQCISBk5vn/ypEmHDV8Y8vkph/HDatUAKyeCDmRXicT6fyXw47NnDbDKSpzWNQq0bUsIoVHVJu50zb9Q5E4EXlxeFuC6rpHFgrZtabuuLNFyucR7z8e/u5WqruKgxmeJ3ErgxeVlo6OMY4x478FaAGKMWGOIMdJ9+ICqIrJAZME2XK/usjRHCfz0/Pk+46oGFO89PYAx9DFiAAPDuUTGGIMxw5mqGkzded+oaoPqUSITAj9fXDTAyjmHiBR5/0uICAIoNGEgMSFiS9YXF30Gr+ua8/NzECEEjw+hZHqX6PueoEoIAYDT5RJXVbmEG/bC7RXwXVeyDiHQdR2IcHp6ivd+WPsRQN/35fhYOHG4Smi7js1mg6oSVUvGcU4gN5gM5JxDnGOz2dyaqTHmKImgAd/tm1mMc0idElDAJbcHVXwISAgHHdA5R1VVB8TquiaEUBIIIQweSsBiLbJYlGsl8XKkCgnIiaDpAXlyNqYf3TzJOIGXjFWxGLD39mDyVTL2vn4mVaCqfPt4CcDbNxtQ3dd/JpLISfIHwGazwXtfyMYYsSNg51y5vl+KuQKJQAiB6rFw+giunioCWGsH4JEiIsL206fJpjV/OKSKCAFjTLkvhADWHBIA+J23VCK84z11uE/lHDA0lkwgqJYhJEcbg713D5fme+8Hofu+EBvvpDlKH8hNx1052it/MLH9rqV73BUvyHBTar97k6oOXdOmjLMKWYkw85BlFtWV4+zVkuWrb8o5BR5uHnF2dsbbp38Szq8By7E+qarYVJp36ReHmqgiIVD/AeNCa9uWB+8e8uDdQ97Uv+HpyrUYYwEe+2AMOiZzqwKoQgjY9+8n504WC74+OcHGyLI9HXRJyxZjnKzvPPObsp8ooAy1LKrcv74eYe+F3rTtAGg5kF9E2O52E9C5/NbaUgUGc6iAE0FF+Ov+fT6enEwArq6u0BBYptqfM8g1Ps92TqZ0yLkCuRNmEtmrGiMCdN7z6+vX1HU9AYgwtNsR0LHs+74/ur0fmDCvpThXGkxIUom1+K4DhpciJSIxYu2hlcbZ5zg27+DMuFbzjigiQ6Z9PyDnB80ymiswr4JjMWlEYfTAEMKwIzJ4w4mU5uKcOzChc27igTGBvJ/EGNlutzcqYFS1CaoHm1BI/3MXDCEkEw7LFWMs/T6PMZGsaPJAA5hjBGB4VzOquh5AFBsjcbvl+vqa7XY7+zra6zDu98d6PtBYa421dj32wnH3JJYxxvU2SZe73biMxssgIhhjJjumqrLb7XLGR1/NbyIwIaKqa1Vlu92Ovhd1YBD3bz0ZNI1bge9KYEIEWBeADJh+c/XsdrvGDLEee2I+/i2BCRFVXWvYL0A2l4gYEVmP3yNvGjm+6Os4EcmjB9bcsuEcjSTCP9t9Wvi5IzRfAAAAAElFTkSuQmCC"},
  {"Void Miner I","iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAFCElEQVR4nJ2XP4tkxxXFf/24DGW5wM9SYxo0oA4WtOAJNhjwBhtsqMDg1KEDg/UBHAhs2J7YH8DO7A/hwIECBwo2UCDDYhqzwQQddPAQLyiJq+Ho2UFVvT+9vZpZFxRvuv7dc8+591bN6uef/JF3af2//ooQCL77+NNdGd79wJYfbObev/Om7z/+/Q70wiyCHHn3AmkH3LzrWauPnv7mwYu/aX+xQ8VwiCgdQYIQIR3wdITMxoOBrD66/vW9i77b/GoH/gKLgCH1jN5LgCAd8pz3yDvgYYysPrz65Vsnv3/8u+JxyF5KSJ69xpcAlPJ4mfN0ROl+IKsPHj1/Y/BH13/YSXphoS0jKp8KwIvRCqCAmoGT93n9PYysfnr5ZPzxk+d/3qkGl0UgH/CuAIRDAVAdUDpmICfBOgL48bM//dcsEto1kvC+w+J6NCZVg+ck8Mn7CkBeMCfoD2Ahz6Xb0TaA1V9++AKsxdMWixssZvpV09TGpRMji2bLcWUZzCIKMceDUgaCRnbGU80CmFD3FeoDFrdYaOE0Ds42e3PeQjbuXY0BwDCzwlpaAhAQ1GEGTsC7V2CGxUsstJi1mQV5TkPiwl5lyihr0hG8z5IBEMDIVXQGdgIgYToS01fI1qR4hRNRt0dmWNiMjFg9TNVzjZ7JS7B5KuNhdFGeznI3LZDYPm0Bsf/iH0CLrz9BcrzfYxgWNxDWpRD1o5ZjuhXDYIWxnDkNDWYhM+B+BkBZKDnhubF+BrefHVCbDURTlqa/BTtkWcI6U1x1VjGMgQmGOwCapoFhoKbuWQlqe8meiHHga1q9Py5e+5fIWnrb4hjqD8iORXXP2pvltJOgyUcPDKPxKYWn1swlABFuA93hRCuJ7tmR/ume1l8S05dYiKXapaKzSoCRU62BYVAxPvPXlhnTzI0giK8Dl3/ZsPnbz6ZxxPXhKZeXl+w/+w++uV1E8/jXMDCm5KwKgjIYKhPnADBtME+0r7QY77qOJ4drPn35W9br9eziWR7ISPmw9L6OnZSLNyTAPffua9AAugPdEWMghgA0rLv13O+JqWqEgWEYYBAMFeDw5h5OssDdMYmYvl3CnLGwMFi/VqLbbOZ1NTpjt15mZ2MAoL0itU84rt8nhYsyndV+fXuLuzL9pyBgND4MA8OcjTlQVCrlGQaECOogblD7mNS/grSH/t8QH9En+Pyfn9OWS4qwmSiVirNVgtyGRSzMs+FcHZAwdQTfI1vjcYvHR1jaY8e/g7UQtvTe5wpoVc96WNV9rvXAHJQk7G13AYAskhTBDwQ/EsIaD5d42GLpddnRovpYKalrNjM4zFiZOTfUlD0pRJME3uMWoL3GvCOlPZaOBOsItiaFDSKAH8ATsuVBtd4vqS4xUAO00q/pLpgH4UpKN0pHhKH2KR6uSAq4H4n+ilavCfTTo2IeA8wyQGJgKMVH5VJKDHc9w53vhiG/hk4BQH7TZyCe67ziEzw8Jslw7wg4sXo/K0YTEwnpWwbleJB8NNwMrJrGbppmUv4UwFkgEihc4bYleQZyeqkgLx7nVw/lYdrobtdwsWrsvZvG3qP2+wAsgFCBAB62yLYLCRaBpfok9x1mK8xusHIJzfsDASwZcb+Rd5lwnUZ6fhc0g++axkaq39ZHAKcl4kFAlG6mh6bAOxjudjQXK5qLG5oL7u2lrT7YXgPwjX3IFNE1yHzxHf8Nm9btLGwqsP+r/Q+9fLRKSchPjAAAAABJRU5ErkJggg=="},
 };
 const string packedIndex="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";
 static Stream UnzipPage(byte[] data){
  return new System.IO.Compression.GZipStream(new MemoryStream(data,false),System.IO.Compression.CompressionMode.Decompress);
 }
 static Dictionary<string,int> ReadIconIndex(){
  var result=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
  using(var input=new StreamReader(UnzipPage(Convert.FromBase64String(packedIndex)),Encoding.UTF8)){
   string line;
   while((line=input.ReadLine())!=null){
    int tab=line.LastIndexOf('\t'), id;
    if(tab<1||!int.TryParse(line.Substring(tab+1),out id)||id<0||id>=52928)throw new InvalidDataException();
    result[line.Substring(0,tab)]=id;
   }
  }
  return result;
 }
 static Bitmap BuiltIn(string name){
  string png;
  return bundled.TryGetValue(name.Trim().Trim('[',']').Trim(),out png)?Frame(Convert.FromBase64String(png)):null;
 }
 static Bitmap PageIcon(int id,byte[] packed){
  if(!Verified(packed,"sha256:"+pageHashes[id/1024]))throw new InvalidDataException();
  using(var input=UnzipPage(packed)){
   var rows=new byte[1024];
   for(int tile=0;tile<=id%1024;tile++)
   for(int used=0;used<rows.Length;){
    int got=input.Read(rows,used,rows.Length-used);
    if(got<=0)throw new EndOfStreamException();
    used+=got;
   }
   using(var bmp=new Bitmap(16,16,System.Drawing.Imaging.PixelFormat.Format32bppArgb)){
    var bits=bmp.LockBits(new Rectangle(0,0,16,16),System.Drawing.Imaging.ImageLockMode.WriteOnly,bmp.PixelFormat);
    try{
     for(int y=0;y<16;y++)Marshal.Copy(rows,64*y,IntPtr.Add(bits.Scan0,bits.Stride*y),64);
    }finally{bmp.UnlockBits(bits);}
    using(var ms=new MemoryStream()){
     bmp.Save(ms,System.Drawing.Imaging.ImageFormat.Png);
     return Frame(ms.ToArray());
    }
   }
  }
 }
 async Task<Bitmap> LoadPage(int id){
  int page=id/1024;
  string dir=Path.Combine(Path.GetDirectoryName(cfg),"icons-v1");
  string file=Path.Combine(dir,pageHashes[page]+".gz");
  try{
   var info=new FileInfo(file);
   if(info.Exists&&info.Length<=600000)return PageIcon(id,File.ReadAllBytes(file));
  }catch{} // Corrupted or unavailable cache: fetch the pinned page again.
#if !UPDATE_TEST
  string url="https://raw.githubusercontent.com/yourhe5/GTNH-AE2-Discord/"+IconRevision+"/icons/"+page.ToString(System.Globalization.CultureInfo.InvariantCulture)+".gz";
  var bytes=await art.GetByteArrayAsync(url).ConfigureAwait(false);
  var image=PageIcon(id,bytes);
  try{
   Directory.CreateDirectory(dir);
   string tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
   using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(bytes,0,bytes.Length);
   try{if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);}
   finally{if(File.Exists(tmp))File.Delete(tmp);}
  }catch{} // Cache write failures must not prevent notifications.
  return image;
#else
  await Task.Yield();return null;
#endif
 }
 async Task<Bitmap> ResolveIcon(string name){
  var local=BuiltIn(name);
  if(local!=null)return local;
  int id;
  if(localIcons.Value.TryGetValue(name,out id)||localIcons.Value.TryGetValue(name.Trim('[',']').Trim(),out id)){
   try{return await LoadPage(id).ConfigureAwait(false);}
   catch{if(ItemUrl(name)==null)throw;}
  }
#if !UPDATE_TEST
  string url=ItemUrl(name);
  if(url!=null)return Frame(await art.GetByteArrayAsync(url).ConfigureAwait(false));
#endif
  return null;
 }
 async Task<Bitmap> LoadIcon(Entry entry){
  entry.iconNote="";
  try{
   var image=await Task.Run(()=>ResolveIcon(entry.item.Trim()));
   if(closing){if(image!=null)image.Dispose();return null;}
   if(image==null)entry.iconNote=" · 미등록 아이콘";
   return image;
  }catch{entry.iconNote=" · 아이콘 로딩 실패";return null;}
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
  int[] colors={0x50c897,0xf05f61,0xf39b52,0x8099dd,0xe25676};
  string[] labels={"AE2 제작 완료","Power Fail","서버 연결","게임 종료","비정상 종료"};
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
    if(x.error==null)TextRenderer.DrawText(g,x.sending?"전송 중…":"✓  전송 완료"+x.iconNote,tiny,new Point(left,pos),x.sending?muted:green,TextFormatFlags.NoPadding);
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
 // AE2 chat only supplies the display name and amount. Keep numeric job keys unchanged.
 // GTNH Recipe Browser 2.9.2, f: records, distinct English names without formatting.
 static readonly System.Collections.Generic.HashSet<string> fluidNames =
  new System.Collections.Generic.HashSet<string>(@"1,1-Dimethylhydrazine
1,2-Dimethylbenzene
1,3-Dimethylbenzene
1,4-Butanediol
1,4-Dimethylbenzene
2-Ethyl-1-Hexanol
2-Ethylanthrahydroquinone
2-Ethylanthraquinone
2-Nitrochlorobenzene
3,3-Diaminobenzidine
3,3-Dichlorobenzidine
4-Nitroaniline
Acetaldehyde
Acetic Acid
Acetic Anhydride
Acetone
Acetylene
Acid
Acid Naquadah Emulsion
Acidic Iridium Solution
Acidic Osmium Solution
Activated Netherite
Activated Waste Water
Advanced Glue
Advanced Nitinol Plasma
Agitating Slurry
Air
Alcopops
Allyl Chloride
Almandine Froth
Aluminium Plasma
Americium Plasma
Ammonia
Ammonium
Ammonium Bifluoride
Ammonium Chloride
Ammonium Nitrate Solution
Ammonium Tetrafluoroberyllate
Anaerobic Oil Bacteria Fluid
Aniline
Anthracene
Anti-Knock Agent
Antimony Pentachloride
Antimony Pentachloride Solution
Antimony Pentafluoride
Antimony Pentafluoride Solution
Antimony Plasma
Antimony Trichloride Solution
Apple Juice
Aqua Regia
Ardite Plasma
Argon
Argon Plasma
Arsenic Plasma
Astral Titanium Plasma
Atmospheric Gases
Awakened Draconium Plasma
Awkward Brew
Bacteria
Bacteria Vector
Bacterial Sludge
Barium Plasma
Barnadafis Arboriatoris Fluid
Bastnasite Rarer Earth Oxide Suspension
Bauxite Slurry
Bedrockium Plasma
Beer
Beer Yeast Fluid
Benzene
Beryllium Fluoride
Beryllium Hydroxide
Beryllium Plasma
Binni Bacteria Fluid
Bio Diesel
Biocatalyzed Propulsion Fluid
Biofuel
Biogas
Biomass
Bismuth Plasma
Black Dwarf Matter
Blazing Pyrotheum
Blood
Blue Vitriol Water Solution
Boric Acid
Boron Plasma
Boron Trichloride
Boundless Cosmic Solder
Brew
Brew Gas
Brew Liquid
Bright Lumipod Extract
Brine
Bromine
Bromine Plasma
Burnt LiFBeF2ThF4UF4 Salt
Burnt LiFBeF2ZrF4U235 Salt
Burnt LiFBeF2ZrF4UF4 Salt
Burnt Reactor Fuel I
Burnt Reactor Fuel II
Butadiene
Butane
Butanol
Butene
Butyraldehyde
CN3H7O3 Rocket Fuel
Cadaverine
Cadmium Plasma
Caesium Plasma
Calcium Acetate Solution
Calcium Chloride
Calcium Fluoride
Calcium Plasma
Californium Plasma
Carbon Dioxide
Carbon Disulfide
Carbon Monoxide
Carbon Plasma
Cave Johnsons Grenade Juice
Celestial Tungsten Plasma
Cerium Chloride Concentrate
Cerium Extracting Nano Resin
Cerium Plasma
Cetane-Boosted Diesel
Chalcopyrite Froth
Charcoal Byproducts
Chemical Black Dye
Chemical Blue Dye
Chemical Brown Dye
Chemical Cyan Dye
Chemical Gray Dye
Chemical Green Dye
Chemical Light Blue Dye
Chemical Light Gray Dye
Chemical Lime Dye
Chemical Magenta Dye
Chemical Orange Dye
Chemical Pink Dye
Chemical Purple Dye
Chemical Red Dye
Chemical White Dye
Chemical Yellow Dye
Chilly Sauce
Chloramine
Chlorinated Rare Earth Concentrate
Chlorinated Rare Earth Diluted Solution
Chlorinated Rare Earth Enriched Solution
Chlorine
Chlorine Plasma
Chloroacetic Acid
Chloroacetic Mixture
Chlorobenzene
Chloroform
Chloromethane
Chlorosulfonic Acid
Chocolate Milk
Chromatic Glass Plasma
Chrome Plasma
Cider
Cloud Seed
Coal Gas
Coal Tar
Coal Tar Oil
Cobalt Plasma
Coffee
Combustion Promoter
Common Yeast Fluid
Complexity Catalyst
Computation Base
Concentrated Cloud Seed
Concrete
Condensed Raw Stellar Plasma Mixture
Conditioned Bastnasite Mud
Construction Foam
Copper Plasma
Cosmic Neutronium Plasma
Cracked Radox
Creon Plasma
Creosote Oil
Crushed Ice
Curium Plasma
Cyanoacrylate Polymer
Cyclohexane
Cyclohexanone
Cyclopentadiene
Dark Beer
Dark Chocolate Milk
Degassed Decontaminant-Free Water (Grade 7)
Degenerate Quark Gluon Plasma
Dense Hydrazine Fuel Mixture
Dense Steam
Dense Supercritical Steam
Dense Superheated Steam
Desh Plasma
Destabilization Slurry
Deuterium
Deuterium Plasma
Dew of the Void
Diablo Sauce
Diabolo Sauce
Diaminodiphenylmethane Mixture
Diaminotoluene
Dichloroacetic Acid
Dichlorobenzene
Dichlorosilane
Diethylamine
Diluted Acetone
Diluted Bastnasite Mud
Diluted Hydrochloric Acid
Diluted Monazite Rare Earth Mud
Diluted Monazite Sulfate
Diluted Samarium Rare Earth Solution
Diluted Sulfuric Acid
Diluted Xenoxene
Dimensionally Shifted Superfluid
Dimensionally Transcendent Crude Catalyst
Dimensionally Transcendent Exotic Catalyst
Dimensionally Transcendent Prosaic Catalyst
Dimensionally Transcendent Residue
Dimensionally Transcendent Resplendent Catalyst
Dimensionally Transcendent Stellar Catalyst
Dimethyl Terephthalate
Dimethylamine
Dimethyldichlorosilane
Dinitrogen Tetroxide
Dinitrotoluene
Diphenyl Isophthalate
Diphenylmethane Diisocyanate Mixture
Distilled Water
Doppelkorn
Draconium Plasma
Dragon Blood
Dragonblood Plasma
Drilling Fluid
Dysprosium Chloride Concentrate
Dysprosium Extracting Nano Resin
Dysprosium Plasma
Empty Plasma
Ender Goo
Enriched Bacterial Sludge
Enriched Fertilizer
Enriched Naquadah Goo
Enriched-Naquadah-Rich Solution
Entangled Bedrockium Bose-Einstein Condensate
Entangled Celestial Tungsten Bose-Einstein Condensate
Entangled Chromatic Glass Bose-Einstein Condensate
Entangled Cosmic Neutronium Bose-Einstein Condensate
Entangled Cosmic Solder Bose-Einstein Condensate
Entangled Degenerate Quark Gluon Plasma Bose-Einstein Condensate
Entangled Dimensionally Shifted Superfluid Bose-Einstein Condensate
Entangled Eternity Bose-Einstein Condensate
Entangled Hypogen Bose-Einstein Condensate
Entangled Infinity Bose-Einstein Condensate
Entangled Lossless Phonon Transfer Medium Bose-Einstein Condensate
Entangled MHDCSM Bose-Einstein Condensate
Entangled MagMatter Bose-Einstein Condensate
Entangled Neutronium Bose-Einstein Condensate
Entangled SpaceTime Bose-Einstein Condensate
Entangled Spatially Enlarged Bose-Einstein Condensate
Entangled Tachyon Rich Bose-Einstein Condensate
Entangled Transcendent Metal Bose-Einstein Condensate
Entangled Universium Bose-Einstein Condensate
Entropic Catalyst
Enzyme Solution
Epichlorohydrin
Erbium Chloride Concentrate
Erbium Extracting Nano Resin
Erbium Plasma
Ethane
Ethanol
Ethanol Gasoline
Ethenone
Ether
Ethyl Cyanoacetate
Ethyl Cyanoacrylate (Super Glue)
Ethylbenzene
Ethylene
Ethylene Glycol
Ethylene Oxide
Europium Chloride Concentrate
Europium Extracting Nano Resin
Europium Plasma
Excited Dimensionally Transcendent Crude Catalyst
Excited Dimensionally Transcendent Exotic Catalyst
Excited Dimensionally Transcendent Prosaic Catalyst
Excited Dimensionally Transcendent Resplendent Catalyst
Excited Dimensionally Transcendent Stellar Catalyst
Extreme-Temperature Treated Water (Grade 5)
Fake J&#228;germeister
Fermentation Base
Fermented Bacterial Sludge
Fermented Biomass
Fermented Reedwater
Fermented Wheat
Fermium
Fermium Plasma
Ferrocene Solution
Ferrocene Waste
Fertilizer
Fiery Blood
Filled Cerium Extracting Nano Resin
Filled Dysprosium Extracting Nano Resin
Filled Erbium Extracting Nano Resin
Filled Europium Extracting Nano Resin
Filled Gadolinium Extracting Nano Resin
Filled Holmium Extracting Nano Resin
Filled Lanthanum Extracting Nano Resin
Filled Lutetium Extracting Nano Resin
Filled Neodymium Extracting Nano Resin
Filled Praseodymium Extracting Nano Resin
Filled Samarium Extracting Nano Resin
Filled Terbium Extracting Nano Resin
Filled Thulium Extracting Nano Resin
Filled Ytterbium Extracting Nano Resin
Filtered Bastnasite Mud
Filtered Water (Grade 1)
Fire Resistant Brew
Fire Water
Fish Oil
Fishy Brew
Flerovium Plasma
Flocculated Water (Grade 3)
Flocculation Waste Liquid
Fluid Disease
Fluid Spirit
Fluorescent DNA
Fluorinated Uranium Hexafluoride (F-UF6)
Fluorine
Fluorine Plasma
Fluorine Sparged T Salt
Fluorine Sparged TB Salt
Fluorine-Rich Waste Liquid
Fluoroantimonic Acid
Fluoroform
Flux Goo
Force Plasma
Formaldehyde
Formic Acid
Francium Plasma
Francium Slurry
Fruit Juice
Fuel
Fulvic Acid
Gadolinium Chloride Concentrate
Gadolinium Extracting Nano Resin
Gadolinium Plasma
Gallium Plasma
Gasoline
Gelatin Mixture
Gelid Cryotheum
General Purpose Fermenting Bacteria Fluid
Generic High Proof
Genetic Mutagen
Germanium Plasma
Glen McKenner
Glue
Glycerol
Glyceryl Trinitrate
Gold Plasma
Golden Apple Juice
Golden Cider
Grape Juice
Green Sapphire Juice
Green Vitriol Water Solution
Grossular Froth
Growth Catalyst Medium
Growth Medium
H8N4C2O4 Rocket Fuel
HG-1223
Hafnium Plasma
Hafnium Tetrachloride Solution
Harming Brew
Healing Brew
Heated Bauxite Slurry
Heated Fulvic Acid
Heated Water
Heavy Fuel
Heavy Naquadah Fuel
Heavy Oil
Heavy Radox
Helium
Helium Plasma
Helium Sparged U Salt
Helium-3
Helium-3 Plasma
Hexachlorodisilane
Hexafluorosilicic Acid
High Octane Gasoline
Hollow Tears
Holmium Chloride Concentrate
Holmium Extracting Nano Resin
Holmium Plasma
Holy Water
Honey
Hootch
Hops Juice
Hot Frying Oil
Hot Ruthenium Tetroxide Solution
Hot Sauce
Hot Super Coolant
Hydrated Ammonium Nitrate Slurry
Hydrazine
Hydrochloric Acid
Hydrofluoric Acid
Hydrogen
Hydrogen Chloride Mix
Hydrogen Cyanide
Hydrogen Peroxide
Hydrogen Plasma
Hydrogen Sulfide
Hypochlorous Acid
Hypogen Plasma
IC2 Coolant
IC2 Hot Coolant
Ice Tea
Ichorium Plasma
Idun&#39;s Apple Juice
Impure Ferrocene Mixture
Impure Francium Solution
Impure Molten Salt Base
Inactive Cosmic Solder
Indigo Dye
Indium Concentrate
Indium Plasma
Industrial Strength Hydrofluoric Acid
Industrial Strength Hydrogen Chloride
Infinity Plasma
Invisible Brew
Iodine
Iodine Plasma
Iridium Plasma
Iron II Chloride
Iron III Chloride
Iron Plasma
Isobutyraldehyde
Isoprene
Isopropylbenzene
Jet Fuel A
Jet Fuel No.3
Kerogen
Kerosene
Korn
Krypton
Krypton Plasma
LFTR Fuel 1
LFTR Fuel 2
LFTR Fuel 3
LFTR Fuel Base
LPG
Lame Brew
Lanthanum Chloride Concentrate
Lanthanum Extracting Nano Resin
Lanthanum Plasma
Latex
Latte
Lava
Lead Plasma
Lead-Zinc Solution
Lemon Juice
Lemonade
Leninade
Life Essence
Light Fuel
Light Naquadah Fuel
Light Oil
Light Radox
Lightly Cracked Heavy Naquadah Fuel
Lightly Cracked Light Naquadah Fuel
Lightly Cracked Naquadah Asphalt
Lightly Cracked Naquadah Gas
Lightly Hydro-Cracked Butadiene
Lightly Hydro-Cracked Butane
Lightly Hydro-Cracked Butene
Lightly Hydro-Cracked Ethane
Lightly Hydro-Cracked Ethylene
Lightly Hydro-Cracked Heavy Fuel
Lightly Hydro-Cracked Light Fuel
Lightly Hydro-Cracked Naphtha
Lightly Hydro-Cracked Propane
Lightly Hydro-Cracked Propene
Lightly Hydro-Cracked Refinery Gas
Lightly Steam-Cracked Butadiene
Lightly Steam-Cracked Butane
Lightly Steam-Cracked Butene
Lightly Steam-Cracked Ethane
Lightly Steam-Cracked Ethylene
Lightly Steam-Cracked Heavy Fuel
Lightly Steam-Cracked Light Fuel
Lightly Steam-Cracked Naphtha
Lightly Steam-Cracked Propane
Lightly Steam-Cracked Propene
Lightly Steam-Cracked Refinery Gas
Limoncello
Liquid Air
Liquid Argon
Liquid Blueslime
Liquid Crystal Kevlar
Liquid DNA
Liquid Death
Liquid Ender
Liquid Glass
Liquid Helium
Liquid Hydrogen
Liquid Methane
Liquid Nitrogen
Liquid Oxygen
Liquid Primordial Matter
Liquid Resin
Liquid Sodium
Liquid Sunshine
Liquid XP
Liquified Emerald
Lithium Fluoride
Lithium Hydroxide
Lithium Peroxide
Lithium Plasma
Lithium Tetrafluoroberyllate (LFTB)
Lossless Phonon Transfer Medium
Low Quality Naquadah Emulsion
Low Quality Naquadah Solution
Low Quality Naquadria Sulphate
Lubricant
Lutetium Chloride Concentrate
Lutetium Extracting Nano Resin
Lutetium Plasma
MTBE Reaction Mixture (Butane)
MTBE Reaction Mixture (Butene)
Magic Plasma
Magnesium Plasma
Manganese Plasma
Mash
Mc Guffium 239
Mead
Meat Extract
Melon Juice
Mercury
Mercury Plasma
Meteoric Iron Plasma
Methane
Methanol
Methyl Acetate
Methylamine
Milk
Mineral Water
Mob Essence
Moderately Cracked Heavy Naquadah Fuel
Moderately Cracked Light Naquadah Fuel
Moderately Cracked Naquadah Asphalt
Moderately Cracked Naquadah Gas
Moderately Hydro-Cracked Butadiene
Moderately Hydro-Cracked Butane
Moderately Hydro-Cracked Butene
Moderately Hydro-Cracked Ethane
Moderately Hydro-Cracked Ethylene
Moderately Hydro-Cracked Heavy Fuel
Moderately Hydro-Cracked Light Fuel
Moderately Hydro-Cracked Naphtha
Moderately Hydro-Cracked Propane
Moderately Hydro-Cracked Propene
Moderately Hydro-Cracked Refinery Gas
Moderately Steam-Cracked Butadiene
Moderately Steam-Cracked Butane
Moderately Steam-Cracked Butene
Moderately Steam-Cracked Ethane
Moderately Steam-Cracked Ethylene
Moderately Steam-Cracked Heavy Fuel
Moderately Steam-Cracked Light Fuel
Moderately Steam-Cracked Naphtha
Moderately Steam-Cracked Propane
Moderately Steam-Cracked Propene
Moderately Steam-Cracked Refinery Gas
Molten Abyssal Alloy
Molten Adamantium
Molten Adamantium Alloy
Molten Ademic Steel
Molten Adluorite
Molten Advanced Nitinol
Molten Aeon Steel
Molten Alduorite
Molten Aluminium
Molten Aluminium Brass
Molten Aluminum
Molten Aluminum Brass
Molten Americium
Molten Amordrine
Molten Ancient Granite
Molten Annealed Copper
Molten Antimony
Molten Arcanite
Molten Arceus Alloy 2B
Molten Ardite
Molten Aredrite
Molten Arsenic
Molten Artherium-Sn
Molten Astral Silver
Molten Astral Titanium
Molten Atomic Separation Catalyst
Molten Attuned Tengam
Molten Awakened Draconium
Molten BArTiMaEuSNeK
Molten Babbit Alloy
Molten Barium
Molten Battery Alloy
Molten Bedrockium
Molten Bedrockium Ingots
Molten Beryllium
Molten Bismuth
Molten Bismuth Bronze
Molten Bisphenol A
Molten Black Bronze
Molten Black Dwarf Matter
Molten Black Granite
Molten Black Metal
Molten Black Plutonium
Molten Black Steel
Molten Black Titanium
Molten Blaze
Molten Blood Infused Iron
Molten Blood Steel
Molten Blue Alloy
Molten Blue Steel
Molten Blutonium
Molten Boron
Molten Borosilicate Glass
Molten Botmium
Molten Brass
Molten Bronze
Molten Caesium
Molten Calcium
Molten Californium
Molten Callisto Ice
Molten Cast Iron
Molten Celestial Tungsten
Molten Cerium
Molten Cerium-doped Lutetium Aluminium Oxygen Blend
Molten Ceruclase
Molten Cheese
Molten Chromatic Glass
Molten Chrome
Molten Chromium Dioxide
Molten Chrysotile
Molten Churitsu
Molten Cinobite A243
Molten Clay Compound
Molten Cobalt
Molten Cobalt Brass
Molten Conductive Iron
Molten Copper
Molten Copper(II) Sulfate
Molten Copper(II) Sulfate Pentahydrate
Molten Cosmic Neutronium
Molten Creon
Molten Crystalline Alloy
Molten Crystalline Pink Slime
Molten Cupronickel
Molten Curium
Molten Cyanoacetic Acid
Molten Dalisenite
Molten Damascus Steel
Molten Dark Steel
Molten Dark Thaumium
Molten Deep Dark Iron
Molten Deep Iron
Molten Desh
Molten Desichalkos
Molten Dogbearium
Molten Draconium
Molten Dragonblood
Molten Duralumin
Molten Duranium
Molten Dysprosium
Molten Eglin Steel
Molten Eglin Steel Base Compound
Molten Electrical Steel
Molten Electrotine
Molten Electrum
Molten Elven Elementium
Molten End Steel
Molten Enderium
Molten Enderium Base
Molten Endium
Molten Energetic Alloy
Molten Energetic Silver
Molten Energy Crystal
Molten Enhanced Galgadorian
Molten Enriched Holmium
Molten Enriched Naquadah
Molten Enriched Naquadah Alloy
Molten Epoxid
Molten Erbium
Molten Eternity
Molten Europium
Molten Exo-Halkonite Steel Preparation Base
Molten Extremely Unstable Naquadah
Molten Fiber-Reinforced Epoxy Resin
Molten Fiery Steel
Molten Flerovium
Molten Fluorite (F)
Molten Fluxed Electrum
Molten Fluxed Obsidian
Molten Force
Molten Gadolinium
Molten Gaia Spirit
Molten Galgadorian
Molten Gallium
Molten Gallium Arsenide
Molten Germanium
Molten Glass
Molten Glowstone
Molten Gold
Molten Grisium
Molten HS188-A
Molten HSLA Steel
Molten HSS-E
Molten HSS-G
Molten HSS-S
Molten Hafnium
Molten Hastelloy-C276
Molten Hastelloy-N
Molten Hastelloy-W
Molten Hastelloy-X
Molten HeLiCoPtEr
Molten Hellish Metal
Molten Hematite
Molten High Durability Compound Steel
Molten Hikarium
Molten Holmium
Molten Hypogen
Molten Ichorium
Molten Incoloy-020
Molten Incoloy-903
Molten Incoloy-DS
Molten Incoloy-MA956
Molten Inconel-625
Molten Inconel-690
Molten Inconel-792
Molten Indalloy 140
Molten Indium
Molten Indium Gallium Phosphide
Molten Infinity
Molten Infinity Catalyst
Molten Infused Gold
Molten Invar
Molten Iodine
Molten Iridium
Molten Iron
Molten Ironwood
Molten Kanthal
Molten Kevlar
Molten Knightmetal
Molten Koboldite
Molten Lafium Compound
Molten Lanthanum
Molten Laurenium
Molten Lead
Molten Ledox
Molten Lithium
Molten Lithium 7
Molten Lithium Chloride
Molten Lumiium
Molten Lumium
Molten Lutetium
Molten MAR-Ce-M200 Steel
Molten MAR-M200 Steel
Molten Magic
Molten Magmatter
Molten Magnalium
Molten Magnesia
Molten Magnesium
Molten Magnetohydrodynamically Constrained Star Matter
Molten Mana Infused Metal
Molten Manasteel
Molten Manganese
Molten Manyullyn
Molten Maraging Steel 250
Molten Maraging Steel 300
Molten Maraging Steel 350
Molten Mellion
Molten Melodic Alloy
Molten Mercassium
Molten Metastable Oganesson
Molten Meteoric Iron
Molten Meteoric Steel
Molten Mithril
Molten Molybdenum
Molten Mysterious Crystal
Molten Mytryl
Molten Naquadah
Molten Naquadah Alloy
Molten Naquadria
Molten Neodymium
Molten Neptunium
Molten Nether Quartz
Molten Neutronium
Molten Nichrome
Molten Nickel
Molten Nickel Aluminide
Molten Nickel-Zinc Ferrite
Molten Niobium
Molten Niobium Carbide
Molten Niobium Nitride
Molten Niobium-Titanium
Molten Nitinol 60
Molten Obsidian
Molten Obzinite
Molten Octiron
Molten Orichalcum
Molten Oriharukon
Molten Orundum
Molten Osmiridium
Molten Osmium
Molten Osmonium
Molten Palladium
Molten Phased Gold
Molten Phased Iron
Molten Phoenixite
Molten Pig Iron
Molten Pikyonium 64B
Molten Platinum
Molten Plutonium 239
Molten Plutonium 241
Molten Plutonium-238
Molten Polonium
Molten Polybenzimidazole
Molten Polycaprolactam
Molten Polyethylene
Molten Polyphenylene Sulfide
Molten Polystyrene
Molten Polytetrafluoroethylene
Molten Polyvinyl Chloride
Molten Potassium
Molten Potassium Chlorate
Molten Potassium Disulfate
Molten Potassium Nitrate
Molten Potin
Molten Praseodymium
Molten Precious Metals Alloy
Molten Prismatic Naquadah
Molten Promethium
Molten Protactinium
Molten Proto-Halkonite Steel Base
Molten Pulsating Iron
Molten Purified Tengam
Molten Quantium
Molten Quantum
Molten Queen&#39;s Gold
Molten Radium
Molten Radox Polymer
Molten Raw Silicon
Molten Realgar
Molten Red Alloy
Molten Red Granite
Molten Red Steel
Molten Redstone
Molten Redstone Alloy
Molten Reinforced
Molten Reinforced Glass
Molten Rhenium
Molten Rhodium
Molten Rhodium-Plated Palladium
Molten Rhugnor
Molten Rose Gold
Molten Rubber
Molten Rubidium
Molten Rubracium
Molten Runite
Molten Ruridit
Molten Ruthenium
Molten Samarium
Molten Samarium(III)-Chloride
Molten Scandium
Molten Selenium
Molten Serpentine
Molten Shadow Iron
Molten Shadow Metal
Molten Shadow Steel
Molten Shijima
Molten Shiny
Molten Shirabon
Molten Signalium
Molten Signalum
Molten Silicon Carbide
Molten Silicon Solar Grade (Poly SI)
Molten Silicone Rubber
Molten Silver
Molten Six-Phased Copper
Molten Sodium Cyanide
Molten Sodium Nitrate
Molten Soldering Alloy
Molten Soularium
Molten SpaceTime
Molten Staballoy
Molten Stainless Steel
Molten Steel
Molten Stellar Alloy
Molten Stellite
Molten Sterling Silver
Molten Strontium
Molten Strontium Hydroxide
Molten Strontium Oxide
Molten Styrene-Butadiene Rubber
Molten Sugar
Molten Sunnarium
Molten Superconductor Base EV
Molten Superconductor Base HV
Molten Superconductor Base IV
Molten Superconductor Base LuV
Molten Superconductor Base MV
Molten Superconductor Base UEV
Molten Superconductor Base UHV
Molten Superconductor Base UIV
Molten Superconductor Base UMV
Molten Superconductor Base UV
Molten Superconductor Base ZPM
Molten TPV-Alloy
Molten Tairitsu
Molten Talonite
Molten Tanmolyium Beta-C
Molten Tantalloy-60
Molten Tantalloy-61
Molten Tantalum
Molten Tantalum Carbide
Molten Tantalum Hafnium Carbide
Molten Tartarite
Molten Technetium
Molten Tellurium
Molten Terbium
Molten Terrasteel
Molten Teslatite
Molten Thallium
Molten Thaumium
Molten Thorium
Molten Thorium 232
Molten Thulium
Molten Tin
Molten Tin Alloy
Molten Titanium
Molten Titansteel
Molten Transcendent Metal
Molten Trinium
Molten Trinium Naquadah Alloy
Molten Trinium Naquadah Carbonite
Molten Trinium Titanium Alloy
Molten Tritanium
Molten Tumbaga
Molten Tungsten
Molten Tungsten Titanium Carbide
Molten Tungstencarbide
Molten Tungstensteel
Molten Ultimet
Molten Universium
Molten Unstable Ingots
Molten Uranium 232
Molten Uranium 233
Molten Uranium 235
Molten Uranium 238
Molten Vanadium
Molten Vanadium-Gallium
Molten Vanadiumsteel
Molten Vibrant Alloy
Molten Vinteum
Molten Vivid Alloy
Molten Void Metal
Molten Vulcanite
Molten Vyroxeres
Molten Watertight Steel
Molten White Dwarf Matter
Molten Wood&#39;s Glass
Molten Yellorium
Molten Ytterbium
Molten Yttrium
Molten Yttrium Barium Cuprate
Molten Zectium
Molten Zeron-100
Molten Zinc
Molten Zircaloy-2
Molten Zircaloy-4
Molten Zirconium
Molten Zirconium Carbide
Molten Zn-Th Alloy
Molybdenum Plasma
Monazite Froth
Monomethylhydrazine
Muddy Bastnasite Rare Earth Solution
Muddy Monazite Rare Earth Solution
Muddy Samarium Rare Earth Solution
Mundane Brew
Mushroom Soup
Mutagen
Mutated Living Solder
N-Methyl-2-pyrrolidone
NULL Plasma
Naphtha
Naphthalene
Naphthenic Acid
Naquadah Asphalt
Naquadah Based Liquid Fuel MkI
Naquadah Based Liquid Fuel MkI (Depleted)
Naquadah Based Liquid Fuel MkII
Naquadah Based Liquid Fuel MkII (Depleted)
Naquadah Based Liquid Fuel MkIII
Naquadah Based Liquid Fuel MkIII (Depleted)
Naquadah Based Liquid Fuel MkIV
Naquadah Based Liquid Fuel MkIV (Depleted)
Naquadah Based Liquid Fuel MkV
Naquadah Based Liquid Fuel MkV (Depleted)
Naquadah Based Liquid Fuel MkVI
Naquadah Based Liquid Fuel MkVI (Depleted)
Naquadah Emulsion
Naquadah Gas
Naquadah Goo
Naquadah Plasma
Naquadah Solution
Naquadah-Adamantium Solution
Naquadah-Rich Solution
Naquadria Goo
Naquadria Plasma
Naquadria-Rich Solution
Natural Gas
Nefarious Gas
Nefarious Oil
Neodymium Chloride Concentrate
Neodymium Extracting Nano Resin
Neodymium Plasma
Neon
Neon Plasma
Neptunium Hexafluoride
Neptunium Plasma
Nether Air
Nether Semifluid
Netherrack Froth
Neutronium Plasma
Nickel Froth
Nickel Plasma
Nickel Sulfate Water Solution
Nickel Tetracarbonyl
Night Vision Brew
Niobium Plasma
Nitration Mixture
Nitric Acid
Nitric Monazite Leached Concentrate
Nitric Oxide
Nitric-Leached Monazite Mixture
Nitrobenzene
Nitrogen
Nitrogen Dioxide
Nitrogen Plasma
Nitrogen Tetroxide
Nitrogenated Bastnasite Rarer Earth Oxides
Nitrogenated Monazite Rare Earth Concentrate
Nitromethane
Nitrous Oxide
Noble Gases
Notches Brew
Nuclear Waste
Nutrient Distillation
Octane
Oganesson
Oil
Old Man Snitches glitched Diablo Sauce
Oriharukon Plasma
Osmium Plasma
Osmium Solution
Oxalic Acid
Oxygen
Oxygen Plasma
Ozonated Water (Grade 2)
Ozone
P-507
Pahoehoe Lava
Palladium Enriched Ammonia
Palladium Plasma
Penicillin
Pentlandite Froth
Phenol
Phosgene
Phosphoric Acid
Phosphorous Uranium Hexafluoride (P-UF6)
Phosphorus Pentachloride
Phosphorus Plasma
Phosphorus Trichloride
Phosphorus-Chlorine Mixture
Phthalic Acid
Pig Iron
Pine Oil
Pirate Brew
Placeholder
Platinum Concentrate
Platinum Froth
Platinum Plasma
Plutonium 239 Plasma
Plutonium 241 Plasma
Plutonium Based Liquid Fuel
Plutonium Based Liquid Fuel (Depleted)
Plutonium Based Liquid Fuel (Excited State)
Plutonium-238 Plasma
Poison
Poisonous Brew
Poisonous Slurry
Pollution
Polonium Plasma
Polyaluminium Chloride
Polymerase
Polymerizing Bacteria
Polyurethane
Polyurethane Resin
Polyvinyl Acetate
Poor Nether Waste
Potassium Permanganate Solution
Potassium Plasma
Potato Juice
Praseodymium Chloride Concentrate
Praseodymium Extracting Nano Resin
Praseodymium Plasma
Pressurized Water
Prismarine Solution
Prismarine-Contaminated Hydrogen Peroxide
Prismarine-Contaminated Nitrobenzene Solution
Prismarine-Rich Nitrobenzene Solution
Prismatic Acid
Prismatic Gas
Prismatic Naquadah Composite Slurry
Promethium Chloride Concentrate
Promethium Plasma
Propane
Propene
Propionic Acid
Protactinium Plasma
Protein
Protomatter
Purifying Fluid
Purple Drink
Putrescine
Pyrope Froth
RP-1
Radium Plasma
Radon
Radon Plasma
Radox Gas
Radox Polymer
Raisin Juice
Raw Bio Catalyst Medium
Raw DNA
Raw Gasoline
Raw Growth Catalyst Medium
Raw Oil
Raw Radox
Raw Silicon Plasma
Reactive-Ion Etching Mixture
Real J&#228;germeister!
Red Mud
Red Mud Slurry
Redstone Froth
Redstone Plasma
Reed Water
Refined Glue
Refinery Gas
Regenerating Brew
Resin
Rhenium Plasma
Rhodium Filter Cake Solution
Rhodium Plasma
Rhodium Salt Solution
Rhodium Sulfate
Rhodium Sulfate Solution
Rhugnor Plasma
Rich Nether Waste
Rocket Fuel
Rp-1 Rocket Fuel
Rubidium Plasma
Ruby Juice
Rum
Runite Plasma
Ruthenium Plasma
Ruthenium Tetroxide
Ruthenium Tetroxide Solution
Salt Water
Samarium Chloride Concentrate
Samarium Extracting Nano Resin
Samarium Plasma
Samarium Rare Earth Mud
Sap
Sapphire Juice
Saturated Phononic Crystal Solution
Scandium Plasma
Scotch
Seared Stone
Seaweed Broth
Seaweed Byproducts
Seaweed Concentrate
Seed Oil
Selenious Acid
Selenium Dioxide
Selenium Hexafluoride
Selenium Plasma
Semi-Stable Antimatter
Severely Cracked Heavy Naquadah Fuel
Severely Cracked Light Naquadah Fuel
Severely Cracked Naquadah Asphalt
Severely Cracked Naquadah Gas
Severely Hydro-Cracked Butadiene
Severely Hydro-Cracked Butane
Severely Hydro-Cracked Butene
Severely Hydro-Cracked Ethane
Severely Hydro-Cracked Ethylene
Severely Hydro-Cracked Heavy Fuel
Severely Hydro-Cracked Light Fuel
Severely Hydro-Cracked Naphtha
Severely Hydro-Cracked Propane
Severely Hydro-Cracked Propene
Severely Hydro-Cracked Refinery Gas
Severely Steam-Cracked Butadiene
Severely Steam-Cracked Butane
Severely Steam-Cracked Butene
Severely Steam-Cracked Ethane
Severely Steam-Cracked Ethylene
Severely Steam-Cracked Heavy Fuel
Severely Steam-Cracked Light Fuel
Severely Steam-Cracked Naphtha
Severely Steam-Cracked Propane
Severely Steam-Cracked Propene
Severely Steam-Cracked Refinery Gas
Short Mead
Silane
Silane-Nitrogen Plasma Mixture
Silicon Oil
Silicon Tetrachloride
Silicon Tetrafluoride
Silver Plasma
Six-Phased Copper Plasma
Sludge
Sluice Juice
Sodium Fluoride
Sodium Formate
Sodium Persulfate
Sodium Plasma
Sodium Potassium
Sodium Tungstate
Sodiumfluorosilicate
Solar Salt (Cold)
Solar Salt (Hot)
Solid Acid Catalyst Mixture
Soul Infused Medium
Spatially Enlarged Fluid
Spessartine Froth
Sphalerite Froth
Splash Fire Resistant Brew
Splash Fishy Brew
Splash Harming Brew
Splash Healing Brew
Splash Invisible Brew
Splash Lame Brew
Splash Night Vision Brew
Splash Poisonous Brew
Splash Regenerating Brew
Splash Strength Brew
Splash Swiftness Brew
Splash Weakening Brew
Squid Ink
Stabilised Baryonic Matter
Stable Molten Salt Base
Stagnant Waste Water
Stargate Crystal Slurry
Steam
Steam-Cracked Bastnasite Mud
Sterilized Bio Catalyst Medium
Strength Brew
Stretched Fire Resistant Brew
Stretched Fishy Brew
Stretched Invisible Brew
Stretched Lame Brew
Stretched Night Vision Brew
Stretched Poisonous Brew
Stretched Regenerating Brew
Stretched Splash Fire Resistant Brew
Stretched Splash Fishy Brew
Stretched Splash Invisible Brew
Stretched Splash Lame Brew
Stretched Splash Night Vision Brew
Stretched Splash Poisonous Brew
Stretched Splash Regenerating Brew
Stretched Splash Strength Brew
Stretched Splash Swiftness Brew
Stretched Splash Weakening Brew
Stretched Strength Brew
Stretched Swiftness Brew
Stretched Weakening Brew
Strong Harming Brew
Strong Healing Brew
Strong Poisonous Brew
Strong Regenerating Brew
Strong Splash Harming Brew
Strong Splash Healing Brew
Strong Splash Poisonous Brew
Strong Splash Regenerating Brew
Strong Splash Strength Brew
Strong Splash Swiftness Brew
Strong Strength Brew
Strong Swiftness Brew
Strontium Plasma
Styrene
Subatomically Perfect Water (Grade 8)
Sugar Whine
Sulfur Dichloride
Sulfur Dioxide
Sulfur Plasma
Sulfur Trioxide
Sulfuric Acid
Sulfuric Apatite Mix
Sulfuric Coal Tar Oil
Sulfuric Gas
Sulfuric Heavy Fuel
Sulfuric Light Fuel
Sulfuric Lithium Mix
Sulfuric Naphtha
Sulfurous Acid
Super Coolant
Super Heavy Radox
Super Light Radox
Supercritical Steam
Superheated Steam
Sweet Coffee
Sweet Jesus Latte
Sweet Latte
Sweet Tea
Swiftness Brew
TCetiEis Fucus Serratus Fluid
Tachyon Rich Temporal Fluid
Tantalum Plasma
Tea
Technetium Hexafluoride
Technetium Plasma
Tellurium Plasma
Terbium Chloride Concentrate
Terbium Extracting Nano Resin
Terbium Plasma
Terephthalic Acid
Tetrafluoroethylene
Tetranitromethane
Thallium Plasma
Thick Brew
Thionyl Chloride
Thorium 232 Plasma
Thorium Based Liquid Fuel
Thorium Based Liquid Fuel (Depleted)
Thorium Based Liquid Fuel (Excited State)
Thorium Depleted Molten Salt (T Salt)
Thorium Elution Adsorbent
Thorium Hexafluoride
Thorium Nitrate
Thorium Plasma
Thorium Tetrachloride
Thorium Tetrafluoride
Thorium-232 Tetrafluoride
Thorium-Beryllium Depleted Molten Salt (TB Salt)
Thulium Chloride Concentrate
Thulium Extracting Nano Resin
Thulium Plasma
Tin Plasma
Titanium Plasma
Titaniumtetrachloride
Toluene
Toxic Air
Toxic Slurry
Trichloroacetic Acid
Trichlorosilane
Trimethyl Borate
Trimethylamine
Tritanium Plasma
Tritium
Tritium Plasma
Tungsten Plasma
Turpentine
UU Amplifier
UU-Matter
Ultra Contaminated Gas
Ultraviolet Treated Electrically Neutral Water (Grade 6)
Unformed Fluorophlogopite
Unformed Hexanite
Unknown Liquid
Unknown Nutrient Agar
Uranium 232 Plasma
Uranium 233 Plasma
Uranium 235 Plasma
Uranium 238 Plasma
Uranium Based Liquid Fuel
Uranium Based Liquid Fuel (Depleted)
Uranium Based Liquid Fuel (Excited State)
Uranium Depleted Molten Salt (U Salt)
Uranium Hexafluoride
Uranium Tetrafluoride
Urea Mix
Vanadium Plasma
Vapor of Levity
Very Heavy Oil
Vinegar
Vinyl Acetate
Vinyl Chloride
Vishroom Soup
Vodka
Wash
Waste Liquid
Water
Water Mixed Black Dye
Water Mixed Blue Dye
Water Mixed Brown Dye
Water Mixed Cyan Dye
Water Mixed Gray Dye
Water Mixed Green Dye
Water Mixed Light Blue Dye
Water Mixed Light Gray Dye
Water Mixed Lime Dye
Water Mixed Magenta Dye
Water Mixed Orange Dye
Water Mixed Pink Dye
Water Mixed Purple Dye
Water Mixed Red Dye
Water Mixed White Dye
Water Mixed Yellow Dye
Weakening Brew
Weed-EX 9000
Wet Concrete
Wheaty Hops Juice
Wheaty Juice
White Dwarf Matter
Wine
Wine Yeast Fluid
Wood Gas
Wood Tar
Wood Vinegar
Xenon
Xenon Plasma
Xenoxene
Ytterbium Chloride Concentrate
Ytterbium Extracting Nano Resin
Ytterbium Plasma
Yttrium Plasma
Zinc Plasma
Zirconium Plasma
Zirconium Tetrachloride Solution
Zirconium Tetrafluoride
eColi Bacteria Fluid
fluid.mushroomStew
fluid.redplasma
fluidBlockSludge
fuelgc
gamma-Butyrolactone
oilgc
pH Neutralized Water (Grade 4)".Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries),StringComparer.OrdinalIgnoreCase);
 static string FormatQuantity(string name,string count){
  long number;
  if(long.TryParse(count.Replace(",",""),out number))count=number.ToString("N0",System.Globalization.CultureInfo.InvariantCulture);
  return count+(fluidNames.Contains(ItemKey(name))?"ml":"개");
 }
 Entry CraftEntry(string message){
  var parts=message.Split('\n');
  var split=parts[1].LastIndexOf(" × ",StringComparison.Ordinal);
  string name=parts[1].Substring(0,split).Trim().Trim('[',']');
  string count=parts[1].Substring(split+3);
  count=FormatQuantity(name,count);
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
   if(x.item!=null&&flags[4]=='1'&&x.icon==null)x.icon=await LoadIcon(x);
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
   Lock(true);try{
    if(x.pending==null)await Deliver(x);
    else if(journal.queue.Contains(x.pending)&&flags[0]=='1')await SendPending(x.pending,x);
   }catch{Note("전송 상태 저장을 확인하세요.");}finally{Lock(false);}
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
  string[] options={"제작 완료 (Follow만)","Power Fail","서버 연결 끊김","게임 종료 · 충돌","아이템 아이콘"};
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
 bool ConfirmTarget(){
  selecting=true;
  try{return MessageBox.Show("대기 중인 알림 "+journal.queue.Count+"건도 새 웹후크로 전송할까요?","전송 위치 변경",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;}
  finally{selecting=false;}
 }
 void SaveSettings(){
  string url=hook.Text.Trim();
  if(path.Text.Equals(followPath,StringComparison.OrdinalIgnoreCase)||!File.Exists(path.Text)){ErrorText("클라이언트의 latest.log를 선택하세요.");return;}
  if(journal.queue.Count>0&&activeHook!=url&&!ConfirmTarget())return;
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
  state.Text=watching?(waiting?(followPath!=""&&!followWaiting?"서버 파일 감시 중":"로그 연결 대기"):"감시 중"):Configured?"감시 중지됨":"설정 필요";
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
 // Only the local server's per-player Follow file is accepted as a second input.
 readonly ToolStripMenuItem followMenu=new ToolStripMenuItem("오프라인 Follow");
 readonly ToolStripMenuItem followOff=new ToolStripMenuItem("연결 해제");
 string FollowSetting{get{return Path.Combine(Path.GetDirectoryName(cfg),"follow.dat");}}
 string followPath="";
 Craft offline=new Craft();
 bool followWaiting;
 // A single atomic checkpoint contains the file cursor, unacknowledged deliveries
 // and reconnect receipts. Never store the webhook or server chat in this file.
 public sealed class PendingFollow {
  public string line;
  public int attempts;
  public long due;
 }
 public sealed class FollowJournal {
  public string file;
  public long offset,created;
  public List<PendingFollow> queue=new List<PendingFollow>();
  public List<string> receipts=new List<string>();
  public void Capture(Craft reader,List<string> lines,bool enabled){
   if(enabled)foreach(var msg in lines)queue.Add(new PendingFollow{line=msg});
   offset=reader.pos;created=reader.created.Ticks;
  }
  public PendingFollow Next(long now){
   return queue.Find(p=>p.due<=now);
  }
  public void Failed(PendingFollow p,DateTime now){
   p.attempts=Math.Min(10,p.attempts+1);
   p.due=now.AddSeconds(Math.Min(900,15*(1<<(p.attempts-1)))).Ticks;
  }
 }
 FollowJournal journal=new FollowJournal();
 bool dirtyFollow;
 DateTime healthAt;
 string health="";
 void SaveJournal(){
  if(journal.file==null)return;
  dirtyFollow=true;
  byte[] data=Encoding.UTF8.GetBytes(new JavaScriptSerializer{MaxJsonLength=16777216}.Serialize(journal));
  AtomicWrite(FollowSetting,ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser));
  dirtyFollow=false;
 }
 static void AtomicWrite(string file,byte[] data){
  string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllBytes(tmp,data);
   if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 void RefreshHealth(){
  if(followPath==""||healthAt>DateTime.UtcNow)return;
  healthAt=DateTime.UtcNow.AddSeconds(5);
  string newHealth="서버 응답 대기";
  bool needsUpdate=PreviousServer()!=null;
  repairFollow.Visible=needsUpdate;
  try{
   var f=new FileInfo(followPath+".status");
   if(f.Exists&&f.Length<=64){
    var status=File.ReadAllText(f.FullName).Trim();
    if(status=="STARTING")newHealth="서버 시작 중";
    if(status=="ERROR")newHealth="모드 오류 · 콘솔 확인";
    if(status=="STOPPED")newHealth="서버 종료됨";
    if(status=="READY"&&f.LastWriteTimeUtc>DateTime.UtcNow.AddSeconds(-60))newHealth="서버 연결됨";
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
  if(needsUpdate)newHealth="모드 업데이트 필요";
  if(health!=newHealth){health=newHealth;FollowLabel();}
 }
 const string FollowJar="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";
 static byte[] QuietLog(byte[] raw){
  // Latin-1 preserves every unrelated byte including BOMs and line endings.
  var codec=Encoding.GetEncoding(28591);
  var text=codec.GetString(raw);
  var line=new Regex(@"(?im)^([ \t]*B:CraftingLog[ \t]*=[ \t]*)(true|false)(?=[ \t]*\r?$)");
  if(line.Matches(text).Count!=1)throw new InvalidDataException("CraftingLog 설정을 찾지 못했습니다.");
  return codec.GetBytes(line.Replace(text,"${1}false"));
 }
 static void InstallBridge(string root,string user,bool quiet,bool upgradeOnly=false){
  if(!Regex.IsMatch(user,@"^[a-zA-Z0-9_]{1,16}\z"))throw new InvalidDataException("마인크래프트 닉네임을 확인하세요.");
  string mods=Path.Combine(root,"mods"),config=Path.Combine(root,"config");
  if(!File.Exists(Path.Combine(root,"server.properties"))||!Directory.Exists(mods)||!Directory.Exists(config))
   throw new InvalidDataException("GTNH 서버 폴더를 확인하세요.");
  string jar=Path.Combine(mods,"LocalFollow-1.1.1.jar"),prev=Path.Combine(mods,"LocalFollow-1.1.0.jar"),old=Path.Combine(mods,"LocalFollow-1.0.0.jar");
  byte[] payload=Convert.FromBase64String(FollowJar);
  foreach(var path in Directory.GetFiles(mods,"LocalFollow*.jar")){
   if(path==prev&&Verified(File.ReadAllBytes(path),"sha256:5c5ae06c951e049112bde4286a17c28f90a8ac3b2c91f9b5d4edcaa482588111"))continue;
   if(path==old&&Verified(File.ReadAllBytes(path),"sha256:f3a2fdfb383c142661773dfec44addfdff8ba888326666756dc5421d1514b1ae"))continue;
   if(path==jar&&Convert.ToBase64String(File.ReadAllBytes(path))==FollowJar)continue;
   throw new InvalidDataException("다른 LocalFollow 모드가 있어 설치를 멈췄습니다. 기존 파일을 확인하세요.");
  }
  string nick=Path.Combine(config,"ae2-follow-player.txt");
  string ae=Path.Combine(config,"AppliedEnergistics2","AppliedEnergistics2.cfg");
  var changes=new Dictionary<string,byte[]>();
  if(upgradeOnly&&(!File.Exists(nick)||File.ReadAllText(nick).Trim()!=user||!File.Exists(prev)))
   throw new InvalidDataException("서버 경로나 닉네임이 변경됐습니다. 서버 모드 설치 및 연결을 이용하세요.");
  if(!upgradeOnly&&quiet)changes.Add(ae,QuietLog(File.ReadAllBytes(ae)));
  if(!upgradeOnly)changes.Add(nick,Encoding.UTF8.GetBytes(user+"\r\n"));
  if(!File.Exists(jar))changes.Add(jar,payload);
  if(File.Exists(prev))changes.Add(prev,null);
  if(File.Exists(old))changes.Add(old,null);
  var backup=Path.Combine(root,"LocalFollow-backups",DateTime.Now.ToString("yyyyMMdd-HHmmss-ffff"));
  Directory.CreateDirectory(backup);
  foreach(var pair in changes)if(File.Exists(pair.Key))File.Copy(pair.Key,Path.Combine(backup,Path.GetFileName(pair.Key)));
  var applied=new Stack<string>();
  try{
   foreach(var pair in changes){
    if(pair.Value==null)File.Delete(pair.Key);else AtomicWrite(pair.Key,pair.Value);
    applied.Push(pair.Key);
   }
  }catch{
   foreach(var target in applied){
    var source=Path.Combine(backup,Path.GetFileName(target));
    if(File.Exists(source))AtomicWrite(target,File.ReadAllBytes(source));else File.Delete(target);
   }
   throw;
  }
 }
 string PreviousServer(){
  try{
   if(followPath=="")return null;
   var dir=Directory.GetParent(followPath);
   if(dir==null||dir.Parent==null||!dir.Name.Equals("logs",StringComparison.OrdinalIgnoreCase))return null;
   var root=dir.Parent.FullName;
   if(File.Exists(Path.Combine(root,"server.properties"))&&File.Exists(Path.Combine(root,"mods","LocalFollow-1.1.0.jar")))return root;
  }catch{}
  return null;
 }
 readonly ToolStripMenuItem repairFollow=new ToolStripMenuItem("서버 모드 업데이트 (1.1.1)");
 void UpgradeBridge(){
  if(busy||selecting)return;
  selecting=true;
  try{
   var root=PreviousServer();
   if(root==null){MessageBox.Show("기존 1.1.0 모드를 찾지 못했습니다. 서버 모드 설치 및 연결을 이용하세요.");return;}
   var user=Path.GetFileNameWithoutExtension(followPath).Substring("ae2-follow-".Length);
   if(MessageBox.Show(root+"\n\n서버를 정상 종료했나요? 기존 모드를 백업하고 1.1.1로 교체합니다. 닉네임과 설정은 유지합니다.",
    "오프라인 Follow",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   InstallBridge(root,user,false,true);
   repairFollow.Visible=false;
   healthAt=DateTime.MinValue;health="서버 응답 대기";FollowLabel();
   MessageBox.Show("서버 모드 교체 완료. 서버를 시작하고 앱 감시를 켠 다음 서버 연결됨을 확인하세요.","오프라인 Follow");
  }catch(Exception ex){MessageBox.Show(ex.Message,"서버 모드 업데이트 확인");}
  finally{selecting=false;}
 }
 void SetupBridge(){
  if(busy||selecting)return;
  selecting=true;
  try{
   using(var chooser=new OpenFileDialog{Filter="GTNH 서버|server.properties",Title="서버를 정상 종료한 뒤 server.properties 선택"}){
    if(chooser.ShowDialog()!=DialogResult.OK)return;
    string root=Path.GetDirectoryName(chooser.FileName);
    using(var d=new Form{Text="오프라인 Follow 설치",ClientSize=new Size(454,246),Font=Font,StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
     var nick=new TextBox{Left=20,Top=84,Width=410,MaxLength=16};
     var quiet=new CheckBox{Left=20,Top=122,Width=422,Height=30,Checked=true,Text="AE2 전체 제작 로그 끄기 (CraftingLog)"};
     var stopped=new CheckBox{Left=20,Top=152,Width=415,Height=30,Text="서버를 종료했습니다. 모드 설치와 설정 변경에 동의합니다."};
     var ok=new Button{Left=278,Top=198,Width=150,Height=34,Text="설치 및 연결",Enabled=false,DialogResult=DialogResult.OK};
     stopped.CheckedChanged+=(s,e)=>ok.Enabled=stopped.Checked;
     d.Controls.AddRange(new Control[]{new Label{Left=20,Top=12,Width=415,Height=45,Text=root,AutoEllipsis=true,UseMnemonic=false},
      new Label{Left=20,Top=58,Width=410,Text="마인크래프트 닉네임 (대소문자 구분)"},nick,quiet,stopped,ok});
     if(d.ShowDialog()!=DialogResult.OK)return;
     string user=nick.Text.Trim();
     if(journal.queue.Count>0)throw new InvalidDataException("대기 중인 알림을 전송하고 다시 시도하세요.");
     InstallBridge(root,user,quiet.Checked);
     var logs=Path.Combine(root,"logs");Directory.CreateDirectory(logs);
     var file=Path.Combine(logs,"ae2-follow-"+user+".log");
     if(!File.Exists(file))using(File.Create(file)){}
     if(!file.Equals(followPath,StringComparison.OrdinalIgnoreCase))SetFollow(file,true);
     MessageBox.Show("설치와 연결을 마쳤습니다. 서버를 시작하고 감시를 켠 뒤 트레이에서 서버 연결됨을 확인하세요.","오프라인 Follow");
    }
   }
  }catch(Exception ex){MessageBox.Show(ex.Message+"\n기존 파일은 서버의 LocalFollow-backups 폴더에서 확인하세요.","설치 및 연결 확인");}
  finally{selecting=false;}
 }
 List<string> replay{get{return journal.receipts;}}
 static string ReplayKey(string msg){
  var p=msg.Split('\n');
  if(p.Length!=3)return msg;
  var t=Regex.Match(p[2],@"(\d+):(\d\d):(\d\d)$");
  if(!t.Success)return msg;
  return p[1].TrimStart('[').Replace("] × "," × ")+"\n"+t.Value.TrimStart('0');
 }
 void RememberOffline(string msg){
  if(replay.Count>=2048)replay.RemoveAt(0);
  replay.Add(ReplayKey(msg));
 }
 bool Replayed(string msg){
  return msg.StartsWith("✅")&&replay.Remove(ReplayKey(msg));
 }
 void FollowLabel(){
  followMenu.Text="오프라인 Follow · "+(followPath==""?"꺼짐":followWaiting?"파일 대기":health)+(journal.queue.Count==0?"":" · 대기 "+journal.queue.Count);
  followOff.Enabled=followPath!="";
  if(followPath=="")repairFollow.Visible=false;
 }
 void SetFollow(string file,bool save){
  var reader=new Craft();
  FollowJournal restored=null;
  if(!save&&file.StartsWith("{")){
   restored=new JavaScriptSerializer{MaxJsonLength=16777216}.Deserialize<FollowJournal>(file);
   file=restored.file;
  }
  if(save&&journal.queue.Count>0)throw new InvalidDataException();
  if(file!=""){
   if(!Regex.IsMatch(Path.GetFileName(file),@"^ae2-follow-[a-zA-Z0-9_]{1,16}\.log\z")||
      !Path.IsPathRooted(file)||file.StartsWith(@"\\")||file.Equals(activePath,StringComparison.OrdinalIgnoreCase))
    throw new InvalidDataException();
   if(restored!=null){
    reader.pos=restored.offset;reader.created=new DateTime(restored.created,DateTimeKind.Utc);
   }else if(save||File.Exists(file))reader.Begin(file);
  }
  var prior=journal;
  journal=restored??new FollowJournal{file=file==""?null:file,offset=reader.pos,created=reader.created.Ticks};
  if(save)try{
   Directory.CreateDirectory(Path.GetDirectoryName(cfg));
   if(file=="")File.Delete(FollowSetting);else SaveJournal();
  }catch{journal=prior;dirtyFollow=false;throw;}
  offline=reader;followPath=file;followWaiting=file!=""&&!File.Exists(file);
  repairFollow.Visible=PreviousServer()!=null;
  health="서버 응답 대기";healthAt=DateTime.MinValue;dirtyFollow=false;FollowLabel();
 }
 void InitFollow(ContextMenuStrip menu){
  menu.Items.Add(followMenu);
  followMenu.DropDownItems.Add(repairFollow);
  repairFollow.Visible=false;
  repairFollow.Click+=(s,e)=>UpgradeBridge();
  followMenu.DropDownItems.Add("서버 모드 설치 및 연결",null,(s,e)=>SetupBridge());
  followMenu.DropDownItems.Add("서버 Follow 파일 선택",null,(s,e)=>{
   if(busy)return;
   selecting=true;
   try{
    using(var d=new OpenFileDialog{Filter="AE2 Follow|ae2-follow-*.log",Title="서버 logs 폴더에서 본인 닉네임의 Follow 파일 선택"}){
     if(d.ShowDialog()==DialogResult.OK){if(d.FileName.Equals(followPath,StringComparison.OrdinalIgnoreCase))return;SetFollow(d.FileName,true);Note("오프라인 Follow 파일을 연결했어요.");}
    }
   }catch{Note("서버 logs 폴더의 ae2-follow-닉네임.log 파일을 확인하세요.");}
   finally{selecting=false;}
  });
  followMenu.DropDownItems.Add("대기 알림 관리",null,(s,e)=>{
   if(busy||selecting)return;
   if(journal.queue.Count==0){MessageBox.Show("전송을 기다리는 알림이 없습니다.","오프라인 Follow");return;}
   selecting=true;
   try{
    var choice=MessageBox.Show("대기 중인 알림 "+journal.queue.Count+"건\n\n예  ·  재시도 대기 시간 초기화\n아니요  ·  삭제 확인으로 이동\n취소  ·  그대로 유지","오프라인 Follow",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
    if(choice==DialogResult.Yes){foreach(var p in journal.queue)p.due=0;}
    else if(choice==DialogResult.No&&MessageBox.Show("대기 중인 모든 알림을 삭제할까요? 되돌릴 수 없습니다.","삭제 확인",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
     foreach(var x in entries)if(x.pending!=null)x.error="대기 목록에서 삭제됨";
     journal.queue.Clear();Render();
    }else return;
    FollowLabel();SaveJournal();
   }catch{Note("대기 목록 저장 실패");}finally{selecting=false;}
  });
  followMenu.DropDownItems.Add(followOff);
  followOff.Click+=(s,e)=>{if(!busy)try{SetFollow("",true);}catch{Note("대기 중인 알림 또는 설정 파일 권한을 확인하세요.");}};
  FollowLabel();
#if !UPDATE_TEST
  try{
   if(File.Exists(FollowSetting))SetFollow(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(FollowSetting),null,DataProtectionScope.CurrentUser)),false);
   if(PreviousServer()!=null){
    repairFollow.Visible=true;health="모드 업데이트 필요";FollowLabel();
    Note("서버 종료 후 트레이 → 오프라인 Follow → 서버 모드 업데이트 (1.1.1)");
   }
  }catch{Note("오프라인 Follow 파일을 다시 선택하세요.");}
#endif
 }
 List<string> ReadOffline(){
  if(followPath=="")return new List<string>();
  try{
   var lines=offline.Read(followPath,true);
   if(followWaiting){followWaiting=false;FollowLabel();}
   return lines;
  }catch(IOException){}catch(UnauthorizedAccessException){}
  if(!followWaiting){followWaiting=true;FollowLabel();Note("오프라인 Follow 파일 대기 중");}
  return new List<string>();
 }
 void CollectOffline(){
  if(followPath=="")return;
  RefreshHealth();
  if(dirtyFollow)SaveJournal();
  if(journal.queue.Count>=512)return;
  long pos=offline.pos;var created=offline.created;
  var batch=ReadOffline();
  if(offline.pos==pos&&created==offline.created)return;
  journal.Capture(offline,batch,flags[0]=='1');
  SaveJournal();FollowLabel();
 }
 async Task SendPending(PendingFollow pending,Entry entry){
  entry.pending=pending;
  await Deliver(entry);
  if(closing)return;
  if(entry.error==null){
   journal.queue.Remove(pending);
   RememberOffline(pending.line);
   entry.pending=null;
  }else{
   journal.Failed(pending,DateTime.UtcNow);
   entry.error+=" · 자동 재시도 예정";
  }
  SaveJournal();FollowLabel();
 }
 DateTime clearReplayAt;
 bool storageWarning;
 async Task PollAlerts(){
  bool ready=false;
  try{CollectOffline();ready=true;storageWarning=false;}
  catch(Exception){if(!storageWarning)Note("오프라인 알림 저장 실패 · 디스크 용량과 권한을 확인하세요.");storageWarning=true;}
  var messages=new List<string>();
  try{
   messages=craft.Read(activePath);
   if(craft.PollClosed(activePath)&&craft.Allow("W",DateTime.UtcNow))messages.Add("W");
   if(waiting){waiting=false;Lock(false);}
  }catch(Exception ex){
   if(!waiting)Note("클라이언트 로그 대기 중 • "+ex.GetType().Name);
   waiting=true;Lock(false);
  }
  if(clearReplayAt!=DateTime.MinValue&&(DateTime.UtcNow>=clearReplayAt||!craft.Reconnecting)){
   clearReplayAt=DateTime.MinValue;
   if(replay.Count!=0){replay.Clear();dirtyFollow=true;}
  }
  if(craft.Reconnecting)clearReplayAt=craft.ReconnectUntil;
  var pending=ready&&flags[0]=='1'?journal.Next(DateTime.UtcNow.Ticks):null;
  if(pending==null&&messages.Count==0)return;
  Lock(true);
  if(pending!=null&&!closing){
   var existing=entries.Find(e=>e.pending==pending);
   var x=existing??EventEntry(pending.line);
   if(x!=null)try{await SendPending(pending,x);}catch(Exception){Note("전송 상태 저장 보류 · 다음 감시 때 다시 저장합니다.");}
  }
  var skipped=new HashSet<PendingFollow>();
  foreach(var msg in messages){
   if(closing)return;
   if(craft.Reconnecting&&msg.StartsWith("✅")){
    if(Replayed(msg)){dirtyFollow=true;continue;}
    var queued=journal.queue.Find(p=>!skipped.Contains(p)&&ReplayKey(p.line)==ReplayKey(msg));
    if(queued!=null){skipped.Add(queued);continue;}
   }
   var x=EventEntry(msg);if(x!=null)await Deliver(x);
  }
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
   var j=list[i];sb.AppendLine("**"+(i+1)+". "+Clean(j.name)+" × "+FormatQuantity(j.name,j.count)+"**  ·  "+j.time.ToString("MM/dd HH:mm")+" 등록");
  }
  if(list.Count==0)sb.AppendLine("등록한 제작이 없어요. /제작 에 품목과 수량을 넣어 등록하세요.");
  return sb+"\n수동 등록 목록 · Follow 완료 로그의 품목과 수량이 일치하면 1건씩 제거돼요. 취소한 항목은 삭제해 주세요.";
 }
 string History(bool powerOnly){
  var sb=new StringBuilder();int count=0;
  for(int i=entries.Count-1;i>=0&&count<10;i--){
   var x=entries[i];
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
  Font=new Font("Malgun Gothic",10);Text=DisplayName+" "+current.ToString(3);ClientSize=new Size(574,432);
  StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
  ControlsUI();
  try{if(File.Exists(cfg)){
   var data=Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(cfg),null,DataProtectionScope.CurrentUser)).Split('\n');
   if(data.Length>=2&&ValidHook(data[1])){activePath=data[0];activeHook=data[1];if(data.Length==3&&Regex.IsMatch(data[2],"^[01]{5}$"))flags=data[2];}
  }}catch{Note("저장된 설정을 읽지 못했습니다. 다시 입력하세요.");}
  client.DefaultRequestHeaders.UserAgent.ParseAdd("GTNH-AE2-Discord/2.5.3");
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
  InitOC(menu);
  InitFollow(menu);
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
  FormClosed+=(s,e)=>{closing=true;StopBot();updates.Stop();timer.Stop();tray.Visible=false;tray.Dispose();client.Dispose();art.Dispose();foreach(var item in entries)if(item.icon!=null)item.icon.Dispose();logoStream.Dispose();tips.Dispose();tiny.Dispose();strong.Dispose();caption.Dispose();};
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
   if(busy||selecting)return;
   try{
    PollOC();
    await PollAlerts();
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
      if(attach){attach=false;x.iconNote=" · Discord 첨부 거절";}else plain=true;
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
    if(FormatQuantity("Bioware Processor","72")!="72개"||
       FormatQuantity("[Molten Soldering Alloy]","1440")!="1,440ml"||
       FormatQuantity("Water Bucket","1")!="1개"||
       FormatQuantity("sulfuric acid","1,000")!="1,000ml"||
       FormatQuantity("Void Miner II","1")!="1개")throw new Exception("Quantity units");
    if(localIcons.Value.Count<53400||!localIcons.Value.ContainsKey("Silver Nanites")||pageHashes.Length!=52)throw new Exception("Icon index");
    if(bundled.Count!=11||!bundled.ContainsKey("Void Miner II")||!bundled.ContainsKey("Ultimate Time Anomaly"))throw new Exception("Machine icons");
    try{using(var bad=PageIcon(0,new byte[]{0})){}throw new Exception("Unexpected icon page accepted");}catch(InvalidDataException){}
    foreach(string machine in bundled.Keys){
     using(var icon=BuiltIn(machine)){
      if(icon==null||icon.Width!=48||icon.Height!=48)throw new Exception("Icon: "+machine);
     }
    }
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
    string mixedLog=Path.Combine(dir,"mixed.log");
    File.WriteAllText(mixedLog,"");
    var followReader=new Craft();followReader.Begin(mixedLog);
    string serverLine="[23:21:10] [Server thread/INFO] [AE2:S]: Completed job for 100xitem.Test@24.";
    string chatLine="[23:21:11] [Client thread/INFO]: [CHAT] Crafting of 64 * Circuit finished in 1s.";
    File.AppendAllLines(mixedLog,new[]{serverLine,"[23:21:10] [Server thread/INFO]: Completed job for 4xitem.Test@1.",
     "[CHAT] <player> Crafting of 64 * Circuit finished in 1s.",chatLine,serverLine,chatLine});
    var followed=followReader.Read(mixedLog);
    if(followed.Count!=2||followed[0]!=Craft.Parse(chatLine)||followed[1]!=followed[0]||followReader.Read(mixedLog).Count!=0)
     throw new Exception("Follow-only filtering");
    string offlineTest=Path.Combine(dir,"ae2-follow-Alex.log");
    string eventLine="[CHAT] Crafting of 64 * Circuit finished in 00:02:03.";
    File.WriteAllLines(offlineTest,new[]{eventLine});
    SetFollow(offlineTest,false);
    if(ReadOffline().Count!=0)throw new Exception("Old events");
    File.AppendAllLines(offlineTest,new[]{serverLine,"[CHAT] Power Fail!",eventLine,eventLine});
    var offlineBatch=ReadOffline();
    if(offlineBatch.Count!=2||ReadOffline().Count!=0)throw new Exception("Offline isolation");
    RememberOffline(offlineBatch[0]);
    if(!Replayed(offlineBatch[1])||Replayed(offlineBatch[1]))throw new Exception("Offline replay");
    SetFollow("",false);File.Delete(offlineTest);
    File.Delete(mixedLog);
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
      if(!post.Contains("attachment://item.png")||!post.Contains("1,024개")||!post.Contains("allowed_mentions"))throw new Exception("Embed");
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
