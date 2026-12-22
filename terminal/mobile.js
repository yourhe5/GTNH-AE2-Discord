const $=id=>document.getElementById(id),fmt=n=>n.toLocaleString('en-US'),data=bundle.rows,goals={},goal=a=>goals[a.id]??a.g,low=a=>goal(a)>a.v,save=()=>{}
let live=false,sel=0,fav=data.filter(a=>a.star).map(a=>a.id)
const cv=$('screen'),c=cv.getContext('2d'),tex={},q=$('q'),box=$('box'),tip=$('tip'),pop=$('pop')
const font={b:'10101e1111111e',h:'10101619111111',k:'10101214181412','0':'0e11131519110e','1':'040c040404040e','2':'0e11010204081f','3':'1e01010e01110e','4':'02060a121f0202','5':'1f101e0101110e','6':'0608101e11110e','7':'1f010204080808','8':'0e11110e11110e','9':'0e11110f01020c',K:'11121418141211',M:'111b1515111111',B:'1e11111e11111e',T:'1f040404040404',E:'1f10101e10101f',I:'0e04040404040e',C:'0e11101010110e',P:'1e11111e101010',U:'1111111111110e',F:'1f10101e101010',S:'0f10100e01011e',A:'0e11111f111111',R:'1e11111e141211',G:'0e11101711110e',e:'00000e111f100e',r:'00001619101010',m:'00001a15151515',i:'01000101010101',n:'00001e11111111',a:'00000e010f110f',l:'02020202020201',v:'00001111110a04',t:'00040e04040403',o:'00000e1111110e',y:'00001111110f0e',s:'00000f100e011e',g:'00000f110f010e',f:'0304040e040404',u:'0000111111110f',d:'0101010f11110f',p:'00001e111e1010',c:'00000f1010100f',' ':'00000000000000','-':'0000001f000000','.':'00000000000001'}
function word(s,x,y,k,col,shadow=false,right=false){
 x+=ox;let w=a=>({i:1,l:2,t:4,f:4,' ':3,'.':1}[a]||5)
 if(right)k=Math.max(1,Math.floor(k*scale+.35))/scale;if(right)x-=[...s].reduce((v,a)=>v+w(a)+1,0)*k-k
 function draw(x,y,col){c.fillStyle=col;for(let a of s){let bits=font[a]||font[' '];for(let j=0;j<7;j++){let row=parseInt(bits.slice(j*2,j*2+2),16);for(let i=0;i<w(a);i++)if(row&(1<<w(a)-1-i))c.fillRect(x+i*k,y+j*k,k,k)}x+=(w(a)+1)*k}}
 if(shadow){for(const [dx,dy] of [[1,0],[0,1],[-1,0],[0,-1],[1,1]])draw(x+dx/scale,y+dy/scale,'#181818')}draw(x,y,col)
}
let scale=3,cols=9,rows=7,style=0,sort=1,reverse=false,type=0,view=0,pin=false,cpu=false,auto=false,keep=true,pos=0,marks=[],hover=null,result=[],ox=38,r=0,H=0,W=0
let capture=false
function texture(t,u,v,w,h,x,y){let f=t=='ref'?3:1;c.drawImage(tex[t],u,v,w,h,ox+x,y,w/f,h/f)}
function sprite(n,x,y){texture('states',n%16*16,Math.floor(n/16)*16,16,16,x,y)}
function item(a,x,y){texture('icons',a.id%16*16,Math.floor(a.id/16)*16,16,16,x,y)}
function fill(x,y,w,h,col){c.fillStyle=col;c.fillRect(x+ox,y,w,h)}
function zone(x,y,w,h,label,fn,alt){let b={x,y,w,h,label,fn,alt};marks.push(b);if(hover&&b.x==hover.x&&b.y==hover.y){fill(x,y,w,h,'#ffffff1a');c.strokeStyle='#fff6b3';c.lineWidth=1/scale;c.strokeRect(ox+x+.5/scale,y+.5/scale,w-1/scale,h-1/scale)}}
function button(n,x,y,label,fn,active=true){sprite(255,x,y);if(typeof n=='number')sprite(n,x,y);else item(n,x,y);if(!active)fill(x,y,16,16,'#0007');zone(x,y,16,16,label,fn,()=>fn(-1))}
function size(n){
 for(const [v,u] of [[1e12,'T'],[1e9,'G'],[1e6,'M'],[1e3,'k']])if(n>=v&&(v>1000||n>=10000))return (n<10*v?(Math.floor(n*10/v)/10).toFixed(1):Math.floor(n/v))+u
 return String(n)
}
let list=false
const stride=()=>list?1:cols
function count(a,n,x,y){
 const s=n===0&&a.craft?'Craft':n>=1e15?'>999T':size(n),right=Math.round((ox+x+16)*scale),bottom=Math.round((y+34)*scale)
 c.save();c.resetTransform()
 c.font='bold '+Math.round(scale*(s.length>4?4.65:5.15))+'px Consolas, DejaVu Sans Mono, monospace'
 c.textBaseline='middle';c.textAlign='right'
 const w=Math.min(16*scale,Math.ceil(c.measureText(s).width+1.35*scale)),h=Math.round(5.85*scale)
 c.fillStyle='rgba(13,17,24,.86)';c.fillRect(right-w,bottom-h,w,h)
 c.fillStyle='#fff';c.fillText(s,right-.6*scale,bottom-h/2+.25*scale,w-scale)
 c.restore()
}
function line(a,i){
 const x=9,y=18+i*18,w=cols*18-2
 fill(x-0.5,y-.5,w+1,17.9,i%2?'#30343b':'#383e46')
 if(!a)return
 stockIcon(a,x,y)
 c.save();c.beginPath();c.rect(x+ox+18,y,w-20,16);c.clip()
 c.textBaseline='middle';c.font='bold 6.7px Arial, Noto Sans CJK KR, sans-serif';c.fillStyle='#fff'
 let n=a.n
 if(c.measureText(n).width>w-21){while(n.length&&c.measureText(n+'…').width>w-21)n=n.slice(0,-1);n+='…'}
 c.fillText(n,x+ox+19,y+4.6)
 c.fillStyle=low(a)?'#ffc278':a.t=='fluid'?'#95e2ff':'#dce9f0'
 c.font='bold 5.65px Arial, Noto Sans CJK KR, sans-serif';c.fillText((fav.includes(a.id)?'★  ':'')+a.exact+' '+a.u+(low(a)?'   −'+fmt(goal(a)-a.v):a.craft?'   Craft':''),x+ox+19,y+12,w-21)
 c.restore();zone(x,y,w,17,description(a),()=>detail(a),()=>toggle(a))
}
function stockIcon(a,x,y){
 if(a.idx<0){fill(x,y,16,16,'#405467');c.save();c.fillStyle='#fff';c.font='bold 7px Arial, Noto Sans CJK KR, sans-serif';c.fillText([...a.n].slice(0,2).join(''),x+ox+1,y+8,14);c.restore();return}
 texture('icons',a.idx%64*16,(a.idx>>6)*16,16,16,x,y)
}
function jobOf(a){return a.t=='cpu'?[a.id,a.v,a.v]:null}
function esc(s){return String(s).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;')}
function description(a){
 return '<strong>'+esc(a.n)+'</strong><br>'+(a.t=='cpu'?'제작 잔여량':'저장량')+' '+esc(a.exact)+' '+esc(a.u)+(goal(a)?'<br><b>'+(low(a)?fmt(goal(a)-a.v)+' 부족':'목표 달성')+'</b>':'')+'<br><span class=blue>'+esc(a.m)+'</span>'
}
function toggle(a){fav=fav.includes(a.id)?fav.filter(i=>i!=a.id):[a.id,...fav];save();const before=pos;refresh();scrollRows(before)}
function slot(a,x,y){
 if(!a){zone(x,y,16,16,'');return}
 stockIcon(a,x,y)
 const j=cpu&&jobOf(a)
 if(low(a))fill(x+13,y,3,3,"#fc7c3a");if(a.t=="fluid")fill(x,y,1,6,"#a2eaff");if(!cpu&&fav.includes(a.id)){fill(x,y,3,1,'#ffed7d');fill(x,y+1,2,1,'#ffdb42');fill(x,y+2,1,1,'#e7b13f')}
 const value=j?Math.floor(j[2]*(live?0.6:1)):a.v
 if(a.pic==null)count(a,value,x,y)
 zone(x,y,16,16,description(a),()=>detail(a),()=>toggle(a))
}
function filters(){
 const terms=q.value.trim().toLowerCase().split(/\s+/)
 result=data.filter(a=>(cpu?jobOf(a):a.t!="cpu"&&(!type||(type==1)==(a.t!='fluid'))&&[true,!!a.craft,low(a),fav.includes(a.id)][view])&&terms.every(w=>w[0]=='@'?a.m.toLowerCase().includes(w.slice(1)):(a.n+' '+a.k).toLowerCase().includes(w)))
 if(sort)result.sort((a,b)=>sort==1?b.v-a.v:sort==2?a.n.localeCompare(b.n):a.m.localeCompare(b.m))
 if(reverse)result.reverse()
 if(pin&&!cpu)result.sort((a,b)=>Number(fav.includes(b.id))-Number(fav.includes(a.id)))
}
function limit(){return Math.max(0,Math.ceil(result.length/stride())-rows)}
function paint(){
 marks=[];c.setTransform(scale,0,0,scale,0,0);c.imageSmoothingEnabled=false;c.clearRect(0,0,W,H+18)
 c.translate(0,18)
 let bx=22+(cols-9)*9
 fill(bx,-18,150,13,'#090909');fill(bx+1,-18,148,12,'#545454');fill(bx+2,-18,146,10,'#747474')
 word('Item Subsets',bx+43,-17,1,'#ddd',true)
 zone(bx,-18,150,13,'Item Subsets · 표시 항목',subsets)
 
 let add=(cols-9)*18,bottom=16+rows*18
 function strip(v,h,y){texture('terminal',0,v,170,h,0,y);for(let i=0;i<cols-9;i++)texture('terminal',152,v,18,h,170+i*18,y);texture('terminal',170,v,25,h,170+add,y)}
 if(add){texture('terminal',0,0,161,18,0,0);for(let dx=0;dx<add;dx+=18)texture('terminal',114,0,18,18,161+dx,0);texture('terminal',161,0,34,18,161+add,0)}else strip(0,18,0);for(let j=0;j<rows;j++)strip(18,18,18+j*18)
 strip(70,5,bottom)
 c.save();c.translate(0,H);c.scale(1,-1);strip(0,3,0);c.restore()
 word(cpu?'Crafting':'Terminal',8,6,1,'#404040')
 let sortNames=['기본','수량','이름','모드'],viewNames=['전체','제작 가능','목표 미달','즐겨찾기']
 function tool(i,label,fn,changed=false){
  let x=i<6?-18:-36,y=8+i%6*20
  texture('ref',i*48,336,48,48,x,y)
  if(changed){fill(x+1,y+14,14,1,'#a8f5a8')}
  zone(x,y,16,16,label,fn,()=>fn(-1))
 }
 tool(0,'정렬 기준 · '+sortNames[sort],(d=1)=>{sort=(sort+d+4)%4;refresh()},sort!=1)
 tool(1,'표시 항목 · '+viewNames[view],(d=1)=>{view=(view+d+4)%4;cpu=false;refresh()},view!=0)
 tool(2,'정렬 방향 · '+(reverse?'오름차순':'내림차순'),()=>{reverse=!reverse;refresh()})
 if(reverse){sprite(255,-18,48);sprite(49,-18,48)}
 tool(3,'검색 모드 · '+(auto?'자동 입력':'직접 선택'),()=>{auto=!auto;refresh()},auto)
 tool(4,'검색어 기억 · '+(keep?'켬':'끔'),()=>{keep=!keep;remember();refresh()},!keep)
 tool(5,'터미널 크기 · '+['Tall','Small','Full'][style],(d=1)=>{style=(style+d+3)%3;resize()},style!=0)
 tool(6,'아이템 필터',()=>{type=type==1?0:1;cpu=false;refresh()},type==1)
 tool(7,'유체 필터',()=>{type=type==2?0:2;cpu=false;refresh()},type==2)
 tool(8,'즐겨찾기 먼저 표시 · '+(pin?'켬':'끔'),()=>{pin=!pin;cpu=false;refresh()},pin)
 texture('ref',144,396,75,54,170+add,-4)
 zone(170+add,-4,24,19,cpu?'터미널로 돌아가기':'제작 현황',()=>{cpu=!cpu;q.value='';refresh()})
 if(list){for(let i=0;i<rows;i++)line(result[i+pos],i)}else for(let i=0;i<rows*cols;i++)slot(result[i+pos*cols],9+i%cols*18,18+Math.floor(i/cols)*18)
 let x=175+add,y=18+Math.round((rows*18-17)*pos/(limit()||1))
 texture('ref',230,288,36,45,x,y)
 buttons.forEach((b,i)=>{let on=i==5?list:cpu?i==4:view?i==3&&view==3:i==type;b.style.background=on?'#336880':'#30343a';b.setAttribute('aria-pressed',String(on));if(i==5)b.textContent=list?'격자 보기':'목록 보기'})
 $('mode').textContent=bundle.label
  $('labels').textContent=(cpu?'제작 잔여량':(view?viewNames[view]:['전체','아이템','유체'][type]))+' '+result.length+'종　·　'+(result.length?(matchMedia('(pointer:coarse)').matches?'슬롯 터치로 상세 보기':'우클릭으로 핀 지정　·　/ 검색'):'Esc로 초기화')
}
function refresh(){pos=0;hover=null;tip.innerHTML='';filters();paint()}
function resize(){
 let available=innerWidth-10,vertical=Math.max(205,innerHeight-112)
 let base=Math.max(1,Math.min(4,Math.floor(available/235),Math.floor(vertical/193)))
 if(available<620)base=Math.min(2,available/235)
 cols=style==2?Math.min(18,Math.max(10,9+Math.floor((available/base-235)/18))):9
 rows=style==1?7:style==0?11:Math.min(14,Math.max(7,Math.floor((vertical/base-42)/18)))
 H=24+rows*18;W=235+(cols-9)*18
 let ratio=Math.min(available/W,vertical/(H+18),4)
 if(ratio>=3)ratio=Math.floor(ratio)
 scale=Math.max(3,Math.min(7,Math.ceil(ratio*(window.devicePixelRatio||1))))
  cv.width=W*scale;cv.height=(H+18)*scale;box.style.width=W*ratio+'px';box.style.height=(H+18)*ratio+'px'
 Object.assign(q.style,{left:(ox+83)*ratio+'px',top:23*ratio+'px',width:(84+(cols-9)*18)*ratio+'px',height:10*ratio+'px',fontSize:Math.max(14,7*ratio)+'px'})
 refresh()
}
function subsets(){
 $('info').innerHTML='<strong>Item Subsets</strong><p>표시할 항목을 선택하세요.</p>'+['전체','아이템','유체','즐겨찾기','목표 미달','제작 가능'].map((t,i)=>'<button data-filter="'+i+'">'+t+'</button>').join('')
 $('info').querySelectorAll('[data-filter]').forEach(b=>b.onclick=()=>{let i=+b.dataset.filter;pop.close();view=[0,0,0,3,2,1][i];type=i<3?i:0;cpu=false;q.value='';refresh()})
 pop.showModal()
}
function detail(a){
 $('info').innerHTML='<canvas id=large width=80 height=80 style="float:left;margin:0 12px 8px 0;background:#555"></canvas>'+description(a)+'<br><button id=star>'+(fav.includes(a.id)?'★ 핀 해제':'☆ 핀 지정')+'</button>'+('<form id=edit><br>목표 <input type=number min=0 max=9999999999999 required id=target value="'+Number(goal(a))+'"> '+esc(a.u)+' <button>저장</button></form>')
 if(a.idx>=0){const g=$('large').getContext('2d');g.imageSmoothingEnabled=false;g.drawImage(tex.icons,a.idx%64*16,(a.idx>>6)*16,16,16,0,0,80,80)}
 $('star').onclick=()=>{toggle(a);pop.close()}
 $('edit').onsubmit=e=>{e.preventDefault();goals[a.id]=+$('target').value;save();pop.close();refresh()}
 pop.showModal()
}
function localStorageSafe(){try{return localStorage.meSearch||''}catch{return ''}}
function remember(){if(capture)return;try{localStorage.meSearch=keep?q.value:'';localStorage.keepME=keep?'1':'0'}catch{}}
try{keep=localStorage.keepME!='0'}catch{}
function reset(){type=0;view=0;cpu=false;q.value='';remember();refresh()}
q.oninput=()=>{remember();refresh()};q.oncontextmenu=e=>{e.preventDefault();q.value='';remember();refresh()}
document.onkeydown=e=>{if(pop.open)return;if(e.key=='Escape'){reset();q.blur();return}if(e.key=='Enter'){q.blur();return}if(document.activeElement==q)return;if(e.key=='/'){e.preventDefault();q.focus()}else if(auto&&!e.ctrlKey&&!e.metaKey&&!e.altKey&&(e.key.length==1||e.key=='Process'))q.focus()
if(['PageUp','PageDown'].includes(e.key)){e.preventDefault();scrollRows(e.key=='PageUp'?-rows:rows)}}
function coords(e){let b=cv.getBoundingClientRect();return [(e.clientX-b.left)*W/b.width-ox,(e.clientY-b.top)*(H+18)/b.height-18]}
function match(x,y){return marks.find(b=>x>=b.x&&x<b.x+b.w&&y>=b.y&&y<b.y+b.h)}
function scrollRows(n){pos=Math.max(0,Math.min(limit(),pos+n));hover=null;tip.innerHTML='';paint()}
function slide(y){scrollRows(Math.round((y-25)/(rows*18-17)*limit())-pos)}
let drag=false,down=null,slid=false
cv.onpointerdown=e=>{if(e.button)return;let [x,y]=coords(e);cv.setPointerCapture(e.pointerId);drag=x>=173+18*(cols-9)&&x<190+18*(cols-9)&&y>15&&y<18+18*rows;slid=false;down=[x,y];if(drag)slide(y)}
cv.onpointermove=e=>{let [x,y]=coords(e)
 if(drag){slide(y);return}
 if(e.pointerType=='touch'){if(down&&Math.abs(y-down[1])>10){scrollRows(Math.sign(down[1]-y));slid=true;down=[x,y]}return}
 let b=match(x,y)
 if(hover?.x!=b?.x||hover?.y!=b?.y){hover=b;paint()}
 cv.style.cursor=b?.fn?'pointer':'default'
 tip.innerHTML=b?.label||''
 tip.style.left=Math.max(5,e.clientX+16+tip.offsetWidth>innerWidth?e.clientX-18-tip.offsetWidth:e.clientX+16)+'px'
 tip.style.top=Math.min(innerHeight-tip.offsetHeight-6,Math.max(5,e.clientY-18))+'px'}
cv.onpointerup=e=>{if(!drag&&!slid&&down&&e.button===0){let b=match(...coords(e));if(b?.fn&&b==match(...down)){b.fn();if(e.pointerType=='touch'&&!pop.open&&b.x<0)$('labels').textContent=match(...coords(e))?.label.replace(/<[^>]*>/g,' ')||''}}tip.innerHTML='';drag=false;down=null}
cv.onpointercancel=()=>{drag=false;down=null}
cv.onpointerleave=()=>{tip.innerHTML='';hover=null;paint()}
cv.oncontextmenu=e=>{e.preventDefault();let b=match(...coords(e));if(b?.alt)b.alt()}
cv.onwheel=e=>{e.preventDefault();scrollRows(Math.sign(e.deltaY))};$('close').onclick=()=>pop.close()
$('help').onclick=()=>{$('info').innerHTML='<b>ME Terminal</b><p>PC에서 저장한 시점의 재고입니다. 슬롯을 눌러 상세 보기, 위아래로 밀어 스크롤, 망치로 제작 현황을 볼 수 있습니다. 모바일에서 변경한 목표와 핀은 화면을 닫으면 초기화됩니다.</p><small>AE2 화면 및 버튼 텍스처 · AlgorithmX2, Applied Energistics 2 및 GTNH 기여자 · <a href="https://github.com/GTNewHorizons/Applied-Energistics-2-Unofficial/tree/rv3-beta-1104-GTNH/src/main/resources/assets/appliedenergistics2/textures/guis" target="_blank" rel="noopener">원본</a> · <a href="https://creativecommons.org/licenses/by-nc-sa/3.0/" target="_blank" rel="noopener">CC BY-NC-SA 3.0</a> (배치 및 크기 조정, 동일 조건). 아이템은 GTNH 2.9.2 각 모드 제작자 및 GTNH-AE2-Discord 아이콘 자료. 개인용 화면 시안.</small>';pop.showModal()}
const actions=['전체','아이템','유체','★','CPU','목록 보기']
let buttons=[]
function toolbar(){
 if(!document.createElement)return
 const nav=document.createElement('nav')
 nav.style.cssText='display:flex;gap:4px;max-width:100%;margin:0 auto 8px;padding:0 5px'
 box.before(nav)
 buttons=actions.map((s,i)=>{
  const b=document.createElement('button')
  b.type='button';b.textContent=s;b.style.cssText='font:600 13px system-ui;padding:7px clamp(5px,1.7vw,13px);border:1px solid #616873;white-space:nowrap;color:white'
  if(i===3)b.title='즐겨찾기'
  b.onclick=()=>{
   if(i===5){const at=pos*stride();list=!list;refresh();scrollRows(Math.floor(at/stride()));return}
   cpu=i===4;type=i<3?i:0;view=i===3?3:0;refresh()
  }
  nav.append(b);return b
 })
 q.placeholder='검색  /';q.style.backgroundColor='#343a40'
}
async function start(){for(let n of Object.keys(assets)){let i=new Image;i.src='data:image/png;base64,'+assets[n];await i.decode();tex[n]=i}toolbar();window.onresize=resize;resize()}
return start()
