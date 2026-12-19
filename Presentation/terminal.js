// Future vision. All positions, orders, cargo IDs and inventory come from MainScene.
const terminalTypes={stack:'스택 창고',queue:'큐 창고',heap:'힙 창고',basic:'배열 창고'}
const terminalColors=['#76afff','#ffb455','#4adc94','#ce99ff','#ff7972','#ffe25d','#55efff']
const itemLetter=k=>String.fromCharCode(65+k)
const productName=k=>itemLetter(k)+k
const serial=n=>String(n).padStart(2,'0')

function inspector(index,kind,dismiss){
 const p=document.createElement('article')
 p.setAttribute('aria-label',terminalTypes[kind]+' '+serial(index+1))
 root.append(p)
 const stage=setup(p,'<div class="load"><div class="cap line">'+capacity+'</div><div class="activity">'+row('상태','')+'</div><div class="manifest"></div></div>')
 const close=document.createElement('button')
 close.textContent='×';close.setAttribute('aria-label','창고 닫기');close.onclick=dismiss
 one(p,'header').append(close)
 const stat=one(p,'.activity strong'),status=one(p,'.activity .r').firstChild
 const queue=kind==='queue',heap=kind==='heap',array=kind==='basic'
 let heapXY,marker,gap
 const sprites=new Map()
 if(heap){
  p.className='heap'
  stage.append(one(root,'#heap-art').content.cloneNode(true))
  heapXY=heapShelf(selector=>one(p,selector)).xy
 }else if(array){
  sprite(stage,'ARear',190,160,360,0);sprite(stage,'AFront',190,160,360,1)
  for(let i=0;i<6;i++)tag(stage,String(i),220+(i-2.5)*47,223-(i-2.5)*19)
 }else{
  sprite(stage,queue?'QFrame':'SFrame',190,160,queue?353:220,0)
  sprite(stage,queue?'QFront':'SFront',190,queue?160:209,queue?353:172,30)
  marker=tag(stage,queue?'FRONT':'TOP',queue?312:303,queue?160:198)
  if(queue)gap=sprite(stage,'QGap',174.6,153.8,31,16)
 }
 const counts=terminalColors.map((color,i)=>{
  const span=document.createElement('span')
  span.innerHTML='<b style="color:'+color+'">'+itemLetter(i)+'</b><span>0</span>'
  one(p,'.manifest').append(span);return span.lastChild
 })
 const limit=heap?7:6
 p.hidden=true
 let old=null,lastChange=-3,lastOp='',lastKind=-1
 function update(frame){
  p.hidden=false
  const boxes=frame.boxes,n=boxes.length,now=frame.now
  const incoming=old&&boxes.find(b=>!old.some(o=>o.id===b.id))
  const outgoing=old&&old.find(b=>!boxes.some(o=>o.id===b.id))
  const courier=outgoing&&frame.robots.find(r=>r.item===outgoing.id)
  if(outgoing||incoming){
   lastChange=now
   lastKind=(outgoing||incoming).k
   lastOp=courier?'로봇 '+serial(courier.number)+' 적재':outgoing?(outgoing.deadline<=now?'기한 만료':'출고'):'입고'
  }
  if(old===null||outgoing||incoming){
   one(p,'.cap strong').textContent=n+' / '+frame.capacity
   bars(one(p,'.cap .track'),[n],frame.capacity,['#49d5a4'])
   counts.forEach((el,i)=>el.textContent=boxes.filter(o=>o.k===i).length)
   one(p,'small').textContent=!n?'비어 있음':n>limit?(queue?'중간에 ':heap?'하위에 ':'아래에 ')+(n-limit+(queue?1:0))+'개 더 있음':''
   if(marker){
    marker.hidden=!n
    if(!queue)place(marker,303,198-(Math.min(n,6)-1)*21.5,0,60)
   }
   if(gap)gap.hidden=n<=6
  }
  const recent=now-lastChange<1.65
  const operation=lastOp==='입고'||lastOp==='기한 만료'?lastOp:'출고'
  flash(p,recent?operation:array?'선택 정렬':heap?'최소 힙':queue?'FIFO':'LIFO',
        recent?'var(--gold)':'var(--mut)')
  status.nodeValue=recent?lastOp:array?'정렬 기준':'다음 출고 물품'
  const k=recent?lastKind:boxes[0]?.k
  stat.textContent=!recent&&array?'품목 번호':k==null?'–':productName(k)
  stat.style.color=!recent&&array?'white':terminalColors[k]||'white'
  const visible=new Set()
  for(let j=0;j<Math.min(n,limit);j++){
   if(queue&&n>6&&j===3)continue
   const i=queue&&n>6&&j>3?n-6+j:j
   const b=boxes[i]
   visible.add(b.id)
   const face=(queue?'Q':'S')+'Cargo'+(b.k===1?'B':'A')+(i===0||heap||array?'Top':'')
   let unit=sprites.get(b.id)
   if(!unit){
    const el=sprite(stage,face,0,0,100,2)
    el.dataset.item=b.id;el.alt=productName(b.k)
    if(b.k>1)el.style.filter='hue-rotate('+[0,0,-86,60,145,-160,-34][b.k]+'deg) saturate(1.35)'
    if(!array)el.classList.add('boxSlide')
    unit={el}
    if(heap){unit.label=tag(stage,'',0,0);unit.label.className='ttl'}
    sprites.set(b.id,unit)
    if(old&&!array)arrive(el,queue?-50:0,-28)
   }
   const el=unit.el
   if(el.dataset.key!==face){el.src=assets[face];el.dataset.key=face}
   if(array){place(el,b.x+10,b.y+44,77,4+b.layer*3);el.style.opacity=b.alpha}
   else if(heap){
    const [x,y]=heapXY[i],cx=x*.95,cy=(y-17)*330.435/394
    place(el,cx,cy,94,i+3);place(unit.label,cx,cy+42,0,50)
    unit.label.textContent=Math.ceil(b.deadline-now)+'초'
   }else if(queue)place(el,190+(2.5-j)*30.755,162.32+(2.5-j)*17.756,92.64,12-j)
   else {
    const level=Math.min(n,6)-i-1
    place(el,190,209-level*21.5,112,level+1)
   }
  }
  for(const [id,{el,label}] of sprites)if(!visible.has(id)){
   label?.remove();sprites.delete(id)
   if(outgoing?.id===id)tween(el,f=>{el.style.translate=(queue?45*f:0)+'% '+(-48*f)+'%';el.style.opacity=1-f},()=>el.remove())
   else el.remove()
  }
  old=boxes
 }
 return {update,remove(){p.querySelectorAll('img').forEach(el=>motions.delete(el));p.remove()}}
}

function terminalOverview(){
 const floor=$('#factoryFloor'),hits=[]
 let selected=-1,card=null
 function select(i){
  if(selected>=0)hits[selected].setAttribute('aria-pressed','false')
  card?.remove()
  card=null
  selected=bridge.pose[5]=i
  if(i>=0){
   hits[i].setAttribute('aria-pressed','true')
   card=inspector(i,bridge.frame.pins[i].kind,()=>select(-1))
  }
 }
 return function render(fromUnity){
  const frame=bridge.frame
  if(!fromUnity||!frame?.pins)return
  // The camera and warehouse positions stay fixed for this slide.
  if(!hits.length)frame.pins.forEach((p,i)=>{
   const hit=document.createElement('button')
   hit.className='pin'
   hit.setAttribute('aria-label',terminalTypes[p.kind]+' '+serial(i+1))
   hit.setAttribute('aria-pressed','false')
   hit.style.left=p.u*100+'%'
   hit.style.top=p.v*100+'%'
   hit.style.width=(p.kind==='stack'?25:40)+'px'
   hit.onclick=()=>select(selected===i?-1:i)
   floor.append(hit)
   hits.push(hit)
  })
  if(card&&frame.focus===selected)card.update(frame)
 }
}
