// The workshop in this slide runs the same controls and recipe encoder as the game.
function arrayLesson(p){
 const el=id=>document.getElementById(id)
 const panel=el('arrayPanel'),host=el('workshop'),tip=el('tip'),cursor=el('guide'),take=el('takeOver')
 const stage=setup(p,'<div class="cap line">'+capacity+'</div><div class="run">'+row('진행 상태','')+'</div><div class="mix line">'+mix+'</div><div class="bottom"><button class="craft">정렬 크래프팅</button></div>')
 sprite(stage,'ARear',190,160,360,0);sprite(stage,'AFront',190,160,360,1)
 const marks=Array.from({length:6},(_,i)=>tag(stage,String(i),220+(i-2.5)*47,223-(i-2.5)*19))
 const craft=one(p,'.craft'),status=one(p,'.run strong')
 const seed=[1,1,1,0,0,0], data=[]
 let frame,doc,manual,mode,at,ops,recipe,script,waiting=0,started=0,origin,clickAt=-10
 let order=0
 function message(text,caption){line(el('craftText'),text);line(el('craftCaption'),caption)}
 function cue(sentence,example=''){line(el('instruction'),sentence);line(el('example'),example)}
 function visible(b){
  panel.classList.toggle('lesson',b);p.classList.toggle('crafting',b)
  bridge.send()
  tip.hidden=host.hidden=!b;cursor.hidden=true
  if(!b){host.replaceChildren();frame=doc=null}
 }
 function sync(){
  stockStats(p,data,6)
  const m=ops?.[0]
  const highlight=i=>bridge.active?!!data[i]?.active:mode==='sort'&&[m?.i,m?.j].includes(i)
  marks.forEach((e,i)=>e.style.color=highlight(i)?'var(--gold)':'var(--mut)')
  line(el('sequence'),Array.from({length:6},(_,i)=>data[i]?'<strong class="'+cls(data[i].k)+(highlight(i)?' active':'')+'">'+data[i].k+'</strong>':'<small>_</small>').join(''))
  flash(p,recipe?(recipe==='A007f017e027c'?'선택 정렬':'사용자 정의'):'미설정',recipe?'var(--b)':'var(--mut)')
  status.textContent=({empty:'입고 대기',ready:'정렬 적용 완료',load:'입고 중',sort:m?.swap?'두 칸 교환':'비교 중',done:'정렬 완료'})[mode]||'입고 대기'
  status.className=mode==='done'?'B':mode==='sort'?'warn':''
  craft.disabled=mode==='load'||mode==='sort'
  screenBox.classList.toggle('openable',mode==='empty'&&bridge.active)
  craft.textContent=recipe?'다시 크래프팅':'정렬 크래프팅'
 }
 function reset(automatic=true){
  if(bridge.active&&bridge.recipe)bridge.select(6)
  visible(false);manual=!automatic;recipe=null;ops=[];data.splice(0).forEach(o=>{motions.delete(o.el);o.el.remove()})
  mode='empty';at=t;script=null;waiting=0;order=0
  message('Click an empty array warehouse to open the workshop.<br>Players build a sorting algorithm by comparing values<br>and deciding when to swap them.','Empty array')
  sync()
 }
 function point(x,y,press=false){
  cursor.hidden=false
  cursor.style.left=(x-5)+'px';cursor.style.top=(y-5)+'px'
  if(press)clickAt=t
  const f=Math.min(1,(t-clickAt)/.29)
  cursor.firstElementChild.style.opacity=1-f
  cursor.firstElementChild.style.transform='scale('+(.5+f)+')'
 }
 function center(target){
  const r=target.getBoundingClientRect(),box=frame.getBoundingClientRect()
  return [host.offsetLeft+frame.offsetLeft+(r.left+r.width/2),host.offsetTop+frame.offsetTop+(r.top+r.height/2)]
 }
 function pointer(target,type,xy){
  const w=frame.contentWindow
  target.dispatchEvent(new w.PointerEvent(type,{pointerId:47,pointerType:'mouse',isPrimary:true,bubbles:true,cancelable:true,button:0,buttons:type==='pointerup'?0:1,clientX:xy[0]-host.offsetLeft,clientY:xy[1]-host.offsetTop}))
 }
 function* walkthrough(){
  const q=s=>doc.querySelector(s),cell=i=>doc.querySelectorAll('.array li')[i]
  const move=(node,seconds,action=null,drag=false)=>({node,seconds,action,drag})
  const hold=seconds=>({seconds})
  const press=(node,seconds)=>move(node,seconds,()=>node.click())
  cue('Drag across the six values to select the range.','')
  yield move(cell(0),.44,xy=>pointer(cell(0),'pointerdown',xy))
  yield move(cell(5),.88,xy=>pointer(q('main'),'pointerup',xy),true)
  yield hold(.32)
  for(let i=0;i<3;i++){
   const values=Array.from(doc.querySelectorAll('.array li'),v=>+v.textContent)
   const min=Math.min(...values.slice(i)),speed=i===0?1:.57
   cue(i===0?'Compare the first value with the smallest value in the range.':'Repeat on the remaining values. Leave the sorted positions locked.',values[i]+' > '+min)
   const menu=q('.section-extrema')
   yield move(menu,.38*speed,()=>menu.classList.add('demo'))
   yield hold(.16)
   yield press(q('[data-section-compare]'),.22*speed)
   menu.classList.remove('demo')
   const operand=doc.querySelectorAll('.section-operand')[1]
   yield move(operand,.5*speed,()=>operand.classList.add('demo'))
   yield press(operand.querySelector('button[title="최솟값"]'),.34*speed)
   operand.classList.remove('demo')
   const operator=q('.comparison-operator')
   yield move(q('.operator-trigger'),.31*speed,()=>operator.classList.add('demo'))
   yield press(q('[data-operator=">"]'),.31*speed)
   operator.classList.remove('demo')
   yield hold(.24*speed)
   yield press(q('.section-swap-confirm'),.43*speed)
   cue('Swap the two values to put the smallest one in the next open position.',min+' moves to slot '+i)
   yield hold(.44)
   if(i<2){
    yield move(cell(i),.45*speed,()=>cell(i).dispatchEvent(new frame.contentWindow.MouseEvent('contextmenu',{button:2,bubbles:true,cancelable:true})))
    yield hold(.25)
   }
  }
  cue('The sample is in order. Save the comparisons and apply them to this warehouse.','3 comparisons')
  yield press(q('.sorting-completion button'),.62)
  yield hold(.85)
  yield press(q('.warehouse-confirm button:last-child'),.6)
 }
 function guide(){
  if(!script||manual||!doc)return
  if(!waiting){
   const next=script.next()
   if(next.done){script=null;return}
   waiting=next.value;started=t
   if(!origin)origin=[1060,627]
  }
  const {node,seconds,action,drag}=waiting
  const f=Math.min(1,(t-started)/seconds),u=f*f*(3-2*f),dest=node?center(node):origin
  const xy=origin.map((x,i)=>x+(dest[i]-x)*u)
  point(...xy,!!action&&f===1)
  if(drag)pointer(doc.querySelector('main'),'pointermove',xy)
  if(f===1){origin=dest;waiting=null;action?.(xy)}
 }
 function handsOn(){
  if(!doc)return
  manual=true;script=null;cursor.hidden=true;take.textContent='자동 시연 보기'
  doc.querySelectorAll('.demo').forEach(x=>x.classList.remove('demo'))
  cue('Choose a range and try your own comparisons. Once the values are sorted, apply the steps to the warehouse.')
 }
 function workshop(byHand){
  if(mode==='work'||craft.disabled)return
  manual=byHand;mode='work';visible(true);waiting=null;origin=null;script=null
  cue('Select a range of values to start sorting.')
  take.textContent=manual?'자동 시연 보기':'직접 해보기'
  take.onclick=()=>{if(manual){reset();run(true)}else{reset(false);workshop(true)}}
  const instance=document.createElement('iframe')
  frame=instance
  frame.title='정렬 알고리즘 공방'
  frame.onload=()=>{
   if(instance!==frame||!instance.contentWindow.isReady)return
   doc=frame.contentDocument
   frame.contentWindow.sendToArray=apply
   doc.getElementById('return').onclick=()=>{if(recipe){visible(false);mode='done';manual=true;at=Infinity;sync()}else reset(false)}
   doc.addEventListener('pointerdown',e=>{if(e.isTrusted&&!manual)handsOn()},true)
   doc.addEventListener('keydown',e=>{
    if(e.ctrlKey||e.metaKey||e.altKey)return
    if(['ArrowRight','ArrowLeft','PageDown','PageUp','Home','End','r','R','n','N','f','F',' '].includes(e.key)){
     if(e.key===' '&&e.target.closest('button'))return
     e.preventDefault();document.dispatchEvent(new KeyboardEvent('keydown',{key:e.key}))
    }
   },true)
   if(manual)handsOn();else script=walkthrough()
  }
  frame.srcdoc=craftHTML;host.replaceChildren(frame)
 }
 function apply(code){
  if(!/^[AD](?:[0-9a-f]{4}){1,1024}$/.test(code))return
  const wasManual=manual
  reset(!wasManual);recipe=code;if(bridge.active)bridge.select(6,code);mode='ready';at=t+.95
  message('The warehouse now uses the comparisons the player<br>chose in the workshop. Once all six boxes arrive,<br>the algorithm sorts them by <strong>item ID</strong>.','Sorting algorithm applied')
  sync();run(true)
 }
 function plan(){
  const vals=data.map(o=>o.k)
  if(recipe==='A007f017e027c')return traces.crafted[vals.reduce((m,k,i)=>m+(k<<i),0)].slice()
  const moves=[]
  function resolve(v){
   if(v<6)return v
   let best=-1
   for(let i=0;i<6;i++)if((v&(1<<i))&&(best<0||(v<128?vals[i]<vals[best]:vals[i]>vals[best])))best=i
   return best
  }
  function compareAt(i,j){
   if(i===j||i<0||j<0)return
   const swap=vals[i]>vals[j]
   moves.push({i,j,swap})
   if(swap)[vals[i],vals[j]]=[vals[j],vals[i]]
  }
  for(let i=1;i<recipe.length;i+=4)compareAt(resolve(parseInt(recipe.slice(i,i+2),16)),resolve(parseInt(recipe.slice(i+2,i+4),16)))
  for(let i=1;i<6;i++)for(let j=i;j>0;j--){
   const [a,b]=recipe[0]==='D'?[j,j-1]:[j-1,j]
   if(vals[a]<=vals[b])break
   compareAt(a,b)
  }
  return moves
 }
 function pos(o,i,h=0,z=4){place(o.el,190+(i-2.5)*47,167-(i-2.5)*19-h,77,z)}
 function receive(k){
  const index=data.length,o={k,el:sprite(stage,cargo(k),0,0,77,15)}
  data.push(o)
  tween(o.el,f=>{const u=Math.min(1,f/.84);pos(o,index-(index+2)*(1-u)**2,48*Math.sin(f*Math.PI),15);o.el.style.opacity=Math.min(1,5*f)},()=>pos(o,index))
  sync()
 }
 craft.onclick=()=>workshop(true)
 stage.onclick=()=>{if(mode==='empty')workshop(true)}
 screenBox.onclick=e=>{if(mode==='empty'&&Math.abs(e.offsetX/screenBox.clientWidth-.62)<.16&&Math.abs(e.offsetY/screenBox.clientHeight-.4)<.29)workshop(true)}
 stage.setAttribute('aria-label','배열 창고 열기')
 let lastState=''
 function renderShelf(x){
  const byID=new Map(data.map(o=>[o.id,o]))
  data.length=0
  x.first.forEach(b=>{
   const el=byID.get(b.id)?.el||sprite(stage,cargo(b.k),0,0,77,4)
   place(el,b.x+10,b.y+44,77,4+b.layer*3)
   el.style.opacity=b.alpha
   data.push({...b,el})
  })
  const next=x.complete?'done':x.motion?'sort':data.length?'load':'ready'
  const stamp=[next,x.motion,...data.map(o=>o.id+'-'+o.active)].join()
  if(lastState===stamp)return
  lastState=stamp;mode=next;ops=[{swap:x.motion==='Exchange'}]
  if(mode==='done'){
   at=manual?Infinity:t+4
   message('The warehouse sorted all six boxes by item ID.<br>The order follows the comparisons the player made<br>in the workshop.','Sorted item IDs')
  }else line(el('craftCaption'),{sort:'Comparing item IDs',load:'Incoming item IDs',ready:'Sorting algorithm applied'}[mode])
  sync()
 }
 reset()
 return fromUnity=>{
  if(bridge.active&&recipe&&mode!=='work'){
   if(mode==='done'&&t>=at){reset();lastState='';return}
   if(fromUnity&&bridge.frame)renderShelf(bridge.frame)
   return
  }
  if(fromUnity)return
  if(mode==='empty'&&!manual){
   const elapsed=t-at,f=Math.max(0,Math.min(1,(elapsed-1.35)/.8))
   if(elapsed>=1.35)point(847+f*366,501-f*224,elapsed>=2.15&&clickAt<at)
   if(elapsed>=2.44)workshop(false)
  }else if(mode==='work')guide()
  else if(mode==='ready'||mode==='load'){
   if(t<at)return
   if(data.length<6){
    mode='load';receive(seed[(order+data.length)%6]);at=t+(data.length===6?.96:.62)
    line(el('craftCaption'),'Incoming item IDs')
   }else{
    mode='sort';ops=plan();at=t;sync();line(el('craftCaption'),'Comparing item IDs')
   }
  }else if(mode==='sort'){
   if(ops.length){
    const {i,j,swap}=ops[0],f=Math.min(1,(t-at)/(swap?.76:.4)),arc=Math.sin(Math.PI*f),d=swap?(j-i)*f*f*(3-2*f):0
    pos(data[i],i+d,arc*(swap?55:10),12);pos(data[j],j-d,arc*(swap?-10:10),10)
    if(f<1)return
    if(swap)[data[i],data[j]]=[data[j],data[i]]
    data.forEach((o,k)=>pos(o,k));ops.shift();at=t;sync()
   }
   if(!ops.length){
    mode='done';at=t+3.25;sync();line(el('craftCaption'),'Sorted item IDs')
    if(recipe==='A007f017e027c')message('The same steps now sort boxes instead of sample numbers.<br>Each swap moves the lowest remaining ID to the front.<br><strong class="blue">Blue boxes (0)</strong> come before <strong class="orange">orange boxes (1)</strong>.','Sorted item IDs')
   }
  }else if(mode==='done'&&t>=at){
   if(!manual)reset()
   else{order=(order+1)%6;data.splice(0).forEach(o=>o.el.remove());mode='ready';at=t+.5;sync()}
  }
 }
}
