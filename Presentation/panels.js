const root=document.getElementById('mosaic-five')
const one=(e,s)=>e.querySelector(s)
const row=(a,b)=>'<div class="r">'+a+'<strong>'+b+'</strong></div>'
const track=()=>'<div class="track"><i></i><i></i><i></i></div>'
const mix='<div class="r">물품 구성</div>'+track()+'<div class="r"><span class="A"></span><span class="B"></span></div>'
const capacity=row('수용량','')+track()
const colors=['#5a90ff','#ffa443','#bd9afb']

function bars(el,values,den,cs=colors){
 Array.from(el.children).forEach((v,i)=>{v.style.background=cs[i]||'transparent';v.style.width=(den?(values[i]||0)/den*100:0)+'%'})
}
function stockStats(p,data,max){
 const n=data.length,a=data.filter(o=>o.k===0).length,box=one(p,'.mix')
 one(p,'.cap strong').textContent=n+' / '+max
 bars(one(p,'.cap .track'),[n],max,[n===max?'#f56354':n>=max*.8?'#efbb41':'#36c08a'])
 bars(one(box,'.track'),[a,n-a],n)
 one(box,'.A').textContent='A　'+a+'개';one(box,'.B').textContent='B　'+(n-a)+'개'
}
function setup(p,body){
 p.innerHTML='<header>'+p.getAttribute('aria-label')+'<span class="op"></span></header><div class="stage"></div><small></small>'+body
 return one(p,'.stage')
}
function place(el,x,y,w,z){
 el.style.left=x/3.8+'%';el.style.top=y/3.30435+'%';if(w)el.style.width=w/3.8+'%';el.style.zIndex=z
}
function sprite(stage,key,x,y,w,z){
 const el=document.createElement('img');el.alt='';el.src=assets[key];el.dataset.key=key;stage.append(el);place(el,x,y,w,z);return el
}
function tag(stage,str,x,y){
 const el=document.createElement('span');el.textContent=str;stage.append(el);place(el,x,y,0,60);return el
}
function flash(p,str,c){const op=one(p,'.op');op.textContent=str;op.style.color=c}
function key(k){return k?'B':'A'}
function label(k){return key(k)+k}
function cargo(k){return 'SCargo'+key(k)+'Top'}
const beat=.54,exchange=.44,compare=.25
let t=0,last=0,views=[],rate=1
const motions=new Map()
function tween(el,fn,finish){
 motions.set(el,{start:t,fn,finish})
 fn(0)
}
function animate(){
 for(const [el,m] of motions){
  const f=Math.min(1,(t-m.start)/beat)
  m.fn(f)
  if(f>=1){motions.delete(el);if(m.finish)m.finish()}
 }
}
function arrive(el,dx,dy){
 tween(el,f=>{const u=(1-f)**2;el.style.translate=dx*u+'% '+dy*u+'%';el.style.opacity=1-u})
}
function storeView(p,q,mode){
 const first=q?'FRONT':'TOP'
 const stage=setup(p,'<div class="cap line">'+capacity+'</div><div class="summary">'+row(q?'다음 출고 물품':'최상단 물품','')+row('입고 후 경과 시간','')+row('남은 유통기한','')+'<div class="mix line">'+mix+'</div></div><div class="list" hidden><table><thead><tr><th>순서</th><th>물품</th><th>경과</th><th>남은 기한</th></tr></thead><tbody></tbody></table><div class="buttons nav"><button>이전</button><span></span><button>다음</button></div></div><div class="bottom"><button>전체 재고 보기</button></div>')
 const w=q?353:220
 sprite(stage,q?'QFrame':'SFrame',190,160,w,0)
 sprite(stage,q?'QFront':'SFront',190,q?160:209,q?w:172,30)
 const marker=tag(stage,first,q?310:305,q?155:70)
 const gap=q?sprite(stage,'QGap',174.6,153.8,31,16):null
 const list=one(p,'.list'),summary=one(p,'.summary'),toggle=one(p,'.bottom button'),[prev,next]=list.querySelectorAll('button')
 const values=summary.querySelectorAll('strong')
 const frames=traces[mode+(q?'queue':'stack')],objects=new Map()
 let stock=[],step=0,at=0,page=0,expires=0,seen=-1
 const boxes=new Map()
 function renderBoxes(instant){
  const n=stock.length,shown=new Set()
  if(gap)gap.hidden=n<=6
  marker.hidden=!n
  if(!q)place(marker,303,198-(Math.min(n,6)-1)*21.5,0,60)
  for(let i=0;i<Math.min(n,6);i++){
   if(q&&n>6&&i===3)continue
   const index=q?(n>6&&i>3?n-6+i:i):Math.min(n,6)-1-i
   const o=stock[index];shown.add(o)
   const name=(q?'Q':'S')+'Cargo'+key(o.k)+(index===0?'Top':'')
   const x=q?190+(2.5-i)*30.755:190,y=q?162.32+(2.5-i)*17.756:209-i*21.5
   let el=boxes.get(o)
   if(!el){
    el=sprite(stage,name,x,y,q?92.64:112,1);boxes.set(o,el)
    if(!instant)arrive(el,q?-63:0,q?-38:-44)
   }else if(!instant){
    const oldX=parseFloat(el.style.left)*3.8,oldY=parseFloat(el.style.top)*3.30435
    if(Math.abs(oldX-x)+Math.abs(oldY-y)>.01)tween(el,f=>{const u=(1-f)**2;place(el,x+(oldX-x)*u,y+(oldY-y)*u,0,q?12-i:i+1)})
   }
   if(el.dataset.key!==name){el.src=assets[name];el.dataset.key=name}
   place(el,x,y,0,q?12-i:i+1)
  }
  for(const [o,el] of boxes)if(!shown.has(o)){
   boxes.delete(o)
   if(!stock.includes(o)){
    el.style.zIndex=25
    tween(el,f=>{el.style.translate=(q?60*f:0)+'% '+(q?39:-45)*f+'%';el.style.opacity=1-f*f},()=>el.remove())
   }else el.remove()
  }
  one(p,'small').textContent=n>6?(q?'중간에 '+(n-5):'아래에 '+(n-6))+'개 더 있음':!n?'비어 있음':''
  stockStats(p,stock,30)
 }
 function refresh(){
  const age=o=>Math.floor((bridge.active?bridge.frame.now:t)-o.born),life=o=>bridge.active?Math.ceil(o.deadline-bridge.frame.now):Math.max(0,Math.ceil(55-t+o.born))
  const o=stock[0]
  values[0].textContent=o?label(o.k):'–';values[0].className=o?key(o.k):''
  values[1].textContent=o?age(o)+'초':'–';values[2].textContent=o&&life(o)<9000?life(o)+'초':'–'
  values[2].style.color=o&&life(o)<=10?'#ff766c':''
  if(list.hidden)return
  const pages=Math.max(1,Math.ceil(stock.length/6));page=Math.min(page,pages-1)
  one(list,'tbody').innerHTML=stock.slice(page*6,page*6+6).map((v,j)=>'<tr class="'+key(v.k)+'"><td>'+(j+page*6?j+page*6+1:first)+'</td><td>'+label(v.k)+'</td><td>'+age(v)+'초</td><td>'+(life(v)>9000?'–':life(v)+'초')+'</td></tr>').join('')
  one(list,'.nav span').textContent=(page+1)+' / '+pages;prev.disabled=page===0;next.disabled=page+1===pages
 }
 toggle.onclick=()=>{list.hidden=!list.hidden;summary.hidden=!list.hidden;page=0;toggle.textContent=list.hidden?'전체 재고 보기':'요약으로 돌아가기';refresh()}
 prev.onclick=()=>{page--;refresh()};next.onclick=()=>{page++;refresh()}

 function action(instant=false){
   const frame=frames[step],{adding,k,id,order}=frame
   if(adding)objects.set(id,{k,born:t})
   stock=order.map(i=>objects.get(i))
   flash(p,adding?(q?'ENQUEUE':'PUSH'):(q?'DEQUEUE':'POP'),adding?'#5edba5':'var(--gold)')
   changed(p,q,mode,frame,step)
   expires=t+1.15
   step=(step+1)%frames.length
   at=t+(mode==='intro'?1.34:mode==='pair'?(step===4?2.7:step===5?2.3:1.43):1.72)
   renderBoxes(instant);refresh()
 }
 function seed(){
   if(mode==='intro'){
    for(let i=0;i<4;i++)action(true)
    at=t+1
   }else action(true)
 }
 if(bridge.active){
  renderBoxes(true);refresh()
  line(document.querySelector(q?'#qr':mode==='pair'?'#sr':'#receipt'),'Waiting for a box')
  return ()=>{
   const x=bridge.frame
   if(!x)return
   const incoming=q?x.second:x.first
   if(incoming.length!==stock.length){
    const adding=incoming.length>stock.length
    const box=adding?incoming.find(o=>!objects.has(o.id)):stock[0]
    if(adding)objects.set(box.id,{...box,born:x.now})
    else objects.delete(box.id)
    stock=incoming.map(o=>objects.get(o.id))
    flash(p,adding?(q?'ENQUEUE':'PUSH'):(q?'DEQUEUE':'POP'),adding?'#5edba5':'var(--gold)')
    changed(p,q,mode,{k:box.k,adding,order:stock},step)
    step=stock.length?step+1:0
    expires=x.now+1;renderBoxes(false);refresh()
   }
   if(expires&&x.now>expires){flash(p,'','');expires=0}
   if(seen!==Math.floor(x.now*5)){seen=Math.floor(x.now*5);refresh()}
  }
 }
 seed()
 return ()=>{
  if(t>=at){
   if(!step&&mode==='intro'){step=4;action()}else action()
  }
  if(expires&&t>expires){flash(p,'','');expires=0}
  if(seen!==Math.floor(t)){seen=Math.floor(t);refresh()}
 }
}
function arrayView(p){
 const stage=setup(p,'<div class="cap line">'+capacity+'</div><div class="run">'+row('진행 상태','')+'</div><div class="mix line">'+mix+'</div><div class="bottom"><button class="craft">정렬 크래프팅</button></div><section class="edit" hidden><b>정렬 크래프팅</b><div class="r">비교할 두 칸을 눌러 정렬</div><div class="slots"></div><div class="r steps"></div><div class="buttons"><button>취소</button><button>창고에 적용</button></div></section>')
 sprite(stage,'ARear',190,160,360,0);sprite(stage,'AFront',190,160,360,1)
 const indices=Array.from({length:6},(_,i)=>tag(stage,String(i),220+(i-2.5)*47,223-(i-2.5)*19))
 const craft=one(p,'.craft'),status=one(p,'.run strong')
 const edit=one(p,'.edit'),[cancel,apply]=edit.querySelectorAll('button')
 let original=true,data=[],ops=[],start=0,auto=true,delay=0,batch=0,done=false,recipe=[],desc=false
 for(let end=5;end>0;end--)for(let i=0;i<end;i++)recipe.push([i,i+1])
 function methodName(){
  const ids=recipe.map(([a,b])=>desc?[b,a]:[a,b])
  if(ids.some(([a,b])=>a+1!==b))return '사용자 정의'
  const steps=ids.map(pair=>pair[0]).join('')
  let pass=''
  for(let end=5;end>0;end--){
   pass+='01234'.slice(0,end)
   if(steps===pass)return end<5?'버블 정렬':'사용자 정의'
  }
  return /^01(?:0)?2(?:1(?:0)?)?3(?:2(?:1(?:0)?)?)?4(?:3(?:2(?:1(?:0)?)?)?)?$/.test(steps)?'삽입 정렬':'사용자 정의'
 }
 function position(o,i,lift=0,z=4){place(o.el,190+(i-2.5)*47,167-(i-2.5)*19-lift,77,z)}
 function plan(){
  ops=[];done=false
  const nums=data.map(v=>v.k)
  if(original){ops=traces.sort[nums.reduce((m,k,i)=>m+(k<<i),0)].slice();start=t;return}
  function compare(i,j){
   const swap=nums[i]>nums[j]
   ops.push({i,j,swap})
   if(swap)[nums[i],nums[j]]=[nums[j],nums[i]]
  }
  for(const pair of recipe)compare(...pair)
  for(let i=1;i<6;i++)for(let j=i;j>0;j--){
   const x=desc?j:j-1,y=desc?j-1:j
   if(nums[x]<=nums[y])break
   compare(x,y)
  }
  start=t
 }
 function update(){
  stockStats(p,data,6)
  if(p.parentElement&&p.parentElement.parentElement.classList.contains('n5'))line(document.getElementById('sequence'),Array.from({length:6},(_,i)=>data[i]?item(data[i].k,data[i].k):'<small>_</small>').join(''))
  flash(p,methodName(),'var(--b)')
  status.textContent=ops.length?(ops[0].swap?'두 칸 교환':'비교 중'):done?'정렬 완료':auto?'입고 중':'입고 대기'
  status.className=done?'B':ops.length?'warn':''
  indices.forEach((el,i)=>el.style.color=ops.length&&[ops[0].i,ops[0].j].includes(i)?'var(--gold)':'var(--mut)')
 }
 function clear(){data.forEach(o=>o.el.remove());data=[];ops=[];auto=false;done=false;update()}
 function add(k,instant=false){
  if(data.length>=6)return
  const o={k,el:sprite(stage,cargo(k),0,0,77,5)}
  position(o,data.length);data.push(o)
  if(!instant){
    const index=data.length-1
    tween(o.el,f=>{const u=Math.min(1,f/.84);position(o,index-(index+2)*(1-u)**2,48*Math.sin(f*Math.PI),15);o.el.style.opacity=Math.min(1,5*f)})
  }
  if(data.length===6){auto=false;plan();start=t+beat}
  update()
 }
 let vals,pairs,selected,opened
 function drawCraft(){
  const up=vals.every((v,i)=>!i||v>=vals[i-1]),down=vals.every((v,i)=>!i||v<=vals[i-1])
  apply.disabled=!up&&!down
  one(edit,'.steps').textContent='비교 '+pairs.length+'회'+(up?' · 오름차순':down?' · 내림차순':'')
  const holder=one(edit,'.slots');holder.replaceChildren()
  vals.forEach((v,i)=>{
   const el=document.createElement('button');el.textContent=v;el.setAttribute('aria-pressed',String(selected===i))
   el.onclick=()=>{
    if(selected<0)selected=i
    else{
     if(selected!==i){
      pairs.push([selected,i])
      if(vals[selected]>vals[i])[vals[selected],vals[i]]=[vals[i],vals[selected]]
     }
     selected=-1
    }
    drawCraft()
   }
   holder.append(el)
  })
 }
 craft.onclick=()=>{vals=[2,1,3,4,6,5];pairs=[];selected=-1;opened=t;edit.hidden=false;drawCraft()}
 cancel.onclick=()=>{edit.hidden=true;start+=t-opened;delay+=t-opened}
 apply.onclick=()=>{original=false;recipe=pairs;desc=vals[0]>vals[5];edit.hidden=true;data.forEach((v,i)=>position(v,i));if(data.length===6)plan();update()}
 ;[1,0,1,0].forEach(k=>add(k,true));delay=2*beat
 return ()=>{
  if(!edit.hidden)return
  if(done&&t>=delay){clear();auto=true;batch++;delay=Math.ceil(t/(3*beat))*3*beat;update()}
  if(auto&&t>=delay){add([1,0,1,0,0,1][(data.length+batch)%6]);delay+=2*beat}
  if(!ops.length||t<start)return
  const o=ops[0],f=Math.min(1,(t-start)/(o.swap ? exchange : compare)),arc=Math.sin(f*Math.PI)
  const {i,j}=o,d=(j-i)*(o.swap?f*f*(3-2*f):0)
  position(data[i],i+d,arc*(o.swap?55:10),12)
  position(data[j],j-d,arc*(o.swap?-10:10),10)
  if(f===1){
   if(o.swap)[data[i],data[j]]=[data[j],data[i]]
   data.forEach((v,k)=>position(v,k))
   ops.shift();start+=o.swap?exchange:compare;done=!ops.length;delay=t+3*beat;update()
  }
 }
}
function hashView(p){
 const stage=setup(p,'<div class="hs line">'+row('분류 상태','분류 중')+'</div><div class="r line">Hash<div class="mini">'+[1,2,3].map(n=>'<button>'+n+'</button>').join('')+'</div></div><div class="formula">'+row('분류 계산','')+'</div><div class="output"></div><div class="total">'+row('누적 분류량','')+track()+'</div><div class="bottom"><button>분류 기록 보기</button></div>')
 sprite(stage,'HBase0',190,163,360,0)
 const dirs=[[-70,40],[-70,-40],[70,-40],[70,40]]
 const mark=dirs.map(([x,y],i)=>tag(stage,i===3?'입력':String(i),190+x*(i===3?1.96:1.76),165+y*(i===3?1.96:1.76)))
 const dash=Array.from({length:20},()=>tag(stage,'·',0,0))
 const box=sprite(stage,cargo(0),290,222,100,18)
 sprite(stage,'HGate0',190,163,360,12)
 let divisor=3,k=1,start=0,out=1,details=false,cursor=0
 let hist=[],counts=[0,0,0]
 const togg=one(p,'.bottom button'),divs=[...p.querySelectorAll('.mini button')],total=one(p,'.total')
 const side=['왼쪽','직진','오른쪽']
 function show(){
  out=traces.hash[divisor-1][k]
  flash(p,"Hash : "+divisor,"#c9adff")
  divs.forEach((b,i)=>b.setAttribute('aria-pressed',String(divisor===i+1)))
  one(p,'.hs strong').className='B'
  one(p,'.formula strong').innerHTML='<span class="'+key(k)+'">'+k+'</span>　%　'+divisor+'　=　<span class="warn">'+out+'</span>'
  mark.forEach((m,i)=>{m.className='port'+(out===i?' lit':'');m.style.opacity=i!==3&&i>=divisor ? .4 : 1})
  box.src=assets[cargo(k)]
  dash.forEach((el,i)=>{const [x,y]=dirs[i<11?3:out],f=i<11?(i+.5)/11*1.52:(i-10.5)/9*1.29;place(el,190+x*f,165+y*f,0,5);el.style.color=colors[k]})
  const table=one(p,'.output')
  table.innerHTML=''
  function line(values,head=false){
   const r=document.createElement('div');r.className='portrow'
   if(head)r.style.color='var(--mut)'
   for(const v of values){const cell=document.createElement('span');cell.innerHTML=v;r.append(cell)}
   table.append(r)
   return r
  }
  function icon(n){return '<img alt="'+key(n)+'" src="'+assets[cargo(n)]+'">'}
  if(details){
   line(['물품','계산','출구'],true)
   hist.forEach(([n,d,y])=>line([icon(n),n+' % '+d+' = '+y,side[y]]))
  }else{
   line(['출구','해당 품목','처리량'],true)
   side.forEach((name,i)=>{
    const items=[0,1].filter(n=>traces.hash[divisor-1][n]===i)
    const r=line([i+'　'+name,i>=divisor?'비활성':items.map(icon).join('')||'—',counts[i]+'개'])
    r.lastElementChild.style.color=colors[i]
    if(out===i)r.firstElementChild.className='warn'
   })
  }
  total.hidden=details
  const n=counts.reduce((a,b)=>a+b,0)
  one(total,'strong').textContent=n+'개';bars(one(total,'.track'),counts,n)
  togg.textContent=details?'요약으로 돌아가기':'분류 기록 보기'
 }
 function move(liveProgress){
  const u=(t-start)/beat,progress=liveProgress??Math.min(1,u<1?u*.75:.75+(u-1)*.25)
  const [x,y]=dirs[progress<.75?3:out],f=progress<.75?1.58*(1-progress/.75):1.3*(progress-.75)/.25
  place(box,190+x*f,155+y*f,100,progress<.28?17:10)
  box.hidden=progress===1
  if(box.dataset.waiting!==String(box.hidden)){box.dataset.waiting=String(box.hidden);one(p,'.hs strong').textContent=box.hidden?'대기 중':'분류 중'}
 }
 divs.forEach((b,i)=>b.onclick=()=>{divisor=i+1;start=t;show();move();feedback()})
 togg.onclick=()=>{details=!details;show()}
 if(bridge.active){
  divs.forEach((b,i)=>b.onclick=()=>{bridge.divisor=i+1;bridge.send()})
  let previous='',totalSeen=0
  show();move(1)
  one(p,'.formula strong').textContent='—'
  return ()=>{
   const x=bridge.frame
   if(!x)return
   const stamp=[x.divisor,x.k,x.total,x.progress>=0].join()
   if(previous!==stamp){
    previous=stamp
    if(x.total>totalSeen){
     totalSeen=x.total;counts[x.output]++;hist.unshift([x.k,divisor,x.output]);hist.length=Math.min(hist.length,4)
    }
    divisor=x.divisor;k=Math.max(0,x.k);show()
    if(x.k<0||x.progress<0&&x.output!==out)one(p,'.formula strong').textContent='—'
    divs.forEach(b=>b.disabled=x.progress>=0)
   }
   move(x.progress<0?1:x.progress)
  }
 }
 show();move()
 return ()=>{
  if(t-start>=2*beat&&!box.hidden){counts[out]++;hist.unshift([k,divisor,out]);if(hist.length>4)hist.length=4;show()}
  if(t-start>=3*beat){start+=3*beat;k=[0,1,0,0,1,1][cursor++%6];show()}
  move()
 }
}
function heapShelf(q){
const xy=[[200,88],[100,205],[300,205],[50,322],[150,322],[250,322],[350,322]]
function shape(parent,name,attrs){
 const el=document.createElementNS('http://www.w3.org/2000/svg',name)
 for(const [k,v] of Object.entries(attrs))el.setAttribute(k,v)
 parent.append(el);return el
}
const rails=[],docks=[]
xy.forEach(([x,y],i)=>{
 if(i){
  const [a,b]=xy[(i-1)>>1],rail=shape(q('#hmRails'),'g',{})
  const d='M'+(a+(x<a?-24:24))+' '+(b+12)+'L'+x+' '+y
  for(const [color,w] of [['#505860',8],['#1a1e22',5.5]])shape(rail,'path',{d,stroke:color,'stroke-width':w})
  rails[i]=shape(rail,'path',{d,stroke:'transparent','stroke-width':2})
 }
 const dock=shape(q('#hmPlatforms'),'g',{transform:'translate('+x+' '+y+')'})
 shape(dock,'use',{href:'#hmDock'})
 docks.push(dock)
})
return {xy,rails,docks}
}
function heapView(p){
 const q=s=>one(p,s),imgs=[assets.SCargoATop,assets.SCargoBTop]
 const stage=setup(p,'<div class="cap line">'+capacity+'</div><div class="summary">'+row('다음 출고 물품','')+row('남은 유통기한','')+row('10초 이내 만료','')+'<div class="mix line">'+mix+'</div></div><div class="list" hidden><table><thead><tr><th>출고 순서</th><th>물품</th><th>남은 기한</th></tr></thead><tbody></tbody></table></div><div class="bottom"><button>전체 재고 보기</button></div>')
 stage.append(one(root,'#heap-art').content.cloneNode(true))
 q('.op').style.color='var(--gold)'
 q('.bottom button').onclick=()=>{
  q('.list').hidden=!q('.list').hidden;q('.summary').hidden=!q('.list').hidden
  q('.bottom button').textContent=q('.list').hidden?'전체 재고 보기':'요약으로 돌아가기'
 }
const fields=p.querySelectorAll('.summary strong'),bars=p.querySelectorAll('i')
const {xy,rails,docks}=heapShelf(q)
let activeRail=null
function light(child=-1){
 if(child===activeRail)return
 activeRail=child
 const parent=(child-1)>>1
 rails.forEach((r,i)=>{r.setAttribute('stroke',i===child?'#ffc278':'transparent');r.classList.toggle('active',i===child)})
 docks.forEach((d,i)=>{d.style.color=i===child||i===parent||!i?'#ffbe73':'#656d73';d.classList.toggle('active',i===child||i===parent)})
}
function move(o,i){
 const [x,y]=xy[i]
 o.node.style.left=x/4+'%';o.node.style.top=(y-15)/3.94+'%'
 o.node.classList.toggle('first',i===0)
 o.node.style.zIndex=10+i
}
let stock=[]
function add(sec,k){
 const node=document.createElement('div'),im=document.createElement('img'),label=document.createElement('b')
 node.className='node';im.src=imgs[k];im.alt=k?'B':'A';label.textContent=sec+'초';node.append(im,label);q('.tree').append(node)
 stock.push({sec,k,node})
}
function draw(){
 stock.forEach(move)
 const n=stock.length,a=stock.filter(o=>!o.k).length,o=stock.reduce((a,b)=>a.sec<b.sec?a:b)
 bars[0].style.background='#36c08a';bars[3].style.background=colors[0];bars[4].style.background=colors[1];bars[4].style.width=(1-a/n)*100+'%';q('.cap strong').textContent=n+' / 30';bars[0].style.width=n/30*100+'%';bars[3].style.width=a/n*100+'%'
 fields[0].textContent=o.k?'B1':'A0';fields[0].className=o.k?'B':'A';fields[1].textContent=o.sec+'초';fields[1].style.color=o.sec<=10?'#ff846f':''
 fields[2].textContent=stock.filter(v=>v.sec<=10).length+'개'
 q('.summary span.A').textContent='A　'+a+'개';q('.summary span.B').textContent='B　'+(n-a)+'개'
 q('tbody').innerHTML=[...stock].sort((a,b)=>a.sec-b.sec).map(({k,sec},i)=>'<tr><td>'+(i+1)+'</td><td class="'+(k?'B':'A')+'">'+(k?'B1':'A0')+'</td><td>'+sec+'초</td></tr>').join('')
}
if(bridge.active){
 const entries=new Map()
 let previous=''
 function empty(){
  stockStats(p,[],30)
  fields.forEach(field=>field.textContent='–')
  q('tbody').replaceChildren()
  flash(p,'입고 대기','var(--mut)')
  line(document.querySelector('#heapstate'),'Waiting for a box')
 }
 empty()
 return ()=>{
  const x=bridge.frame
  if(!x)return
  const next=x.first,stamp=next.map(o=>o.id+'-'+Math.ceil(o.deadline-x.now)).join()
  if(stamp===previous)return
  previous=stamp
  const oldCount=stock.length
  for(const [id,o] of entries)if(!next.some(b=>b.id===id)){
   entries.delete(id)
   tween(o.node,f=>{o.node.style.translate='0 '+(-42*f)+'px';o.node.style.opacity=1-f},()=>o.node.remove())
  }
  stock=[]
  next.forEach((b,i)=>{
   const sec=Math.ceil(b.deadline-x.now)
   let o=entries.get(b.id)
   if(o)stock.push(o)
   else{
    add(sec,b.k);o=stock[i];entries.set(b.id,o)
    move(o,next.length-1)
    o.node.style.opacity=0
    o.node.getBoundingClientRect()
    o.node.style.transition='left .42s ease,top .42s ease,opacity .28s ease'
    o.node.style.opacity=1
   }
   o.sec=sec;o.node.querySelector('b').textContent=sec+'초'
  })
  if(!stock.length){empty();return}
  draw()
  if(stock.length!==oldCount){
   const incoming=stock.length>oldCount,up=stock.length===7
   flash(p,incoming?up?'SIFT UP':'입고':'출고','var(--gold)')
   light(up?2:-1)
   line(document.querySelector('#heapstate'),incoming?up?'The last box moves to the root':'A new box arrives':'The earliest deadline leaves first')
  }
 }
}
;[8,17,12,32,21,26,4].forEach((v,i)=>add(v,[0,1,0,0,1,1,1][i]))
const boxes=stock.slice(),cycle=24

const sequence=[
 traces.heap[0],
 [0,1,2,3,4,5,6],
 [0,1,6,3,4,5,2],
 traces.heap[1],
 [2,1,0,3,4,5],
 traces.heap[2]
]
let state=-1
const status=q('header span')
const pct=(time,start,length)=>Math.max(0,Math.min(1,(time-start)/length))
function placeAt(id,x,y,alpha=1,layer=30){
 const el=boxes[id].node
 el.style.left=x/4+'%';el.style.top=(y-15)/3.94+'%';el.style.opacity=alpha;el.style.zIndex=layer
}
function fly(id,a,b,f,lift,side=0,layer=30){
 const u=f*f*(3-2*f),arc=Math.sin(Math.PI*u)
 placeAt(id,a[0]+(b[0]-a[0])*u+side*arc,a[1]+(b[1]-a[1])*u-lift*arc,1,layer)
}
function trade(child,first,second,f){
 const parent=(child-1)>>1
 fly(first,xy[child],xy[parent],f,29,31,41)
 fly(second,xy[parent],xy[child],f,-18,-32,35)
}
function paint(t){
 const swap=exchange/beat,s=t<4?0:t<5+swap?1:t<7+swap?2:t<16?3:t<18+swap?4:5
 if(state!==s){
  state=s;stock=sequence[s].map(i=>boxes[i]);draw()
  boxes.forEach((o,i)=>{o.node.classList.toggle('first',stock[0]===o);o.node.style.opacity=stock.includes(o)?1:0})
 }
 stock.forEach((o,i)=>placeAt(sequence[s][i],...xy[i],1,i+10))
 if(s===0)boxes[6].node.style.opacity=0
 let caption='최소 힙',rail=-1
 if(t>=3&&t<4){
  caption='입고'
  const f=pct(t,3,1),u=1-(1-f)**2
  placeAt(6,350+108*(1-u),322-56*(1-u)-12*Math.sin(f*Math.PI),Math.min(1,4*f),45)
 }else if(s===1){
  caption='SIFT UP';rail=6
  trade(6,6,2,pct(t,5,exchange/beat))
 }else if(s===2){
  caption='SIFT UP';rail=2
  trade(2,6,0,pct(t,7,exchange/beat))
 }else if(s===3&&t>=15){
  caption='출고'
  const f=pct(t,15,1),u=f*f
  placeAt(6,200,88-141*u,1-pct(f,.55,.45),45)
 }else if(s===4&&t<17){
  caption='루트 교체'
  fly(2,xy[6],xy[0],pct(t,16,1),68,42,45)
  boxes[2].node.classList.remove('first')
 }else if(s===4){
  boxes[2].node.classList.add('first')
  caption='SIFT DOWN';rail=2
  trade(2,0,2,pct(t,18,exchange/beat))
 }
 light(rail)
 if(status.textContent!==caption)status.textContent=caption

}
paint(0)
return ()=>paint(t/beat%cycle)
}
