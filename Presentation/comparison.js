function colorRack(rack){
 sprite(rack,'ARear',190,160,360,0)
 sprite(rack,'AFront',190,160,360,1)
 return ['Red','Orange','Yellow','Green','Blue','Purple'].map((color,k)=>{
  const el=sprite(rack,k>=4?'SCargoATop':'SCargoBTop',190+(k-2.5)*47,167-(k-2.5)*19,77,4)
  el.alt=color+' box'
  el.dataset.kind=k
  return el
 })
}

// Game steps and shelf coordinates sampled from ArraySortProgram and ArrayMotion.Pose.
// All five shelves share one clock. No reordering happens in the browser.
function compareSorts(){
 const host=$('#sortShelves')
 host.replaceChildren()
 const text={
  Bubble:'Swap neighbors that are out of order.',
  Selection:'Move the smallest remaining item to the front.',
  Insertion:'Slide each item into its place in the sorted group.',
  Merge:'Split the array, then merge sorted groups.',
  Quick:'Choose a pivot and move smaller items to its left.'
 }
 const actions={Compare:'비교 중',Exchange:'교환 중',Minimum:'최솟값 탐색',Insert:'삽입 중',Split:'구간 분할',Merge:'병합 중',Pivot:'피벗 선택'}
 const lanes=Object.entries(sortTraces).map(([name,trace])=>{
  const lane=document.createElement('figure')
  lane.innerHTML='<h3>'+name+' sort</h3><div class="color-rack"></div><b lang="ko"></b><figcaption>'+text[name]+'</figcaption>'
  host.append(lane)
  const rack=one(lane,'.color-rack'),status=one(lane,'b')
  const boxes=colorRack(rack)
  const duration=trace.steps.reduce((n,s)=>n+s.seconds,0)
  return {duration,render(time){
   let step=null,dt=time
   if(time>=0)for(const s of trace.steps){
    if(dt<s.seconds){step=s;break}
    dt-=s.seconds
   }
   const order=step?step.order:time<0?trace.steps[0].order:trace.result
   const poses=step?.frames[Math.floor(dt/step.seconds*(step.frames.length-1))]
   const label=step?actions[step.op]:time<0?'정렬 대기':'정렬 완료'
   if(status.textContent!==label){
    status.textContent=label
    status.classList.toggle('complete',time>=duration)
   }
   order.forEach((k,i)=>{
    const [x,y,z,active,marker]=poses?.[i]||[180+(i-2.5)*47,123-(i-2.5)*19,0,0,0]
    const el=boxes[k]
    place(el,x+10,y+44,77,4+z*3)
    el.style.opacity=step&&!active&&!marker?.65:1
    el.classList.toggle('mark',!!marker)
   })
  }}
 })
 const cycle=Math.max(...lanes.map(l=>l.duration))+3
 function draw(){
  const time=(t*.72)%cycle-.9
  lanes.forEach(l=>l.render(time))
 }
 draw()
 return draw
}
