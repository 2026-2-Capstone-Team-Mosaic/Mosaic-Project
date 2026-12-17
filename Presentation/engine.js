const $=s=>document.querySelector(s),main=$('main'),slides=[...document.querySelectorAll('.slide')],nav=$('nav')
let page=0,hideTimer
const notes=[
'I designed the warehouse UI to answer a question. Once a box disappears from the conveyor, how can a player tell which box will come out next?',
'Watch the top of the stack. When a box arrives, the panel shows PUSH and the count goes up. When the top box leaves on the outgoing conveyor, the panel shows POP and the count drops. The button at the bottom lists the boxes in the order they will leave.',
'Let’s pause when the fourth box arrives. Which color do you expect to leave first on each side? The stack releases the last orange box. The queue releases the first blue one. The boxes arrived in exactly the same order.',
'Blue has ID zero and orange has ID one. With a divisor of three, blue goes to exit zero and orange goes to exit one. Now I’ll change the divisor to one. Both IDs leave a remainder of zero, so both boxes take the same exit.',
'Look at the numbers under the boxes. The box with the least time left moves to the root, even when it arrives last. When it leaves, the next box to expire takes its place.',
'Clicking the empty array opens the sorting workshop. I select the six numbers, swap the smallest value into the first position, then lock that position and repeat. When I apply my steps, the warehouse uses them to sort incoming boxes by item ID.',
'Imagine replacing a stack with a queue on a line you built. Before the next pickup, which box would you expect to leave? We designed the UI so players can test that prediction and see how the data structure changes the outcome.'
]
function line(el,html){if(el._html!==html){el.innerHTML=html;el._html=html}}
const cls=k=>k?'orange':'blue',color=k=>k?'Orange':'Blue',item=(k,word)=>'<strong class="'+cls(k)+'">'+word+'</strong>'
function changed(p,q,mode,frame,step){
 if(mode==='detail'){
  const {k,adding,order}=frame
  line($('#receipt'),'<img alt="" src="'+assets[cargo(k)]+'">'+item(k,color(k)+' '+(adding?'box arrives':'box leaves'))+'<small>'+order.length+' in storage</small>')
 }
 if(mode==='pair'&&page===2){
  if(bridge.active){
   if(frame.adding||step===4)line($(q?'#qr':'#sr'),item(frame.k,color(frame.k))+(frame.adding?' arrives':' leaves first'))
   return
  }
  const take=traces[q?'pairqueue':'pairstack'][4].k
  line($(q?'#qr':'#sr'),step<4?item(frame.k,color(frame.k)+' arrives')+'　'+(step+1)+' / 4':item(take,color(take))+' leaves first')
 }
}
function feedback(){
 if(page===3){
  if(bridge.active){
   const x=bridge.frame
   if(!x||x.k<0)return line($('#route'),'Waiting for a box')
   if(x.progress<0&&x.output!==x.k%x.divisor)return line($('#route'),'Waiting for a box')
   return line($('#route'),'<img alt="" src="'+assets[cargo(x.k)]+'">'+item(x.k,x.k)+' % '+x.divisor+' = '+x.output+'<small>'+['Left exit','Straight ahead','Right exit'][x.output]+'</small>')
  }
  const el=one(root,'.formula strong'),d=+one(root,'.mini [aria-pressed=true]').textContent,k=+el.firstElementChild.textContent,port=traces.hash[d-1][k]
  line($('#route'),'<img alt="" src="'+assets[cargo(k)]+'">'+item(k,k)+' % '+d+' = '+port+'<small>'+['Left exit','Straight ahead','Right exit'][port]+'</small>')
 }
 if(page===4){
  if(bridge.active)return
  const stage=one(root,'.op').textContent
  line($('#heapstate'),({'최소 힙':'Check the root','입고':'A new box arrives','SIFT UP':'Swap with the parent','출고':'Remove the root','루트 교체':'Move the last box to the root','SIFT DOWN':'Swap with a child'})[stage]||stage)
 }
}
function build(i,all=false){
 const p=document.createElement('article')
 p.setAttribute('aria-label',['스택 창고','큐 창고','배열 창고','해시 분류기','힙 창고'][i])
 if(i===4)p.className='heap'
 if(page===0||page===2)p.className='plain'
 if(all)p.style.left=(80+[0,1,4,2,3][i]*292)+'px'
 root.append(p)
 if(i===2&&!all)return arrayLesson(p)
 if(i<2)return storeView(p,i===1,page===0?'intro':page===1?'detail':'pair')
 return [arrayView,hashView,heapView][i-2](p)
}
function open(n,update=true){
 page=Math.max(0,Math.min(n,slides.length-1))
 if(update)history.replaceState(null,'','#'+(page+1))
 closeWorkshop()
 bridge.select(page+1)
 main.className='n'+page
 slides.forEach((s,i)=>s.hidden=i!==page)
 $('#back').disabled=!page;$('#next').disabled=page===6
 $('#page').textContent=('0'+(page+1)).slice(-2)
 $('aside').hidden=true;$('aside p').textContent=notes[page]
 motions.clear();last=0;t=0;root.querySelectorAll('article').forEach(a=>a.remove())
 views=[[0],[0],[0,1],[3],[4],[2],[0,1,3,4,2]][page].map(i=>build(i,page===6))
 rate=[.87,.87,.9,.66,.84,.89,.9][page]
 feedback();run(true)
}
function run(b){playing=b;bridge.send();$('#play').textContent=b?'일시 정지':'재생';last=0}
function tick(now){
 if(last&&playing&&!document.hidden&&(!bridge.active||bridge.frame)){
  t+=Math.min(.1,(now-last)/1000)*rate
  if(!bridge.active||page===5&&bridge.frame)views.forEach(f=>f())
  animate();feedback()
 }
 last=now;requestAnimationFrame(tick)
}
function fit(){main.style.setProperty('--z',Math.min(innerWidth/1600,innerHeight/900))}
function hint(){clearTimeout(hideTimer);nav.classList.add('active');hideTimer=setTimeout(()=>nav.classList.remove('active'),2300)}
function toggleNotes(){const a=$('aside');if(a.hidden){a.wasPlaying=playing;run(false)}else run(a.wasPlaying);a.hidden=!a.hidden}
$('#back').onclick=()=>open(page-1);$('#next').onclick=()=>open(page+1)
$('#script').onclick=$('aside button').onclick=toggleNotes
$('#again').onclick=()=>open(page)
$('#play').onclick=()=>run(!playing)
$('#full').onclick=async()=>{try{if(document.fullscreenElement)await document.exitFullscreen();else await document.documentElement.requestFullscreen()}catch{}}
document.onfullscreenchange=()=>$('#full').textContent=document.fullscreenElement?'전체 화면 종료':'전체 화면'
document.addEventListener('pointermove',hint)
document.addEventListener('pointerdown',hint)
document.addEventListener('pointerup',e=>{if(e.target.closest('button'))e.target.closest('button').blur()})
document.addEventListener('keydown',e=>{
 if(e.altKey||e.metaKey||e.ctrlKey)return
 if(e.key===' '&&e.target.closest('button'))return
 const key=e.key.toLowerCase()
 if(key==='n'||key==='escape'&&!$('aside').hidden)toggleNotes()
 else if(key==='arrowright'||key==='pagedown')open(Math.min(page+1,6))
 else if(key==='arrowleft'||key==='pageup')open(Math.max(0,page-1))
 else if(key==='home')open(0)
 else if(key==='end')open(6)
 else if(key==='f')$('#full').click()
 else if(key==='r')open(page)
 else if(key===' '){run(!playing);hint()}
 else if(/^[1-7]$/.test(key))open(+key-1)
 else return
 e.preventDefault()
})
let startX,startY
document.ontouchstart=e=>{startX=e.touches[0].clientX;startY=e.touches[0].clientY}
document.ontouchend=e=>{const p=e.changedTouches[0],dx=p.clientX-startX;if(Math.abs(dx)>55&&Math.abs(dx)>Math.abs(p.clientY-startY)*2)open(page-Math.sign(dx))}
window.onresize=fit;fit()
const initial=()=>open(Number(location.hash.slice(1)||1)-1||0,false)
window.onhashchange=initial;initial();requestAnimationFrame(tick);bootRails()
