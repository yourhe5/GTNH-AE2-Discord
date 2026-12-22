const $=id=>document.getElementById(id),fmt=n=>n.toLocaleString('en-US'),data=bundle.rows
let live=false,sel=0
const cv=$('screen'),c=cv.getContext('2d'),tex={},q=$('q'),box=$('box'),tip=$('tip'),pop=$('pop')
const font={b:'10101e1111111e',h:'10101619111111',k:'10101214181412','0':'0e11131519110e','1':'040c040404040e','2':'0e11010204081f','3':'1e01010e01110e','4':'02060a121f0202','5':'1f101e0101110e','6':'0608101e11110e','7':'1f010204080808','8':'0e11110e11110e','9':'0e11110f01020c',K:'11121418141211',M:'111b1515111111',B:'1e11111e11111e',T:'1f040404040404',E:'1f10101e10101f',I:'0e04040404040e',C:'0e11101010110e',P:'1e11111e101010',U:'1111111111110e',F:'1f10101e101010',S:'0f10100e01011e',A:'0e11111f111111',R:'1e11111e141211',G:'0e11101711110e',e:'00000e111f100e',r:'00001619101010',m:'00001a15151515',i:'01000101010101',n:'00001e11111111',a:'00000e010f110f',l:'02020202020201',v:'00001111110a04',t:'00040e04040403',o:'00000e1111110e',y:'00001111110f0e',s:'00000f100e011e',g:'00000f110f010e',f:'0304040e040404',u:'0000111111110f',d:'0101010f11110f',p:'00001e111e1010',c:'00000f1010100f',' ':'00000000000000','-':'0000001f000000','.':'00000000000001'}
function word(s,x,y,k,col,shadow=false,right=false){
 x+=ox;let w=a=>({i:1,l:2,t:4,f:4,' ':3,'.':1}[a]||5)
 if(right)k=Math.max(1,Math.floor(k*scale+.35))/scale;if(right)x-=[...s].reduce((v,a)=>v+w(a)+1,0)*k-k
 function draw(x,y,col){c.fillStyle=col;for(let a of s){let bits=font[a]||font[' '];for(let j=0;j<7;j++){let row=parseInt(bits.slice(j*2,j*2+2),16);for(let i=0;i<w(a);i++)if(row&(1<<w(a)-1-i))c.fillRect(x+i*k,y+j*k,k,k)}x+=(w(a)+1)*k}}
 if(shadow){for(const [dx,dy] of [[1,0],[0,1],[-1,0],[0,-1],[1,1]])draw(x+dx/scale,y+dy/scale,'#181818')}draw(x,y,col)
}
let scale=3,cols=9,rows=7,style=0,sort=1,reverse=false,type=0,view=0,hideE=false,cpu=false,auto=false,keep=true,pos=0,marks=[],hover=null,result=[],ox=38,r=0,H=0,W=0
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
 c.fillStyle=a.t=='fluid'?'#95e2ff':'#dce9f0'
 c.font='bold 5.65px Arial, Noto Sans CJK KR, sans-serif';c.fillText(a.exact+' '+a.u+(a.craft?'   Craft':''),x+ox+19,y+12,w-21)
 c.restore();zone(x,y,w,17,description(a),()=>detail(a))
}
const tiles={"ores":{"Aluminium Ore":["DULL","80c8f0"],"Americium Ore":["METALLIC","c8c8c8"],"Antimony Ore":["SHINY","dcdcf0"],"Beryllium Ore":["METALLIC","64b464"],"Bismuth Ore":["METALLIC","64a0a0"],"Caesium Ore":["METALLIC","b0c4de"],"Carbon Ore":["DULL","141414"],"Cadmium Ore":["SHINY","32323c"],"Cerium Ore":["METALLIC","7bd490"],"Chrome Ore":["SHINY","ffe6e6"],"Cobalt Ore":["METALLIC","5050fa"],"Copper Ore":["DULL","ff6400"],"Desh Ore":["DULL","282828"],"Dysprosium Ore":["METALLIC","69d150"],"Erbium Ore":["SHINY","b09851"],"Europium Ore":["SHINY","f6b5ff"],"Flerovium Ore":["SHINY","f1edfa"],"Gadolinium Ore":["METALLIC","3bba1c"],"Gallium Ore":["SHINY","dcdcff"],"Gold Ore":["SHINY","ffff1e"],"Holmium Ore":["SHINY","1608a6"],"Indium Ore":["METALLIC","400080"],"Iridium Ore":["DULL","f0f0f5"],"Iron Ore":["METALLIC","c8c8c8"],"Lanthanum Ore":["METALLIC","8a8a8a"],"Lead Ore":["DULL","8c648c"],"Lithium Ore":["DULL","e1dcff"],"Lutetium Ore":["SHINY","bc3ec7"],"Magic Ore":["SHINY","6400c8"],"Magnesium Ore":["METALLIC","ffc8c8"],"Manganese Ore":["DULL","fafafa"],"Meteoric Iron Ore":["METALLIC","643250"],"Molybdenum Ore":["SHINY","b4b4dc"],"Naquadah Ore":["METALLIC","323232"],"Neodymium Ore":["METALLIC","646464"],"Neutronium Ore":["DULL","fafafa"],"Nickel Ore":["METALLIC","c8c8fa"],"Niobium Ore":["METALLIC","beb4c8"],"Oriharukon Ore":["SHINY","677d68"],"Osmium Ore":["METALLIC","3232ff"],"Platinum Ore":["SHINY","ffffc8"],"Plutonium 239 Ore":["METALLIC","f03232"],"Praseodymium Ore":["DULL","75d681"],"Promethium Ore":["SHINY","24b535"],"Rubidium Ore":["METALLIC","f01e1e"],"Samarium Ore":["METALLIC","ffffcc"],"Scandium Ore":["METALLIC","cccccc"],"Raw Silicon Ore":["METALLIC","3c3c50"],"Silver Ore":["SHINY","dcdcff"],"Strontium Ore":["METALLIC","c8c8c8"],"Sulfur Ore":["DULL","c8c800"],"Tantalum Ore":["SHINY","69b7ff"],"Tellurium Ore":["DULL","ceff56"],"Thorium Ore":["SHINY","001e00"],"Thulium Ore":["SHINY","596bc2"],"Tin Ore":["DULL","dcdcdc"],"Titanium Ore":["METALLIC","dca0f0"],"Tritanium Ore":["METALLIC","600000"],"Tungsten Ore":["METALLIC","323232"],"Uranium 238 Ore":["METALLIC","32f032"],"Vanadium Ore":["METALLIC","323232"],"Ytterbium Ore":["SHINY","2cc750"],"Yttrium Ore":["METALLIC","dcfadc"],"Zinc Ore":["METALLIC","faf0f0"],"Plutonium 241 Ore":["SHINY","fa4646"],"Uranium 235 Ore":["SHINY","46fa46"],"Endium Ore":["DULL","a5dcfa"],"Alduorite Ore":["SHINY","9fb4b4"],"Amber Ore":["RUBY","ff8000"],"Ardite Ore":["METALLIC","fa8100"],"Blutonium Ore":["SHINY","0000ff"],"Certus Quartz Ore":["QUARTZ","d2d2e6"],"Charged Certus Quartz Ore":["QUARTZ","ddddec"],"Ceruclase Ore":["METALLIC","8cbdd0"],"Deep Dark Iron Ore":["DULL","37283c"],"Dilithium Ore":["DIAMOND","fffafa"],"Firestone Ore":["QUARTZ","c81400"],"Force Ore":["DIAMOND","ffff00"],"Forcicium Ore":["DIAMOND","323246"],"Forcillium Ore":["DIAMOND","323246"],"Graphite Ore":["DULL","808080"],"Aer Ore":["SHARDS","ffff7e"],"Vacuus Ore":["SHARDS","646464"],"Terra Ore":["SHARDS","00a000"],"Perditio Ore":["SHARDS","555577"],"Ignis Ore":["SHARDS","ff3c01"],"Infused Gold Ore":["SHINY","ffc83c"],"Ordo Ore":["SHARDS","edcbfe"],"Auram Ore":["SHARDS","ff00ff"],"Aqua Ore":["SHARDS","0090ff"],"Jade Ore":["SHINY","006400"],"Enriched Naquadah Ore":["METALLIC","323232"],"Naquadria Ore":["SHINY","1e1e1e"],"Nether Quartz Ore":["QUARTZ","e6d2d2"],"Orikalkum Ore":["METALLIC","641509"],"Quartzite Ore":["QUARTZ","d2e6d2"],"Rubracium Ore":["METALLIC","972d2d"],"Spinel Ore":["RUBY","740c48"],"Tartarite Ore":["METALLIC","ff763c"],"Vulcanite Ore":["METALLIC","ff8448"],"Vyroxeres Ore":["METALLIC","55e001"],"Cheese Ore":["FINE","ffff00"],"Almandine Ore":["ROUGH","ff0000"],"Andradite Ore":["ROUGH","967800"],"Asbestos Ore":["DULL","e6e6e6"],"Banded Iron Ore":["DULL","915a5a"],"Blue Topaz Ore":["GEM_HORIZONTAL","0000ff"],"Brown Limonite Ore":["METALLIC","c86400"],"Calcite Ore":["DULL","fae6dc"],"Cassiterite Ore":["METALLIC","dcdcdc"],"Cassiterite Sand Ore":["SAND","dcdcdc"],"Chalcopyrite Ore":["DULL","a07828"],"Chromite Ore":["METALLIC","23140f"],"Cinnabar Ore":["ROUGH","960000"],"Coal Ore":["ROUGH","464646"],"Cobaltite Ore":["METALLIC","5050fa"],"Sheldonite Ore":["METALLIC","ffffc8"],"Deep Iron Ore":["METALLIC","968c8c"],"Diamond Ore":["DIAMOND","c8ffff"],"Electrum Ore":["SHINY","ffff64"],"Emerald Ore":["EMERALD","50ff50"],"Galena Ore":["DULL","643c64"],"Garnierite Ore":["METALLIC","32c846"],"Green Sapphire Ore":["GEM_HORIZONTAL","64c882"],"Grossular Ore":["ROUGH","c86400"],"Ilmenite Ore":["METALLIC","463732"],"Lazurite Ore":["LAPIS","6478ff"],"Magnesite Ore":["METALLIC","fafab4"],"Magnetite Ore":["METALLIC","1e1e1e"],"Molybdenite Ore":["METALLIC","191919"],"Phosphate Ore":["DULL","ffff00"],"Pig Iron Ore":["METALLIC","c8b4b4"],"Powellite Ore":["DULL","ffff00"],"Pumice Ore":["DULL","e6b9b9"],"Pyrite Ore":["ROUGH","967828"],"Pyrochlore Ore":["METALLIC","2b1100"],"Pyrolusite Ore":["DULL","9696aa"],"Pyrope Ore":["METALLIC","783264"],"Rock Salt Ore":["FINE","f0c8c8"],"Ruby Ore":["RUBY","ff6464"],"Rutile Ore":["GEM_HORIZONTAL","d40d5c"],"Salt Ore":["FINE","fafafa"],"Saltpeter Ore":["FINE","e6e6e6"],"Sapphire Ore":["GEM_VERTICAL","6464c8"],"Scheelite Ore":["DULL","c88c14"],"Sodalite Ore":["LAPIS","1414ff"],"Raw Tengam Ore":["ROUGH","a0bf60"],"Roasted Iron Ore":["DULL","946262"],"Roasted Nickel Ore":["METALLIC","468c2d"],"Calcium Disilicide Ore":["METALLIC","b4b4b4"],"Calcium Hydride Ore":["METALLIC","dcdcdc"],"Silicon Solar Grade (Poly SI) Ore":["METALLIC","505064"],"Spessartine Ore":["DULL","ff6464"],"Stibnite Ore":["METALLIC","464646"],"Tanzanite Ore":["GEM_VERTICAL","4000c8"],"Tetrahedrite Ore":["DULL","c82000"],"Topaz Ore":["GEM_HORIZONTAL","ff8000"],"Tungstate Ore":["DULL","373223"],"Uraninite Ore":["METALLIC","232323"],"Uvarovite Ore":["DIAMOND","b4ffb4"],"Wulfenite Ore":["DULL","ff8000"],"Yellow Limonite Ore":["METALLIC","c8c800"],"Alunite Ore":["METALLIC","e1b441"],"Amethyst Ore":["FLINT","d232d2"],"Apatite Ore":["DIAMOND","c8c8ff"],"Barite Ore":["DULL","e6ebff"],"Bastnasite Ore":["FINE","c86e2d"],"Bauxite Ore":["DULL","c86400"],"Bentonite Ore":["ROUGH","f5d7d2"],"Borax Ore":["FINE","fafafa"],"Chrysotile Ore":["DULL","6e8c6e"],"Cryolite Ore":["QUARTZ","bfefff"],"Dolomite Ore":["FLINT","e1cdcd"],"Fullers Earth Ore":["FINE","a0a078"],"Red Garnet Ore":["RUBY","c85050"],"Yellow Garnet Ore":["RUBY","c8c850"],"Glauconite Ore":["DULL","82b43c"],"Glauconite Sand Ore":["DULL","82b43c"],"Granitic Mineral Sand Ore":["SAND","283c3c"],"Gypsum Ore":["DULL","e6e6fa"],"Jasper Ore":["EMERALD","c85050"],"Kaolinite Ore":["DULL","f5ebeb"],"Kyanite Ore":["FLINT","6e6efa"],"Lapis Ore":["LAPIS","4646dc"],"Lepidolite Ore":["FINE","f0328c"],"Lignite Coal Ore":["LIGNITE","644646"],"Malachite Ore":["DULL","055f05"],"Manyullyn Ore":["SHINY","9a4cb9"],"Mica Ore":["FINE","c3c3cd"],"Mirabilite Ore":["DULL","f0fad2"],"Monazite Ore":["DIAMOND","324632"],"Niter Ore":["FLINT","ffc8c8"],"Olivine Ore":["RUBY","96ff96"],"Opal Ore":["OPAL","0000ff"],"Pentlandite Ore":["DULL","a59605"],"Perlite Ore":["DULL","1e141e"],"Pitchblende Ore":["DULL","c8d200"],"Pollucite Ore":["DULL","f0d2d2"],"Quartz Sand Ore":["SAND","c2b280"],"Realgar Ore":["DULL","8c6464"],"Soapstone Ore":["DULL","5f915f"],"Spodumene Ore":["DULL","beaaaa"],"Talc Ore":["DULL","5ab45a"],"Tantalite Ore":["METALLIC","915028"],"Tricalcium Phosphate Ore":["FLINT","ffff00"],"Trona Ore":["METALLIC","87875f"],"Vanadium Magnetite Ore":["METALLIC","23233c"],"Vermiculite Ore":["METALLIC","c8b40f"],"Vinteum Ore":["METALLIC","64c8ff"],"Wollastonite Ore":["DULL","f0f0f0"],"Zeolite Ore":["DULL","f0e6e6"],"Diatomite Ore":["DULL","e1e1e1"],"Garnet Sand Ore":["SAND","c86400"],"Basaltic Mineral Sand Ore":["SAND","283228"],"Shadow Metal Ore":["METALLIC","100342"],"Black Plutonium Ore":["DULL","323232"],"Callisto Ice Ore":["SHINY","1eb1ff"],"Duralumin Ore":["SHINY","ebd1a0"],"Ledox Ore":["SHINY","0074ff"],"Mysterious Crystal Ore":["SHINY","16856c"],"Mytryl Ore":["SHINY","f26404"],"Quantium Ore":["SHINY","00d10b"],"Mithril Ore":["SHINY","ffffd2"],"Shadow Iron Ore":["METALLIC","787878"],"Trinium Ore":["SHINY","c8c8d2"]},"stone":[127,116,116,116,116,127,143,143,104,143,127,116,116,116,116,127,127,127,143,143,143,143,116,116,116,143,143,143,104,127,127,116,127,104,116,116,104,116,116,116,143,116,127,127,127,143,127,127,127,143,127,127,127,104,127,143,127,127,116,116,116,116,116,127,127,143,143,116,116,116,116,116,116,116,143,143,143,143,143,104,116,116,127,127,127,116,116,116,127,104,127,127,116,116,104,127,143,143,127,128,127,116,143,143,127,127,127,127,143,143,143,104,127,127,127,116,116,116,116,116,116,104,116,116,116,116,127,127,127,143,143,104,143,116,127,127,127,143,143,143,143,143,143,143,127,116,116,116,116,116,116,127,104,127,127,116,116,116,143,127,127,127,143,116,116,143,143,116,104,116,143,143,143,127,127,127,104,127,127,127,116,127,127,127,143,143,127,127,127,143,143,104,127,116,116,116,116,116,116,116,143,143,116,116,116,116,116,127,127,143,143,143,143,143,127,116,116,116,104,116,127,127,143,143,127,127,127,116,116,116,116,116,127,127,143,143,127,116,116,127,116,116,116,116,104,143,143,127,127,127,127,116,116,116,127,127],"masks":{"DULL":[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,255,255,0,0,0,0,0,0,0,255,255,0,0,0,0,0,0,0,0,255,255,0,0,0,0,0,0,0,0,0,0,0,0,0,255,255,255,255,255,0,0,0,0,0,0,0,0,0,0,255,255,255,255,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,255,255,0,0,0,0,0,0,0,0,0,0,0,0,255,255,255,255,255,0,0,0,0,0,255,255,0,0,0,0,0,255,255,255,255,255,0,0,255,255,255,255,255,0,0,0,0,0,255,0,0,0,0,0,0,255,255,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,255,0,0,0,0,0,0,0,0,0,0,0,0,0,255,255,255,255,255,0,0,0,0,0,0,0,0,255,255,0,0,255,255,255,0,0,0,0,255,255,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0],"METALLIC":[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,255,255,255,255,0,0,0,0,255,255,255,0,0,0,0,0,0,255,255,0,0,0,0,255,255,255,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,255,255,255,255,255,0,0,0,0,0,0,0,0,255,255,255,255,255,255,255,0,0,255,255,0,0,0,0,0,0,0,255,255,255,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,255,255,0,0,0,0,255,255,255,255,0,0,0,0,0,255,255,255,255,255,0,0,0,255,255,0,0,0,0,0,0,0,0,255,255,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,255,255,0,0,0,0,0,0,0,255,255,0,0,255,255,255,255,255,255,255,0,0,255,255,0,0,0,0,0,0,255,255,255,255,0,0,0,0,0,255,255,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0],"SHINY":[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,255,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,255,0,0,0,0,0,255,255,0,0,0,0,0,0,0,255,255,255,0,0,0,255,255,255,0,0,0,0,0,0,255,255,255,255,0,0,0,255,255,0,0,0,0,0,0,255,255,255,255,255,0,0,0,0,0,0,0,0,0,0,0,0,255,255,255,255,0,0,0,0,0,0,0,0,0,0,0,0,0,255,0,0,0,0,0,0,255,255,0,0,0,255,255,0,0,255,0,0,0,0,0,0,0,0,0,0,0,255,255,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,255,255,255,0,0,0,0,0,0,0,0,0,0,0,0,255,255,255,255,255,255,0,0,0,255,255,255,0,0,255,0,0,255,255,255,0,0,0,0,255,255,255,255,255,0,0,0,0,255,255,0,0,0,0,0,0,0,255,255,0,0,0,0,0,0,0,0,0,255,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0],"RUBY":[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,191,191,0,0,0,0,0,0,191,191,0,0,0,0,0,191,255,220,0,0,0,0,0,191,255,220,0,0,0,0,0,0,220,159,0,0,191,0,0,0,220,159,0,0,0,0,0,0,0,0,0,191,171,0,0,0,0,0,0,0,0,0,0,0,0,0,0,252,252,188,191,0,0,0,0,0,0,0,0,0,0,171,252,255,159,188,171,0,0,0,0,191,191,0,0,191,191,171,252,159,188,208,171,191,0,0,191,255,220,0,191,255,220,0,208,188,0,0,0,0,0,0,0,220,159,0,0,220,159,0,0,0,0,0,0,0,191,191,0,0,0,0,0,0,0,0,0,0,0,0,0,252,252,171,0,0,0,0,0,0,0,0,0,0,0,0,159,252,255,159,188,0,0,0,0,0,0,0,191,191,0,0,159,208,159,188,208,0,0,0,0,0,0,191,255,220,0,0,0,171,188,0,0,0,0,0,0,0,0,0,220,159,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0],"QUARTZ":[201,201,0,0,0,0,0,0,0,0,0,0,0,0,203,154,143,0,0,0,0,0,0,0,122,181,0,0,0,0,176,207,0,0,0,0,0,0,199,199,195,153,0,0,0,0,168,0,0,0,0,0,0,227,206,204,157,0,0,0,0,0,0,0,0,0,0,0,224,201,193,0,0,0,146,158,0,0,0,0,0,0,169,199,192,0,0,0,186,206,174,150,0,0,0,0,0,0,199,187,0,0,0,227,208,143,147,0,0,0,164,0,0,0,155,0,0,168,226,223,131,0,0,0,0,209,180,0,0,0,0,0,0,225,218,199,0,0,0,0,224,223,177,0,0,0,0,0,203,201,173,0,0,0,0,153,215,192,0,0,0,0,0,201,157,0,0,0,0,170,0,0,154,0,0,0,0,0,197,162,124,0,0,0,154,225,0,0,0,0,0,0,0,0,0,0,0,0,0,155,217,0,0,0,199,187,0,0,0,0,0,0,0,0,154,166,0,0,0,177,198,0,0,0,0,201,0,0,0,0,0,0,0,0,0,0,0,0,0,0,192,201,0,0,0,0,0,0,0,0,0,0,0,0,0,140],"DIAMOND":[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,191,191,0,0,0,0,0,0,191,191,0,0,0,0,0,191,255,220,0,0,0,0,0,191,255,220,0,0,0,0,0,0,220,159,0,0,191,0,0,0,220,159,0,0,0,0,0,0,0,0,0,191,171,0,0,0,0,0,0,0,0,0,0,0,0,0,0,252,252,188,191,0,0,0,0,0,0,0,0,0,0,171,252,255,159,188,171,0,0,0,0,191,191,0,0,191,191,171,252,159,188,208,171,191,0,0,191,255,220,0,191,255,220,0,208,188,0,0,0,0,0,0,0,220,159,0,0,220,159,0,0,0,0,0,0,0,191,191,0,0,0,0,0,0,0,0,0,0,0,0,0,252,252,171,0,0,0,0,0,0,0,0,0,0,0,0,159,252,255,159,188,0,0,0,0,0,0,0,191,191,0,0,159,208,159,188,208,0,0,0,0,0,0,191,255,220,0,0,0,171,188,0,0,0,0,0,0,0,0,0,220,159,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0],"SHARDS":[0,179,0,0,0,104,0,0,0,0,0,134,0,0,158,0,0,0,158,0,134,0,0,0,158,0,104,0,0,0,134,0,0,0,0,134,0,100,0,179,0,134,0,0,0,134,0,0,0,0,0,224,0,0,179,0,0,224,0,179,0,134,0,0,0,0,104,0,0,0,158,0,176,0,0,0,104,0,0,0,0,89,0,0,0,0,134,0,0,0,0,100,0,134,0,0,100,0,0,0,235,0,0,134,0,0,61,0,0,0,204,0,179,0,0,134,0,0,0,204,0,0,100,0,0,0,179,0,0,179,179,0,0,134,0,179,0,0,204,0,0,0,0,204,0,0,204,0,0,0,158,0,179,224,0,0,0,0,104,0,0,0,224,0,0,158,0,0,0,0,100,0,0,158,235,0,0,0,0,224,158,0,0,134,100,0,0,134,158,0,0,0,0,0,158,0,204,0,89,0,0,224,0,158,0,0,0,0,0,179,0,0,204,0,100,0,0,235,0,224,0,0,0,0,0,179,0,0,0,235,0,0,158,0,0,0,204,0,134,158,158,0,0,0,0,120,0,0,0,0,0,158,0,224,0,0],"FINE":[201,201,0,0,0,0,0,0,0,0,0,0,0,0,203,154,143,0,0,0,0,0,0,0,122,181,0,0,0,0,176,207,0,0,0,0,0,0,199,199,195,153,0,0,0,0,168,0,0,0,0,0,0,227,206,204,157,0,0,0,0,0,0,0,0,0,0,0,224,201,193,0,0,0,146,158,0,0,0,0,0,0,169,199,192,0,0,0,186,206,174,150,0,0,0,0,0,0,199,187,0,0,0,227,208,143,147,0,0,0,164,0,0,0,155,0,0,168,226,223,131,0,0,0,0,209,180,0,0,0,0,0,0,225,218,199,0,0,0,0,224,223,177,0,0,0,0,0,203,201,173,0,0,0,0,153,215,192,0,0,0,0,0,201,157,0,0,0,0,170,0,0,154,0,0,0,0,0,197,162,124,0,0,0,154,225,0,0,0,0,0,0,0,0,0,0,0,0,0,155,217,0,0,0,199,187,0,0,0,0,0,0,0,0,154,166,0,0,0,177,198,0,0,0,0,201,0,0,0,0,0,0,0,0,0,0,0,0,0,0,192,201,0,0,0,0,0,0,0,0,0,0,0,0,0,140],"ROUGH":[255,255,255,255,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,255,255,0,0,0,0,0,0,0,0,0,0,0,0,0,255,255,255,0,0,0,0,0,0,0,0,0,0,0,255,255,255,255,255,255,255,0,0,255,0,0,0,0,255,0,255,255,255,255,255,255,255,0,0,255,255,0,255,0,0,0,0,255,255,255,255,255,0,0,0,0,255,0,0,0,255,255,0,0,0,0,0,0,0,0,255,255,255,0,0,0,255,255,255,255,0,0,255,255,255,255,255,255,255,255,0,0,255,255,0,0,0,255,255,255,0,255,255,255,255,255,0,0,0,0,0,0,0,0,0,0,0,0,255,255,255,0,0,0,0,0,0,0,255,255,255,0,0,0,0,255,255,0,255,0,0,0,255,255,255,255,255,255,0,0,255,255,255,0,0,255,255,0,255,255,255,255,255,0,0,0,255,255,0,0,255,0,0,0,0,255,255,255,0,0,0,0,0,255,255,255,255,0,0,0,0,0,0,0,0,0,255,255,0,0,0,0,0],"GEM_HORIZONTAL":[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,191,191,0,0,0,0,0,0,191,191,0,0,0,0,0,191,255,220,0,0,0,0,0,191,255,220,0,0,0,0,0,0,220,159,0,0,191,0,0,0,220,159,0,0,0,0,0,0,0,0,0,191,171,0,0,0,0,0,0,0,0,0,0,0,0,0,0,252,252,188,191,0,0,0,0,0,0,0,0,0,0,171,252,255,159,188,171,0,0,0,0,191,191,0,0,191,191,171,252,159,188,208,171,191,0,0,191,255,220,0,191,255,220,0,208,188,0,0,0,0,0,0,0,220,159,0,0,220,159,0,0,0,0,0,0,0,191,191,0,0,0,0,0,0,0,0,0,0,0,0,0,252,252,171,0,0,0,0,0,0,0,0,0,0,0,0,159,252,255,159,188,0,0,0,0,0,0,0,191,191,0,0,159,208,159,188,208,0,0,0,0,0,0,191,255,220,0,0,0,171,188,0,0,0,0,0,0,0,0,0,220,159,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0],"SAND":[201,201,0,0,0,0,0,0,0,0,0,0,0,0,203,154,143,0,0,0,0,0,0,0,122,181,0,0,0,0,176,207,0,0,0,0,0,0,199,199,195,153,0,0,0,0,168,0,0,0,0,0,0,227,206,204,157,0,0,0,0,0,0,0,0,0,0,0,224,201,193,0,0,0,146,158,0,0,0,0,0,0,169,199,192,0,0,0,186,206,174,150,0,0,0,0,0,0,199,187,0,0,0,227,208,143,147,0,0,0,164,0,0,0,155,0,0,168,226,223,131,0,0,0,0,209,180,0,0,0,0,0,0,225,218,199,0,0,0,0,224,223,177,0,0,0,0,0,203,201,173,0,0,0,0,153,215,192,0,0,0,0,0,201,157,0,0,0,0,170,0,0,154,0,0,0,0,0,197,162,124,0,0,0,154,225,0,0,0,0,0,0,0,0,0,0,0,0,0,155,217,0,0,0,199,187,0,0,0,0,0,0,0,0,154,166,0,0,0,177,198,0,0,0,0,201,0,0,0,0,0,0,0,0,0,0,0,0,0,0,192,201,0,0,0,0,0,0,0,0,0,0,0,0,0,140],"EMERALD":[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,191,191,0,0,0,0,0,0,191,191,0,0,0,0,0,191,255,220,0,0,0,0,0,191,255,220,0,0,0,0,0,0,220,159,0,0,191,0,0,0,220,159,0,0,0,0,0,0,0,0,0,191,171,0,0,0,0,0,0,0,0,0,0,0,0,0,0,252,252,188,191,0,0,0,0,0,0,0,0,0,0,171,252,255,159,188,171,0,0,0,0,191,191,0,0,191,191,171,252,159,188,208,171,191,0,0,191,255,220,0,191,255,220,0,208,188,0,0,0,0,0,0,0,220,159,0,0,220,159,0,0,0,0,0,0,0,191,191,0,0,0,0,0,0,0,0,0,0,0,0,0,252,252,171,0,0,0,0,0,0,0,0,0,0,0,0,159,252,255,159,188,0,0,0,0,0,0,0,191,191,0,0,159,208,159,188,208,0,0,0,0,0,0,191,255,220,0,0,0,171,188,0,0,0,0,0,0,0,0,0,220,159,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0],"LAPIS":[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,248,255,254,225,0,0,0,0,0,0,173,228,0,0,0,0,0,0,0,223,0,236,219,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,248,219,0,0,0,219,255,0,0,0,0,0,0,0,211,221,248,217,225,0,0,217,228,0,0,0,0,0,213,225,0,0,0,0,0,0,0,0,0,0,0,0,0,0,230,213,0,0,0,0,223,0,238,236,228,0,0,0,0,0,0,0,0,0,0,0,221,221,219,217,236,0,211,246,0,0,0,0,0,201,0,0,0,207,219,225,0,0,221,255,0,0,0,225,169,173,0,0,0,0,0,0,0,0,227,255,0,0,0,0,0,0,181,0,0,181,213,225,0,0,228,213,0,0,0,0,0,185,185,225,0,181,191,217,0,0,0,0,0,0,0,0,0,230,230,230,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0],"GEM_VERTICAL":[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,191,191,0,0,0,0,0,0,191,191,0,0,0,0,0,191,255,220,0,0,0,0,0,191,255,220,0,0,0,0,0,0,220,159,0,0,191,0,0,0,220,159,0,0,0,0,0,0,0,0,0,191,171,0,0,0,0,0,0,0,0,0,0,0,0,0,0,252,252,188,191,0,0,0,0,0,0,0,0,0,0,171,252,255,159,188,171,0,0,0,0,191,191,0,0,191,191,171,252,159,188,208,171,191,0,0,191,255,220,0,191,255,220,0,208,188,0,0,0,0,0,0,0,220,159,0,0,220,159,0,0,0,0,0,0,0,191,191,0,0,0,0,0,0,0,0,0,0,0,0,0,252,252,171,0,0,0,0,0,0,0,0,0,0,0,0,159,252,255,159,188,0,0,0,0,0,0,0,191,191,0,0,159,208,159,188,208,0,0,0,0,0,0,191,255,220,0,0,0,171,188,0,0,0,0,0,0,0,0,0,220,159,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0],"FLINT":[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,248,255,254,225,0,0,0,0,0,0,173,228,0,0,0,0,0,0,0,223,0,236,219,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,248,219,0,0,0,219,255,0,0,0,0,0,0,0,211,221,248,217,225,0,0,217,228,0,0,0,0,0,213,225,0,0,0,0,0,0,0,0,0,0,0,0,0,0,230,213,0,0,0,0,223,0,238,236,228,0,0,0,0,0,0,0,0,0,0,0,221,221,219,217,236,0,211,246,0,0,0,0,0,201,0,0,0,207,219,225,0,0,221,255,0,0,0,225,169,173,0,0,0,0,0,0,0,0,227,255,0,0,0,0,0,0,181,0,0,181,213,225,0,0,228,213,0,0,0,0,0,185,185,225,0,181,191,217,0,0,0,0,0,0,0,0,0,230,230,230,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0],"LIGNITE":[201,201,0,0,0,0,0,0,0,0,0,0,0,0,203,154,143,0,0,0,0,0,0,0,122,181,0,0,0,0,176,207,0,0,0,0,0,0,199,199,195,153,0,0,0,0,168,0,0,0,0,0,0,227,206,204,157,0,0,0,0,0,0,0,0,0,0,0,224,201,193,0,0,0,146,158,0,0,0,0,0,0,169,199,192,0,0,0,186,206,174,150,0,0,0,0,0,0,199,187,0,0,0,227,208,143,147,0,0,0,164,0,0,0,155,0,0,168,226,223,131,0,0,0,0,209,180,0,0,0,0,0,0,225,218,199,0,0,0,0,224,223,177,0,0,0,0,0,203,201,173,0,0,0,0,153,215,192,0,0,0,0,0,201,157,0,0,0,0,170,0,0,154,0,0,0,0,0,197,162,124,0,0,0,154,225,0,0,0,0,0,0,0,0,0,0,0,0,0,155,217,0,0,0,199,187,0,0,0,0,0,0,0,0,154,166,0,0,0,177,198,0,0,0,0,201,0,0,0,0,0,0,0,0,0,0,0,0,0,0,192,201,0,0,0,0,0,0,0,0,0,0,0,0,0,140],"OPAL":[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,191,191,0,0,0,0,0,0,191,191,0,0,0,0,0,191,255,220,0,0,0,0,0,191,255,220,0,0,0,0,0,0,220,159,0,0,191,0,0,0,220,159,0,0,0,0,0,0,0,0,0,191,171,0,0,0,0,0,0,0,0,0,0,0,0,0,0,252,252,188,191,0,0,0,0,0,0,0,0,0,0,171,252,255,159,188,171,0,0,0,0,191,191,0,0,191,191,171,252,159,188,208,171,191,0,0,191,255,220,0,191,255,220,0,208,188,0,0,0,0,0,0,0,220,159,0,0,220,159,0,0,0,0,0,0,0,191,191,0,0,0,0,0,0,0,0,0,0,0,0,0,252,252,171,0,0,0,0,0,0,0,0,0,0,0,0,159,252,255,159,188,0,0,0,0,0,0,0,191,191,0,0,159,208,159,188,208,0,0,0,0,0,0,191,255,220,0,0,0,171,188,0,0,0,0,0,0,0,0,0,220,159,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0]}},oreCache=new Map()
function stockIcon(a,x,y){
 const material=Object.prototype.hasOwnProperty.call(tiles.ores,a.n)&&tiles.ores[a.n]
 if(a.t==='item'&&material&&document.createElement&&typeof document.createElement('canvas').getContext==='function'){
  if(!oreCache.has(a.n)){
   const [key,rgb]=material,layer=tiles.masks[key],stone=tiles.stone,N=64,b=document.createElement('canvas');b.width=b.height=N
   const ctx=b.getContext('2d'),col=parseInt(rgb,16)
   for(let j=0;j<N;j++)for(let i=0;i<N;i++){
    const u=(i+.5)/N-.5,v=(j+.5)/N-.03,top=v<.39-Math.abs(u)*.43
    const a=top?(v/.43+u)/.9:(u<0?u+.45:u)/.45,b=top?(v/.43-u)/.9:(v-.387+Math.abs(u)*.43)/.56
    if(a<0||b<0||a>=1||b>=1)continue
    const at=(b*16|0)*16+(a*16|0),base=layer[at]?col:0xffffff,k=(top?1:u<0?.82:.64)*(layer[at]||stone[at])/255
    ctx.fillStyle='rgb('+[(base>>16)*k|0,(base>>8&255)*k|0,(base&255)*k|0].join(',')+')';ctx.fillRect(i,j,1,1)
   }
   oreCache.set(a.n,b)
  }
  c.drawImage(oreCache.get(a.n),x+ox,y,16,16);return
 }
 if(a.idx<0){fill(x,y,16,16,'#405467');c.save();c.fillStyle='#fff';c.font='bold 7px Arial, Noto Sans CJK KR, sans-serif';c.fillText([...a.n].slice(0,2).join(''),x+ox+1,y+8,14);c.restore();return}
 texture('icons',a.idx%64*16,(a.idx>>6)*16,16,16,x,y)
}
function jobOf(a){return a.t=='cpu'?[a.id,a.v,a.v]:null}
function esc(s){return String(s).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;')}
function description(a){
 return '<strong>'+esc(a.n)+'</strong><br>'+(a.t=='cpu'?'제작 잔여량':'저장량')+' '+esc(a.exact)+' '+esc(a.u)+'<br><span class=blue>'+esc(a.m)+'</span>'
}
function isE(a){return a.t==='essentia'||(a.t==='fluid'&&/^(?:thaumicenergistics:)?(?:gas)?essentia[._:/-]/i.test(a.m))}
function slot(a,x,y){
 if(!a){zone(x,y,16,16,'');return}
 stockIcon(a,x,y)
 const j=cpu&&jobOf(a)

 const value=j?Math.floor(j[2]*(live?0.6:1)):a.v
 if(a.pic==null)count(a,value,x,y)
 zone(x,y,16,16,description(a),()=>detail(a))
}
function filters(){
 const terms=q.value.trim().toLowerCase().split(/\s+/)
 result=data.filter(a=>(cpu?jobOf(a):a.t!='cpu'&&!(hideE&&isE(a))&&(!type||(type===3?isE(a):!isE(a)&&a.t===(type===1?'item':'fluid')))&&[true,!!a.craft,a.v>0][view])&&terms.every(w=>w[0]=='@'?a.m.toLowerCase().includes(w.slice(1)):(a.n+' '+a.k).toLowerCase().includes(w)))
 if(sort)result.sort((a,b)=>sort==1?b.v-a.v:sort==2?a.n.localeCompare(b.n):a.m.localeCompare(b.m))
 if(reverse)result.reverse()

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
 let sortNames=['기본','수량','이름','모드'],viewNames=['전체','제작 가능','보유 중']
 function tool(i,label,fn,changed=false){
  let x=i<6?-18:-36,y=8+i%6*20
  texture('ref',i*48,336,48,48,x,y)
  if(changed){fill(x+1,y+14,14,1,'#a8f5a8')}
  zone(x,y,16,16,label,fn,()=>fn(-1))
 }
 tool(0,'정렬 기준 · '+sortNames[sort],(d=1)=>{sort=(sort+d+4)%4;refresh()},sort!=1)
 tool(1,'표시 항목 · '+viewNames[view],(d=1)=>{view=(view+d+3)%3;cpu=false;refresh()},view!=0)
 tool(2,'정렬 방향 · '+(reverse?'오름차순':'내림차순'),()=>{reverse=!reverse;refresh()})
 if(reverse){sprite(255,-18,48);sprite(49,-18,48)}
 tool(3,'검색 모드 · '+(auto?'자동 입력':'직접 선택'),()=>{auto=!auto;refresh()},auto)
 tool(4,'검색어 기억 · '+(keep?'켬':'끔'),()=>{keep=!keep;remember();refresh()},!keep)
 tool(5,'터미널 크기 · '+['Tall','Small','Full'][style],(d=1)=>{style=(style+d+3)%3;resize()},style!=0)
 tool(6,'아이템 필터',()=>{type=type==1?0:1;cpu=false;refresh()},type==1)
 tool(7,'유체 필터',()=>{type=type==2?0:2;cpu=false;refresh()},type==2)
 tool(8,'에센시아 표시 · '+(hideE?'꺼짐':'켜짐'),()=>{hideE=!hideE;if(type===3)type=0;cpu=false;refresh()},hideE)
 texture('ref',144,396,75,54,170+add,-4)
 zone(170+add,-4,24,19,cpu?'터미널로 돌아가기':'제작 현황',()=>{cpu=!cpu;q.value='';refresh()})
 if(list){for(let i=0;i<rows;i++)line(result[i+pos],i)}else for(let i=0;i<rows*cols;i++)slot(result[i+pos*cols],9+i%cols*18,18+Math.floor(i/cols)*18)
 let x=175+add,y=18+Math.round((rows*18-17)*pos/(limit()||1))
 texture('ref',230,288,36,45,x,y)
 buttons.forEach((b,i)=>{let on=i==5?list:cpu?i==4:i==type;b.style.background=on?'#336880':'#30343a';b.setAttribute('aria-pressed',String(on));if(i==5)b.textContent=list?'격자 보기':'목록 보기'})
 $('mode').textContent=bundle.label
  $('labels').textContent=(cpu?'제작 잔여량':(view?viewNames[view]:['전체','아이템','유체','에센시아'][type]))+' '+result.length+'종　·　'+(result.length?(matchMedia('(pointer:coarse)').matches?'슬롯 터치로 상세 보기':'/ 검색'):'Esc로 초기화')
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
 $('info').innerHTML='<strong>Item Subsets</strong><p>표시할 항목을 선택하세요.</p>'+['전체','아이템','유체','에센시아','보유 중','제작 가능'].map((t,i)=>'<button data-filter="'+i+'">'+t+'</button>').join('')
 $('info').querySelectorAll('[data-filter]').forEach(b=>b.onclick=()=>{let i=+b.dataset.filter;pop.close();view=[0,0,0,0,2,1][i];hideE=false;type=i<4?i:0;cpu=false;q.value='';refresh()})
 pop.showModal()
}
function detail(a){
 $('info').innerHTML='<canvas id=large width=80 height=80 style="float:left;margin:0 12px 8px 0;background:#555"></canvas>'+description(a)
 if(a.idx>=0){const g=$('large').getContext('2d');g.imageSmoothingEnabled=false;g.drawImage(tex.icons,a.idx%64*16,(a.idx>>6)*16,16,16,0,0,80,80)}


 pop.showModal()
}
function localStorageSafe(){try{return localStorage.meSearch||''}catch{return ''}}
function remember(){if(capture)return;try{localStorage.meSearch=keep?q.value:'';localStorage.keepME=keep?'1':'0'}catch{}}
try{keep=localStorage.keepME!='0'}catch{}
function reset(){hideE=false;type=0;view=0;cpu=false;q.value='';remember();refresh()}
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
$('help').onclick=()=>{$('info').innerHTML='<b>ME Terminal</b><p>PC에서 저장한 시점의 재고입니다. 슬롯을 눌러 상세 보기, 위아래로 밀어 스크롤, 망치로 제작 현황을 볼 수 있습니다.</p><small>AE2 화면 및 버튼 텍스처 · AlgorithmX2, Applied Energistics 2 및 GTNH 기여자 · <a href="https://github.com/GTNewHorizons/Applied-Energistics-2-Unofficial/tree/rv3-beta-1104-GTNH/src/main/resources/assets/appliedenergistics2/textures/guis" target="_blank" rel="noopener">원본</a> · <a href="https://creativecommons.org/licenses/by-nc-sa/3.0/" target="_blank" rel="noopener">CC BY-NC-SA 3.0</a> (배치 및 크기 조정, 동일 조건). 아이템은 GTNH 2.9.2 각 모드 제작자 및 GTNH-AE2-Discord 아이콘 자료. 개인용 화면 시안.</small>';pop.showModal()}
const actions=['전체','아이템','유체','에센시아','CPU','목록 보기']
let buttons=[]
function toolbar(){
 if(!document.createElement)return
 const nav=document.createElement('nav')
 nav.style.cssText='display:flex;gap:4px;max-width:100%;margin:0 auto 8px;padding:0 5px'
 box.before(nav)
 buttons=actions.map((s,i)=>{
  const b=document.createElement('button')
  b.type='button';b.textContent=s;b.style.cssText='font:600 12px system-ui;padding:7px clamp(3px,1.2vw,12px);border:1px solid #616873;white-space:nowrap;color:white'
  if(i===3)b.title='에센시아만 표시'
  b.onclick=()=>{
   if(i===5){const at=pos*stride();list=!list;refresh();scrollRows(Math.floor(at/stride()));return}
   cpu=i===4;type=i<4?i:0;view=0;if(i===3)hideE=false;refresh()
  }
  nav.append(b);return b
 })
 q.placeholder='검색  /';q.style.backgroundColor='#343a40'
}
async function start(){for(let n of Object.keys(assets)){let i=new Image;i.src='data:image/png;base64,'+assets[n];await i.decode();tex[n]=i}tip.style.maxHeight="85vh";tip.style.overflowWrap="anywhere";toolbar();window.onresize=resize;resize()}
return start()
