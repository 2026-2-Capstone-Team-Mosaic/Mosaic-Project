// Run in a temporary output folder with playwright-core and a local Chrome installation.
// node verify-terminal.cjs path/to/MOSAIC.html
const {chromium}=require('playwright-core')
const assert=require('node:assert/strict')
const {pathToFileURL}=require('node:url')

async function check(){
 const browser=await chromium.launch({channel:'chrome',headless:true})
 try{
  const p=await browser.newPage({viewport:{width:1280,height:720}})
  const errors=[]
  p.on('pageerror',e=>errors.push(e.message.slice(0,200)))
  p.on('console',e=>{if(/Exception|abort|Presentation WebGL/i.test(e.text()))errors.push(e.text().slice(0,200))})
  p.on('dialog',async d=>{errors.push(d.message().slice(0,200));await d.accept()})
  p.setDefaultTimeout(10000)
  const shot=name=>p.screenshot({path:'terminal-'+name+'.png'})
  const wait=async fn=>{
   await p.waitForFunction(fn,null,{timeout:110000})
   assert.deepEqual(errors,[])
  }
  await p.goto(pathToFileURL(process.argv[2]).href+'#21')
  await wait(()=>window.MosaicSlides?.frame?.pins?.length===28||!document.querySelector('#fallback').hidden)
  const overview=[31.5,17.5,18.8,48,0,-1,0]
  const pose=()=>p.evaluate(()=>window.MosaicSlides.pose)
  assert.deepEqual(await pose(),overview)
  assert.equal(await p.locator('.pin').count(),28)
  await shot('overview')
  const before=await p.evaluate(()=>window.MosaicSlides.frame.shipped)
  await p.waitForFunction(n=>window.MosaicSlides.frame.shipped>n&&window.MosaicSlides.frame.elapsed>=10,before,{timeout:60000})
  assert.deepEqual(await pose(),overview)
  assert.equal(await p.locator('article').count(),0)
  assert.equal(await p.evaluate(()=>window.MosaicSlides.frame.robots.length),12)
  for(let i=0;i<4;i++){
   await p.locator('.pin').nth(i).click()
   await p.waitForFunction(i=>window.MosaicSlides.frame.focus===i,i)
   await p.waitForSelector('article:not([hidden])')
   const expected=overview.slice()
   expected[5]=i
   assert.deepEqual(await pose(),expected)
   if(i===0)await shot('warehouse')
   if(i%2)await p.locator('.pin').nth(i).click()
   else await p.click('article header button')
   await wait(()=>window.MosaicSlides.frame.focus===-1)
  }
  assert.deepEqual(await pose(),overview)
  await p.keyboard.press('ArrowLeft')
  assert.equal(await p.locator('.pin').count(),0)
  await p.keyboard.press('8')
  await wait(()=>window.MosaicSlides?.frame?.first?.length>=1)
  await shot('reset')
  await p.keyboard.press('End')
  assert.equal(await p.locator('#page').innerText(),'24')
  assert.equal(await p.locator('.closing h2').textContent(),'Thank you.')
  await p.keyboard.press('ArrowLeft')
  assert.equal(await p.locator('#page').innerText(),'23')
  await p.keyboard.press('ArrowLeft')
  assert.equal(await p.locator('.ai-search:visible').count(),1)
  await p.keyboard.press('ArrowLeft')
  await wait(()=>window.MosaicSlides.frame?.pins?.length===28)
  assert.equal(await p.locator('.pin').count(),28)
  assert.deepEqual(errors,[])
  console.log('PASS')
 }finally{await browser.close()}
}
check().catch(e=>{console.error(String(e).slice(0,800));process.exitCode=1})
