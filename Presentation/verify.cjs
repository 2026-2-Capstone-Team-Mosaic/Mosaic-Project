const {chromium}=require('playwright-core'),assert=require('node:assert/strict'),path=require('node:path')
;(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true})
 try{
  const p=await browser.newPage({viewport:{width:1280,height:720}})
  p.setDefaultTimeout(5000)
  const errors=[]
  p.on('pageerror',e=>errors.push(e.message.slice(0,175)))
  p.on('console',e=>{if(e.type()==='error'||/Exception|missing|failed|abort/i.test(e.text())){console.log(e.text().slice(0,145));if(/Exception|abort/.test(e.text()))errors.push(e.text().slice(0,130))}})
  p.on('dialog',async d=>{console.log(d.message().slice(0,180));await d.accept()})
  const smoke=process.argv.includes('--loader')
  const src=process.argv[2]||'../MOSAIC.html'
  await p.goto('file://'+path.resolve(src)+'#2')
  await p.waitForFunction(()=>window.MosaicSlides?.ready||!document.querySelector('#fallback').hidden,null,{timeout:65000})
  console.log('loader',await p.evaluate(()=>[!!window.MosaicSlides?.ready,document.querySelector('#fallback').hidden]))
  if(smoke)return
  const wait=seconds=>p.waitForFunction(n=>window.MosaicSlides?.frame?.now>=n,seconds,{timeout:30000})
  const shot=n=>p.screenshot({path:'rail'+n+'.png'})
  for(const n of [2,3,4,5,6]){
   await p.keyboard.press(String(n))
   await wait(n===4?2.4:n===6?0:6.6)
   await shot(n)
   console.log('slide',n,await p.evaluate(()=>[window.MosaicSlides.frame?.first?.map(o=>o.k),document.querySelector('article header').innerText]))
   if(n===2){
    await p.keyboard.press('Space');await p.waitForTimeout(220)
    const now=()=>p.evaluate(()=>window.MosaicSlides.frame.now)
    const a=await now();await p.waitForTimeout(540);assert.equal(a,await now())
    await p.keyboard.press('Space')
   }
   if(n===3){await wait(8.8);await shot('pair');assert.match(await p.locator('#sr').innerText(),/Orange/);assert.match(await p.locator('#qr').innerText(),/Blue/)}
   if(n===4){await p.click('.mini button:first-child');await wait(4.4);await shot('div');assert.equal(await p.evaluate(()=>window.MosaicSlides.frame.divisor),1)}
   if(n===5){await wait(9.25);await shot('heap')}
   if(n===6){
    await p.evaluate(()=>{
     const states=window.shelfStates=[]
     const observer=new MutationObserver(()=>{
      const ids=[...document.querySelectorAll('#sequence strong')].map(s=>s.textContent).join('')
      if(ids.length===6&&ids!==states.at(-1))states.push(ids)
     })
     observer.observe(document.querySelector('#sequence'),{childList:true})
    })
    await p.waitForSelector('iframe',{timeout:7000})
    await p.waitForTimeout(4000);await shot('craft')
    await p.waitForFunction(()=>window.MosaicSlides.frame?.complete,null,{timeout:47000})
    await shot('sorted')
    assert.deepEqual(await p.evaluate(()=>window.MosaicSlides.frame.first.map(b=>b.k)),[0,0,0,1,1,1])
    const states=await p.evaluate(()=>window.shelfStates)
    console.log('Shelf',states)
    assert.deepEqual(states,['111000','011100','001110','000111'])
    await p.keyboard.press('r');await p.click('article .stage');await p.waitForSelector('iframe')
    await p.frameLocator('iframe').locator('#return').click()
    await p.waitForSelector('article .stage')
   }
  }
  assert.deepEqual(errors,[])
  console.log('PASS')
 }finally{await browser.close()}
})().catch(e=>{console.error(String(e).slice(0,280));process.exitCode=1})
