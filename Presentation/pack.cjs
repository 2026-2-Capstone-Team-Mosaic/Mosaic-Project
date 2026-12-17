// Usage: node pack.cjs path/to/WebGL/Build input.html output.html
const fs=require('node:fs'),path=require('node:path'),z=require('node:zlib')
const [dir,src,dest]=process.argv.slice(2)
const pkg={}
for (const [key,ext] of Object.entries({loader:'.loader.js',framework:'.framework.js',wasm:'.wasm',data:'.data'})){
 const name=fs.readdirSync(dir).find(n=>n.endsWith(ext+'.unityweb')||n.endsWith(ext))
 if(!name)throw Error('Missing '+ext)
 let raw=fs.readFileSync(path.join(dir,name))
 if(name.endsWith('.unityweb'))raw=raw[0]===31?z.gunzipSync(raw):z.brotliDecompressSync(raw)
 if(key==='framework'&&!raw.includes('MosaicSlides'))throw Error('Use the presentation build, not the normal game')
 pkg[key]=z.gzipSync(raw,{level:6}).toString('base64')
}
const input=fs.readFileSync(src,'utf8')
if(!input.includes('/*LIVE_ASSETS*/'))throw Error('Missing deck placeholder')
fs.writeFileSync(dest+'.tmp',input.replace('/*LIVE_ASSETS*/',()=>('window.unityPackage='+JSON.stringify(pkg)+';')))
fs.renameSync(dest+'.tmp',dest)
