// The selection-sort walkthrough is also the default when opening the result directly.
const selectionRecipe='A007f017e027c'
let savedRecipe=selectionRecipe

function workshopLesson(byHand){
 const host=$('#workshop'),cursor=$('#guide'),take=$('#takeOver')
 let frame,doc,manual=byHand,script,waiting,origin,started,clickAt=-10,applied=false
 function cue(sentence,example=''){line($('#instruction'),sentence);line($('#example'),example)}
 function point(x,y,press=false){
  cursor.hidden=false
  cursor.style.left=(x-5)+'px';cursor.style.top=(y-5)+'px'
  if(press)clickAt=t
  const f=Math.min(1,(t-clickAt)/.29)
  cursor.firstElementChild.style.opacity=1-f
  cursor.firstElementChild.style.transform='scale('+(.5+f)+')'
 }
 function center(target){
  const r=target.getBoundingClientRect()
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
  if(!doc||applied)return
  manual=true;script=null;cursor.hidden=true;take.textContent='자동 시연 보기'
  doc.querySelectorAll('.demo').forEach(x=>x.classList.remove('demo'))
  cue('Choose a range and try your own comparisons. Once the values are sorted, apply the steps to the warehouse.')
 }
 function workshop(){
  cursor.hidden=true
  cue('Select a range of values to start sorting.')
  take.textContent=manual?'자동 시연 보기':'직접 해보기'
  take.onclick=()=>open(page,true,!manual)
  const instance=document.createElement('iframe')
  frame=instance
  frame.title='정렬 알고리즘 공방'
  frame.onload=()=>{
   if(!instance.isConnected||!instance.contentWindow?.isReady)return
   doc=frame.contentDocument
   frame.contentWindow.sendToArray=apply
   doc.getElementById('return').onclick=()=>open(page+(applied?1:-1))
   doc.addEventListener('pointerdown',e=>{if(e.isTrusted&&!manual)handsOn()},true)
   doc.addEventListener('keydown',e=>{
    if(e.ctrlKey||e.metaKey||e.altKey)return
    if(['ArrowRight','ArrowLeft','PageDown','PageUp','Home','End'].includes(e.key)){
     e.preventDefault();document.dispatchEvent(new KeyboardEvent('keydown',{key:e.key}))
    }
   },true)
   if(manual)handsOn();else script=walkthrough()
  }
  frame.srcdoc=craftHTML;host.replaceChildren(frame)
 }
 function apply(code){
  if(!/^[AD](?:[0-9a-f]{4}){1,1024}$/.test(code))return
  if(!frame.isConnected)return
  savedRecipe=code
  applied=true;script=null;cursor.hidden=true
  doc.querySelector('.warehouse-confirm').close()
  doc.querySelector('.sorting-completion button').disabled=true
  doc.querySelector('.craft-hint').textContent='배열 창고에 적용했어요.'
  doc.querySelector('#return').textContent='정렬 결과 보기 →'
  cue('The warehouse will use these comparisons to sort the next six boxes.',(code[0]==='A'?'Ascending':'Descending')+' order')
  take.textContent='다시 만들기'
  take.onclick=()=>open(page,true,true)
 }
 workshop()
 return guide
}

function arrayShelf(p,recipe){
 const el=id=>document.getElementById(id)
 const stage=setup(p,'<div class="cap line">'+capacity+'</div><div class="run">'+row('진행 상태','')+'</div><div class="mix line">'+mix+'</div><div class="bottom"><button class="craft">정렬 크래프팅</button></div>')
 sprite(stage,'ARear',190,160,360,0);sprite(stage,'AFront',190,160,360,1)
 const marks=Array.from({length:6},(_,i)=>tag(stage,String(i),220+(i-2.5)*47,223-(i-2.5)*19))
 const craft=one(p,'.craft'),status=one(p,'.run strong')
 const seed=[1,1,1,0,0,0], data=[]
 let mode=recipe?'ready':'empty',at=0,ops=[]
 function message(text){line(el('craftText'),text)}
 function sync(){
  stockStats(p,data,6)
  const m=ops?.[0]
  const highlight=i=>bridge.active?!!data[i]?.active:mode==='sort'&&[m?.i,m?.j].includes(i)
  marks.forEach((e,i)=>e.style.color=highlight(i)?'var(--gold)':'var(--mut)')
  flash(p,recipe?(recipe===selectionRecipe?'선택 정렬':'사용자 정의'):'미설정',recipe?'var(--b)':'var(--mut)')
  status.textContent=({empty:'입고 대기',ready:'정렬 적용 완료',load:'입고 중',sort:m?.swap?'두 칸 교환':'비교 중',done:'정렬 완료'})[mode]||'입고 대기'
  status.className=mode==='done'?'B':mode==='sort'?'warn':''
  craft.disabled=mode==='load'||mode==='sort'
  screenBox.classList.toggle('openable',mode==='empty'&&bridge.active)
  craft.textContent=recipe?'다시 크래프팅':'정렬 크래프팅'
 }
 function plan(){
  const vals=data.map(o=>o.k)
  if(recipe===selectionRecipe)return traces.crafted[vals.reduce((m,k,i)=>m+(k<<i),0)].slice()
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
 const workshopPage=slides.indexOf($('#sortingWorkshop'))
 const edit=()=>open(workshopPage,true,true)
 craft.onclick=recipe?edit:()=>open(workshopPage)
 if(!recipe){
  stage.onclick=edit
  screenBox.onclick=e=>{
   if(Math.abs(e.offsetX/screenBox.clientWidth-.62)<.16&&Math.abs(e.offsetY/screenBox.clientHeight-.4)<.29)edit()
  }
  stage.setAttribute('aria-label','배열 창고 열기')
  sync()
  return ()=>{}
 }
 message('Once all six boxes arrive, the warehouse runs the comparisons saved in the workshop. Watch the boxes move as their <strong>item IDs</strong> change places.')
 sync()
 function finished(){
  const descending=recipe[0]==='D'
  const first=descending?'orange':'blue',second=descending?'blue':'orange'
  message('The warehouse has sorted all six boxes by item ID.<br><strong class="'+first+'">'+(descending?'Orange boxes (1)':'Blue boxes (0)')+'</strong> now come before <strong class="'+second+'">'+(descending?'blue boxes (0)':'orange boxes (1)')+'</strong>.')
 }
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
  if(mode==='done')finished()
  sync()
 }
 return fromUnity=>{
  if(bridge.active){
   if(fromUnity&&bridge.frame)renderShelf(bridge.frame)
   return
  }
  if(mode==='ready'||mode==='load'){
   if(t<at)return
   if(data.length<6){
    mode='load';receive(seed[data.length]);at=t+(data.length===6?.96:.62)
   }else{
    mode='sort';ops=plan();at=t;sync()
   }
  }else if(mode==='sort'){
   if(ops.length){
    const {i,j,swap}=ops[0],f=Math.min(1,(t-at)/(swap?.76:.4)),arc=Math.sin(Math.PI*f),d=swap?(j-i)*f*f*(3-2*f):0
    pos(data[i],i+d,arc*(swap?55:10),12);pos(data[j],j-d,arc*(swap?-10:10),10)
    if(f<1)return
    if(swap)[data[i],data[j]]=[data[j],data[i]]
    data.forEach((o,k)=>pos(o,k));ops.shift();at=t;sync()
   }
   if(!ops.length){mode='done';sync();finished()}
  }
 }
}
