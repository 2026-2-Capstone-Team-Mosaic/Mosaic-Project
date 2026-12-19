const $=s=>document.querySelector(s),main=$('main'),slides=[...document.querySelectorAll('.slide')]
let page=0,layout=0
const lastPage=slides.length-1
$('#totalPages').textContent='/　'+String(slides.length).padStart(2,'0')
function line(el,html){if(el._html!==html){el.innerHTML=html;el._html=html}}
const cls=k=>k?'orange':'blue',color=k=>k?'Orange':'Blue',item=(k,word)=>'<strong class="'+cls(k)+'">'+word+'</strong>'
function changed(p,q,mode,frame,step){
 if(mode==='detail'){
  const {k,adding,order}=frame
  line($('#receipt'),'<img alt="" src="'+assets[cargo(k)]+'">'+item(k,color(k)+' '+(adding?'box arrives':'box leaves'))+'<small>'+order.length+' in storage</small>')
 }
 if(mode==='pair'&&layout===2){
  if(bridge.active){
   if(frame.adding||step===4)line($(q?'#qr':'#sr'),item(frame.k,color(frame.k))+(frame.adding?' arrives':' leaves first'))
   return
  }
  const take=traces[q?'pairqueue':'pairstack'][4].k
  line($(q?'#qr':'#sr'),step<4?item(frame.k,color(frame.k)+' arrives')+'　'+(step+1)+' / 4':item(take,color(take))+' leaves first')
 }
}
function feedback(){
 if(layout===3){
  if(bridge.active){
   const x=bridge.frame
   if(!x||x.k<0)return line($('#route'),'Waiting for a box')
   if(x.progress<0&&x.output!==x.k%x.divisor)return line($('#route'),'Waiting for a box')
   return line($('#route'),'<img alt="" src="'+assets[cargo(x.k)]+'">'+item(x.k,x.k)+' % '+x.divisor+' = '+x.output+'<small>'+['Left exit','Straight ahead','Right exit'][x.output]+'</small>')
  }
  const el=one(root,'.formula strong'),d=+one(root,'.mini [aria-pressed=true]').textContent,k=+el.firstElementChild.textContent,port=traces.hash[d-1][k]
  line($('#route'),'<img alt="" src="'+assets[cargo(k)]+'">'+item(k,k)+' % '+d+' = '+port+'<small>'+['Left exit','Straight ahead','Right exit'][port]+'</small>')
 }
 if(layout===4){
  if(bridge.active)return
  const stage=one(root,'.op').textContent
  line($('#heapstate'),({'최소 힙':'Check the root','입고':'A new box arrives','SIFT UP':'Swap with the parent','출고':'Remove the root','루트 교체':'Move the last box to the root','SIFT DOWN':'Swap with a child'})[stage]||stage)
 }
}
function build(i,all=false){
 const p=document.createElement('article')
 p.setAttribute('aria-label',['스택 창고','큐 창고','배열 창고','해시 분류기','힙 창고'][i])
 if(i===4)p.className='heap'
 if(layout===0||layout===2)p.className='plain'
 if(all)p.style.left=(80+[0,1,4,2,3][i]*292)+'px'
 root.append(p)
 if(i===2&&!all)return arrayShelf(p,slides[page].id==='sortedArray'?savedRecipe:'')
 if(i<2)return storeView(p,i===1,layout===0?'intro':layout===1?'detail':'pair')
 return [arrayView,hashView,heapView][i-2](p)
}
function drawExampleStack(){
 const model=$('.ai-search .stack-model')
 if(model.childElementCount)return
 sprite(model,'SFrame',190,160,220,0)
 sprite(model,'SFront',190,209,172,30)
 for(let i=0;i<5;i++){
  const face='SCargo'+(i<3?'A':'B')+(i===4?'Top':'')
  const box=sprite(model,face,190,209-i*21.5,112,i+1)
  box.className='crate'
  box.style.setProperty('--delay',i*.14+'s')
 }
}
function open(n,update=true,manualWorkshop=false){
 page=Math.max(0,Math.min(n,slides.length-1))
 if(update)history.replaceState(null,'','#'+(page+1))
 document.querySelectorAll('#factoryFloor .pin').forEach(el=>el.remove())
 closeWorkshop()
 const slide=slides[page]
 // Unity scenario numbers are stable even when presentation pages move.
 bridge.select(Number(slide.dataset.unity||0),slide.id==='sortedArray'?savedRecipe:'')
 // Preserve the original demo styles independently of the PDF and comparison pages.
 layout=slide.id==='recap'?8:slide.id==='sortedArray'?7:slide.id==='sortingWorkshop'?6:
  slide.classList.contains('terminal')?-1:slide.dataset.unity?Number(slide.dataset.unity)-1:page===0?0:-1
 main.className=layout<0?'':'n'+layout
 main.classList.toggle('shelf-view',slide.classList.contains('array-shelf'))
 main.classList.toggle('terminal-view',slide.classList.contains('terminal'))
 slides.forEach((s,i)=>s.hidden=i!==page)
 $('#back').disabled=!page;$('#next').disabled=page===lastPage
 $('#page').textContent=('0'+(page+1)).slice(-2)
 motions.clear();last=0;t=0;root.querySelectorAll('article').forEach(a=>a.remove())
 views=([[0],[0],[0,1],[3],[4],[2],[],[2],[0,1,3,4,2]][layout]||[]).map(i=>build(i,layout===8))
 if(slide.classList.contains('contents')){
  const rack=one(slide,'.color-rack')
  if(!rack.childElementCount)colorRack(rack)
 }
 if(slide.id==='sortComparison')views=[compareSorts()]
 if(slide.id==='sortingWorkshop')views=[workshopLesson(manualWorkshop)]
 if(slide.classList.contains('terminal'))views=[terminalOverview()]
 if(slide.classList.contains('ai-search'))drawExampleStack()
 rate=[.87,.87,.9,.66,.84,.89,.89,.89,.9][layout]??1
 feedback()
}
function tick(now){
 if(last&&!document.hidden&&(!bridge.active||bridge.frame)){
  t+=Math.min(.1,(now-last)/1000)*rate
  if(!bridge.active)views.forEach(f=>f())
  animate();feedback()
 }
 last=now;requestAnimationFrame(tick)
}
function fit(){main.style.setProperty('--z',Math.min(innerWidth/1600,innerHeight/900))}
$('#back').onclick=()=>open(page-1);$('#next').onclick=()=>open(page+1)
document.addEventListener('pointerup',e=>{if(e.target.closest('button'))e.target.closest('button').blur()})
document.addEventListener('keydown',e=>{
 if(e.altKey||e.metaKey||e.ctrlKey)return
 const key=e.key.toLowerCase()
 if(key==='arrowright'||key==='pagedown'){if(page<lastPage)open(page+1)}
 else if(key==='arrowleft'||key==='pageup'){if(page>0)open(page-1)}
 else if(key==='home')open(0)
 else if(key==='end')open(lastPage)
 else if(/^[1-9]$/.test(key))open(+key-1)
 else return
 e.preventDefault()
})
let startX,startY
document.ontouchstart=e=>{startX=e.touches[0].clientX;startY=e.touches[0].clientY}
document.ontouchend=e=>{const p=e.changedTouches[0],dx=p.clientX-startX;if(Math.abs(dx)>55&&Math.abs(dx)>Math.abs(p.clientY-startY)*2)open(page-Math.sign(dx))}
window.onresize=fit;fit()
const initial=()=>open(Number(location.hash.slice(1)||1)-1||0,false)
window.onhashchange=initial;initial();requestAnimationFrame(tick);bootRails()
