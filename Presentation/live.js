// Only the presentation build exports this bridge. One WebGL player survives navigation.
const screenBox=document.getElementById('rails'),canvas=screenBox.querySelector('canvas'),loading=screenBox.querySelector('span')
const bridge={
 revision:0, slide:0, divisor:3, recipe:'', frame:null, command:'', ready:false,
 get active(){return this.enabled && ((this.slide>=2 && this.slide<=6)||this.slide===12)},
 enabled:!!window.unityPackage,
 send(){
  this.command=[this.revision,this.slide,+(!document.hidden),this.divisor,this.recipe].join('|')
 },
 select(slide,recipe=''){
  if(slide!==this.slide||!recipe)this.divisor=3
  screenBox.onclick=null;screenBox.classList.remove('openable')
  // Unity scenario 12 always frames the entire map. Only the warehouse selection changes.
  this.pose=[31.5,17.5,18.8,48,0,-1,0]
  this.slide=slide;this.recipe=recipe;this.revision++;this.frame=null
  document.body.classList.toggle('live',this.active)
  screenBox.classList.remove('synced')
  if(this.ready)loading.textContent=slide===12?'Preparing the logistics center…':'Starting line…'
  this.send()
 },
 receive(state){
  if(!this.active||state.revision!==this.revision)return
  this.frame=state
  screenBox.classList.add('synced')
  if(!document.hidden){views.forEach(f=>f(true));feedback()}
 },
 fail(e){
  console.error('Presentation WebGL',e)
  if(!this.enabled)return
  this.enabled=false;this.send()
  document.getElementById('fallback').hidden=false
  open(page,false)
 }
}
document.addEventListener('visibilitychange',()=>{bridge.send();last=0})
function closeWorkshop(){
 const host=document.getElementById('workshop')
 // Move focus back before discarding the iframe. Otherwise Unity can stay
 // suspended after the workshop's modal takes keyboard focus.
 if(bridge.enabled&&host.firstElementChild&&document.activeElement===host.firstElementChild)
  document.querySelector('main').focus({preventScroll:true})
 host.replaceChildren()
}
async function bootRails(){
 if(!bridge.enabled)return
 window.MosaicSlides=bridge
 try{
  const pkg=window.unityPackage
  const unpack=async(key,type)=>{
   const bytes=Uint8Array.from(atob(pkg[key]),c=>c.charCodeAt(0))
   delete pkg[key]
   const stream=new Blob([bytes]).stream().pipeThrough(new DecompressionStream('gzip'))
   return URL.createObjectURL(new Blob([await new Response(stream).arrayBuffer()],{type}))
  }
  const loader=await unpack('loader','text/javascript')
  await new Promise((ok,fail)=>{
   const script=document.createElement('script')
   script.onload=ok;script.onerror=fail;script.src=loader;document.head.append(script)
  })
  URL.revokeObjectURL(loader)
  const frameworkUrl=await unpack('framework','text/javascript'),codeUrl=await unpack('wasm','application/wasm'),dataUrl=await unpack('data','application/octet-stream')
  const game=await createUnityInstance(canvas,{
    frameworkUrl,codeUrl,dataUrl,streamingAssetsUrl:'StreamingAssets',companyName:'DefaultCompany',productName:'Mosaic Project',productVersion:'0.1.0',
    matchWebGLToCanvasSize:false,cacheControl:()=>'no-store',
    showBanner:(msg,kind)=>{if(kind==='error')bridge.fail(msg);else console.warn(msg)}
  },p=>loading.textContent='Loading Unity  '+Math.round(p*100)+'%')
  bridge.ready=true
  ;[frameworkUrl,dataUrl,codeUrl].forEach(url=>URL.revokeObjectURL(url))
  bridge.send()
  setInterval(()=>{
    if(bridge.enabled && bridge.active && !bridge.frame && !document.hidden){
     const rev=bridge.revision
     setTimeout(()=>{if(bridge.active&&!bridge.frame&&!document.hidden&&rev===bridge.revision)bridge.fail('No response from MainScene')},rev===bridge.revision&&bridge.slide===12?25000:6500)
    }
  },3500)
 }catch(e){bridge.fail(e)}
}
