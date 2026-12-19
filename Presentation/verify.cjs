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
  await p.goto('file://'+path.resolve(src)+'#8')
  await p.waitForFunction(()=>window.MosaicSlides?.ready||!document.querySelector('#fallback').hidden,null,{timeout:65000})
  console.log('loader',await p.evaluate(()=>[!!window.MosaicSlides?.ready,document.querySelector('#fallback').hidden]))
  if(smoke)return
  const wait=seconds=>p.waitForFunction(n=>window.MosaicSlides?.frame?.now>=n,seconds,{timeout:30000})
  const shot=n=>p.screenshot({path:'rail'+n+'.png'})
  for(const n of (process.argv.includes("--array")?[6]:[2,3,4,5,6])){
   await p.evaluate(number=>location.hash='#'+number,n+6)
   await p.waitForFunction(number=>Number(document.querySelector('#page').textContent)===number,n+6)
   await wait(n===4?2.4:n===6?0:6.6)
   await shot(n)
   console.log('slide',n,await p.evaluate(()=>[window.MosaicSlides.frame?.first?.map(o=>o.k),document.querySelector('article header').innerText]))
   if(n===3){await wait(8.8);await shot('pair');assert.match(await p.locator('#sr').innerText(),/Orange/);assert.match(await p.locator('#qr').innerText(),/Blue/)}
   if(n===4){await p.click('.mini button:first-child');await wait(4.4);await shot('div');assert.equal(await p.evaluate(()=>window.MosaicSlides.frame.divisor),1)}
   if(n===5){await wait(9.25);await shot('heap')}
   if(n===6){
    await p.waitForTimeout(3200)
    assert.equal(await p.locator('iframe').count(),0)
    assert.equal(await p.locator('article .op').innerText(),'미설정')
    await p.getByRole('button',{name:'정렬 크래프팅',exact:true}).click()
    await p.waitForSelector('iframe')
    assert.equal(await p.locator('#takeOver').innerText(),'직접 해보기')
    await p.waitForTimeout(4000);await shot('craft')
    await p.waitForFunction(()=>document.querySelector('#takeOver').textContent==='다시 만들기',null,{timeout:45000})
    assert.equal(await p.locator('#page').innerText(),'13')
    await shot('saved')
    await p.keyboard.press('ArrowRight')
    assert.equal(await p.locator('#page').innerText(),'14')
    assert.equal(await p.evaluate(()=>window.MosaicSlides.recipe),'A007f017e027c')
    assert.equal(await p.locator('#sequence, #craftCaption, nav, aside').count(),0)
    await p.evaluate(()=>{
     const states=window.shelfStates=[]
     const api=window.MosaicSlides,receive=api.receive.bind(api)
     api.receive=f=>{
      receive(f)
      const ids=f.first?.map(b=>b.k).join('')
      if(ids?.length===6&&ids!==states.at(-1))states.push(ids)
     }
    })
    await p.waitForFunction(()=>window.MosaicSlides.frame?.complete,null,{timeout:47000})
    await shot('sorted')
    assert.deepEqual(await p.evaluate(()=>window.MosaicSlides.frame.first.map(b=>b.k)),[0,0,0,1,1,1])
    const states=await p.evaluate(()=>window.shelfStates)
    console.log('Shelf',states)
    assert.deepEqual(states,['111000','011100','001110','000111'])
    await p.waitForTimeout(4900)
    assert.equal(await p.locator('#page').innerText(),'14')
    assert.equal(await p.locator('article .run strong').innerText(),'정렬 완료')
    await p.evaluate(()=>location.hash='#12');await p.waitForSelector('#emptyArray:visible');await p.click('article .stage');await p.waitForSelector('iframe')
    await p.frameLocator('iframe').locator('#return').click()
    await p.waitForSelector('article .stage')
    assert.equal(await p.locator('#page').innerText(),'12')
    await p.evaluate(()=>location.hash='#15')
    await p.waitForSelector('#sortShelves figure')
    assert.equal(await p.locator('#sortShelves figure').count(),5)
    assert.equal(await p.locator('#sortShelves [data-kind="5"]').count(),5)
    await p.waitForTimeout(3500)
    await shot('five')
    await p.waitForFunction(()=>document.querySelectorAll('#sortShelves b.complete').length===5,null,{timeout:30000})
    const orders=await p.locator('#sortShelves figure').evaluateAll(lanes=>lanes.map(lane=>
      Array.from(lane.querySelectorAll('[data-kind]')).sort((a,b)=>parseFloat(a.style.left)-parseFloat(b.style.left)).map(box=>box.dataset.kind).join('')))
    assert.deepEqual(orders,Array(5).fill('012345'))
    await p.keyboard.press('ArrowRight')
    assert.equal(await p.locator('article').count(),5)
    await shot('recap')
    await p.keyboard.press('End')
    assert.equal(await p.locator('#page').innerText(),'24')
    assert.equal(await p.locator('.closing h2').textContent(),'Thank you.')
    await p.keyboard.press('ArrowLeft')
    assert.equal(await p.locator('#page').innerText(),'23')
    await p.keyboard.press('ArrowLeft')
    assert.equal(await p.locator('.ai-search:visible').count(),1)
    await p.keyboard.press('ArrowLeft')
    await p.waitForFunction(()=>window.MosaicSlides.frame?.pins?.length===28,null,{timeout:45000})
    await shot('overview')
   }
  }
  assert.deepEqual(errors,[])
  console.log('PASS')
 }finally{await browser.close()}
})().catch(e=>{console.error(String(e).slice(0,280));process.exitCode=1})
