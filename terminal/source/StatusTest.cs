using System;
using System.Reflection;
using System.Runtime.Serialization;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
class StatusTest{
 static void Assert(bool b){if(!b)throw new Exception("test failed");}
 static void Main(){
 var asm=typeof(Job7).Assembly;
 var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
 try{
 var dir=Bundle.Prepare(".",path,Assembly.Load(File.ReadAllBytes("full/METerminal.exe")));
 Assert(File.Exists(dir+"/assets/frame.png")&&File.ReadAllText(dir+"/OC/me.lua").Contains("CPU7"));
 Assert(Bundle.Prepare(".",path,asm)==dir);
 File.Delete(dir+"/assets/frame.png");
 Bundle.Prepare(".",path,Assembly.Load(File.ReadAllBytes("full/METerminal.exe")));
 Assert(File.Exists(dir+"/assets/frame.png"));
 }finally{if(Directory.Exists(path))Directory.Delete(path,true);}
 Console.WriteLine("PASS standalone, repair, update");
 var stock=Stock.Parse(File.ReadAllBytes("assets/demo.tsv"));
 for(int mask=0;mask<8;mask++)foreach(var type in new[]{"I","F","E","C"}){
  var v=new Stock{type=type,count=5};int flag=type=="I"?1:type=="F"?2:type=="E"?4:0;
  bool show=flag!=0&&(flag&mask)==0;
  Assert(v.Visible(mask,0)==show&&v.Visible(mask,2)==show&&!v.Visible(mask,1));
  v.craft=true;Assert(v.Visible(mask,1)==show);
 }
 Console.WriteLine("PASS all 8 display combinations x 3 views");
 var a=Enumerable.Range(0,400).Select(i=>new Stock{type=i%5==0?"E":"I"}).ToList();
 var b=a.Where(s=>s.Visible(4,0)).ToList();
 foreach(var n in new[]{1,9})foreach(int r in new[]{2,8,16,21}){
 int next=Job7.Anchor(a,b,r,n,100);Assert(b.Skip(next*n).Take(n).Contains(a.Skip(r*n).First(s=>s.type=="I")));
 }
 var f=new Stock{name="Acetic Anhydride",type="F",count=1527000,registry="fluid.aceticanhydride"};
 var msg=Fluids7.Tip(f);Console.WriteLine(msg);
 Assert(msg.Contains("200K")&&msg.Contains("Liquid")&&msg.Contains("(CH3CO)2O")&&msg.Contains("1,527,000"));
 f.name=f.registry="xyz";Assert(!Fluids7.Tip(f).Contains("Temperature"));
 Assert(Job7.Read(File.ReadAllText("source/fixture-me-cpu.tsv"),stock)[0].label=="alpha");
 Assert(Job7.Read("CPU4\nCPU 1\tactiveItems\tIron\t23\nEND",stock).First(j=>j.id=="CPU 1").items.Count==1);
 Console.WriteLine("PASS scroll, formulas, CPU4 and CPU7");
 var t=asm.GetType("Terminal");var obj=FormatterServices.GetUninitializedObject(t);
 GC.SuppressFinalize(obj);
 Action<string,object> set=(key,v)=>t.GetField(key,(BindingFlags)60).SetValue(obj,v);
 Action<string,object[]> call=(key,v)=>t.GetMethod(key,(BindingFlags)60).Invoke(obj,v);
 set("assets","assets");set("stock",stock);set("cpuNote","Demo");
 foreach(string key in new[]{"index","pages","images","aliases","raster","cpuIcons"})set(key,Activator.CreateInstance(t.GetField(key,(BindingFlags)60).FieldType));
 call("LoadIndex",null);
 var flat=t.GetMethod("Flat8",(BindingFlags)60);
 var names9=new[]{"Stone","Dirt","Gravel","Obsidian","Cobblestone","Sand","Glass","Iron Ore","Diamond Ore"};
 var render=t.GetMethod("StockIcon",(BindingFlags)60);
 Assert(stock.Count==548&&stock.Where(x=>x.type!="C").Select(x=>x.name).Distinct().Count()==544);
 Assert(stock.Count(x=>x.type=="F")==58&&stock.Count(x=>x.type=="E")==40);
 Assert(Pixels.DemoRows().SequenceEqual(File.ReadAllBytes("assets/demo.tsv")));
 Assert(Pixels.Mineral(new Stock{registry="gregtech:gt.blockores2",meta="324",type="I",name="local"})=="Naquadah Ore");
 Assert(Pixels.Mineral(new Stock{registry="minecraft:iron_ore",meta="0",type="I",name="Iron Ore"})==null);
 int testCount=0;
 foreach(var item in stock.Where(q=>Pixels.Mineral(q)!=null)){
  testCount++;
  foreach(int size in new[]{32,48,64,96}){
   var data=Pixels.SharpOre(Pixels.Mineral(item),size);
   Assert(data.Length==size*size&&data.Count(p=>p!=0)>size*size/2&&data[0]==0);
   for(int y=0;y<size;y++){
    bool started=false,gap=false;
    for(int x=0;x<size;x++){if(data[y*size+x]==0){if(started)gap=true;}else{Assert(!gap);started=true;}}
   }
  }
 }
 Assert(testCount==52);
 Console.WriteLine("PASS 544 demo entries and "+testCount+" ores across 4 scales");
 string[] sample={"Naquadah Ore","Copper Ore","Iron Ore","Diamond Ore","Osmium Ore","Platinum Ore","Monazite Ore","Nickel Ore"};
 using(var cmp=new Bitmap(828,219))using(var g=Graphics.FromImage(cmp)){
  g.Clear(Color.FromArgb(24,25,28));
  for(int j=0;j<2;j++){
   set("atlasOres",j==0);
   call("Label7",new object[]{g,j==0?"0.7.4":"0.7.5",14,43+j*100,88,1.2f,0xffffff});
   for(int i=0;i<sample.Length;i++){
    int x=108+89*i,y=10+100*j;
    g.FillRectangle(Brushes.Gray,x,y,84,84);
    var icon=(Bitmap)render.Invoke(obj,new object[]{stock.First(e=>e.name==sample[i]),64});
    g.DrawImageUnscaled(icon,x+10,y+10);
   }
  }
  cmp.Save("ores12.png",System.Drawing.Imaging.ImageFormat.Png);
 }
 using(var sheet=new Bitmap(2048,2048))using(var g=Graphics.FromImage(sheet)){
  int at=0;
  foreach(var a12 in stock){
   var icon=(Bitmap)render.Invoke(obj,new object[]{a12,32});Assert(icon!=null);
   g.DrawImageUnscaled(icon,at%64*32,at/64*32);at++;
  }
  sheet.Save("sheet12.png",System.Drawing.Imaging.ImageFormat.Png);
 }
 set("atlasOres",true);
 int count=0;
 foreach(var item in stock){
  var orig=(Bitmap)flat.Invoke(obj,new object[]{item.name,16});
  Assert(orig!=null);
  if(!item.name.EndsWith(" Ore")&&!NativeTiles.Resolve(item).StartsWith("Block"))continue;
  string key=Catalog10.Key(item);if(key==null)continue;
  var raw=Catalog10.PixelsFor(key,32);
  count++;
  foreach(int scale in new[]{2,4,6,8}){
   var dest=(Bitmap)render.Invoke(obj,new object[]{item,scale*16});
   for(int y=0;y<dest.Height;y++)for(int x=0;x<dest.Width;x++)
    if(raw[(2*y+1)/scale*32+(2*x+1)/scale]!=dest.GetPixel(x,y).ToArgb())throw new Exception(item.name);
  }
 }
 Console.WriteLine("PASS catalog pixels: "+count+" blocks at four integer scales");
 if(File.Exists("../r9/assets/mobile.tpl"))Assert(Mobile.Template(File.ReadAllBytes("../r9/assets/mobile.tpl"))==File.ReadAllText("assets/mobile.tpl"));
 Assert(Catalog10.StartLevel(1920,1040)==4&&Catalog10.StartLevel(1366,740)==3&&Catalog10.StartLevel(1280,680)==2);
 int[] stripe=new int[1024];
 for(int x=0;x<32;x++){
  Array.Clear(stripe,0,1024);
  for(int y=0;y<32;y++)stripe[y*32+x]=unchecked((int)0xff00ff00);
  var grid=Catalog10.Scale(stripe,48);
  int coverage=0;
  foreach(int p0 in grid.Take(48)){
   coverage+=((p0>>24)&255);if(p0!=0)Assert((p0&0xffffff)==0x00ff00);
  }
  Assert(coverage==383);
 }
 Console.WriteLine("PASS 32 different stripe positions and transparent edges");
 if(File.Exists("../r10/METerminal.exe")){
 var prior=Assembly.Load(File.ReadAllBytes("../r10/METerminal.exe")).GetType("Catalog10").GetMethod("PixelsFor");
 string[] names11={"Copper Ore","Cobblestone","Nickel Ore","Glass","ME Drive","ME Controller","Crafting Co-Processing Unit","Energy Cell"};
 using(var compare=new Bitmap(790,283))using(var g=Graphics.FromImage(compare)){
  g.Clear(Color.FromArgb(26,27,29));
  for(int row=0;row<3;row++){
   int y=7+row*91,w=row==2?64:48;
   call("Label7",new object[]{g,row==0?"0.7.3":"0.7.4",16,y+15,93,1f,row==0?0xdddddd:0x90efb5});
   call("Label7",new object[]{g,w+" px",16,y+43,93,1f,0xffffff});
   for(int i=0;i<names11.Length;i++){
    var item=stock.First(s=>s.name==names11[i]);string key=Catalog10.Key(item);
    int x=111+i*84;g.FillRectangle(Brushes.Gray,x,y,80,80);
    var icon=row==0?(Bitmap)t.GetMethod("PictureOf",(BindingFlags)60).Invoke(null,new object[]{prior.Invoke(null,new object[]{key,w}),w}):(Bitmap)render.Invoke(obj,new object[]{item,w});
    g.DrawImageUnscaled(icon,x+(80-w)/2,y+(80-w)/2);
    if(row==0)icon.Dispose();
   }
  }
  compare.Save("compare11.png",System.Drawing.Imaging.ImageFormat.Png);
 }
 }
 using(var sheet=new Bitmap(1040,286))using(var g=Graphics.FromImage(sheet)){
  g.Clear(Color.FromArgb(25,26,28));
  for(int i=0;i<9;i++){
   string n=names9[i];var item=stock.First(x=>x.name==n);
   string code=NativeTiles.Resolve(item);
   if(i<7){
    Assert(code=="BlockMC"+n.ToLowerInvariant());
    var real=new Stock{registry="minecraft:"+n.ToLowerInvariant(),meta="0",type="I",name="local"};
    Assert(NativeTiles.Resolve(real)==code);
    real.meta="1";Assert(NativeTiles.Resolve(real)=="");
   }
   for(int k=0;k<2;k++){
    int x=10+i*114,y=10+k*157;
    g.FillRectangle(Brushes.Gray,x,y,104,104);
    var icon=(Bitmap)render.Invoke(obj,new object[]{item,k==0?96:48});
    Assert(icon.Width==(k==0?96:48)&&icon.Width==icon.Height);
    g.DrawImageUnscaled(icon,x+52-icon.Width/2,y+52-icon.Height/2);
    if(k==0)call("Label7",new object[]{g,n,x,124,105,1f,0xffffff});
   }
  }
  sheet.Save("blocks9.png",System.Drawing.Imaging.ImageFormat.Png);
 }
 if(File.Exists("../r8/assets/mobile.tpl"))Assert(Mobile.Template(File.ReadAllBytes("../r8/assets/mobile.tpl"))==File.ReadAllText("assets/mobile.tpl"));
 Console.WriteLine("PASS vanilla blocks, registry, variants, mobile migration");
 var src=(Bitmap)flat.Invoke(obj,new object[]{"Diamond Pickaxe",16});
 foreach(var size in new[]{32,48,64,96,128}){
  int k=size/16;
  var dest=(Bitmap)flat.Invoke(obj,new object[]{"Diamond Pickaxe",size});
  for(int y=0;y<size;y++)for(int x=0;x<size;x++)Assert(src.GetPixel(x/k,y/k)==dest.GetPixel(x,y));
  foreach(var pix in new[]{NativeTiles.Render("BlockDrive",size),Pixels.Ore("Diamond Ore",size)}){
   var ids=Enumerable.Range(0,pix.Length).Where(i=>pix[i]!=0).ToArray();
   int width=ids.Max(i=>i%size)-ids.Min(i=>i%size)+1,height=ids.Last()/size-ids.First()/size+1;
   Assert(Math.Abs(width-height)<=2);
  }
 }
 if(File.Exists("../r7/assets/mobile.tpl"))Assert(Mobile.Template(File.ReadAllBytes("../r7/assets/mobile.tpl"))==File.ReadAllText("assets/mobile.tpl"));
 Console.WriteLine("PASS sprite pixel mapping, block aspect, mobile upgrade");
 set("frame",new Bitmap("assets/frame.png"));set("bar",new Bitmap("assets/thumb.png"));
 var rows="CPU7\nCPU 7\tinfo\t\t9437184\t1472\t0\t\t0\n";
 foreach(var x in stock.Where(s=>s.type=="C"))rows+=x.registry+"\tinfo\t\t1048576\t25\t1\t"+x.name+"\t"+x.count+"\n"+x.registry+"\tactiveItems\t"+x.name+"\t"+x.count+"\n";
 foreach(int i in new[]{2,4,5,6,8,9,11,12})rows+="CPU "+i+"\tinfo\t\t65536\t25\t0\t\t0\n";
 var jobs=Job7.Read(rows+"END",stock);
 set("jobs",jobs);set("selected",jobs[1].id);set("parts7",jobs[1].items);
 using(var bmp=new Bitmap(1000,916))using(var g=Graphics.FromImage(bmp)){
 g.Clear(Color.FromArgb(25,26,28));g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
 call("Draw7",new object[]{g});bmp.Save("status7.png",System.Drawing.Imaging.ImageFormat.Png);
 }
 using(var bmp=new Bitmap(584,296))using(var g=Graphics.FromImage(bmp)){
 g.Clear(Color.FromArgb(25,26,28));g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
 var frame=new Bitmap("assets/frame.png");
 g.DrawImage(frame,new Rectangle(4,5,575,136),117,42,575,136,GraphicsUnit.Pixel);
 call("DrawLine",new object[]{g,"iron ingot",247,35,0xffffff,1.5f});
 using(var border=new Pen(Color.FromArgb(76,17,162),2)){
 g.FillRectangle(new SolidBrush(Color.FromArgb(16,0,16)),124,88,336,196);
 g.DrawRectangle(border,126,90,332,192);}
 int line=0;
 foreach(var v in msg.Split('\n')){
 int rgb=new[]{0x55ffff,0xaaaaaa,0xff5555,0x55ff55,0xaaaaaa,0x5555ff}[line];
 call("DrawLine",new object[]{g,v.TrimStart('@'),137,101+line*29,rgb,1.25f});line++;
 }
 bmp.Save("tip7.png",System.Drawing.Imaging.ImageFormat.Png);
 }
 Console.WriteLine("PASS CPU and tooltip renderer");
 }
}
