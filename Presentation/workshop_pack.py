from pathlib import Path
import re,json
def craft_bundle():
    root=Path('../Assets/StreamingAssets/ArrayCraft')
    # Keep the game workshop in its own document. Bundle its ES modules for offline use.
    modules={}
    def link(name):
        if name in modules: return
        code=(root/name).read_text()
        def sub(m):
            link(m[2])
            return 'const '+m[1]+'=modules['+json.dumps(m[2])+'];'
        code=re.sub(r"""import (\{[^}]+\}) from '\./([\w.-]+)(?:\?v=\d+)?';""",sub,code)
        exports=re.findall(r'export (?:const|function|class) (\w+)',code)
        code=re.sub(r'export (?=(?:function|const|class) )','',code)
        # The presenter pointer has no hardware capture. Preserve real pointer handling.
        code=code.replace('main.setPointerCapture(event.pointerId);','if(event.isTrusted)main.setPointerCapture(event.pointerId);')
        code=code.replace("parent.postMessage({type:'mosaic.array.apply',recipe:pending},location.origin);","window.sendToArray(pending);").replace("parent.postMessage({type:'mosaic.array.ready'},location.origin);","window.isReady=true;")
        code=code.replace("const fixedUi = target => target.closest('","const fixedUi = target => target.closest('#return,")
        modules[name]='modules['+json.dumps(name)+']=(()=>{\n'+code+'\nreturn {'+','.join(exports)+'}})();'
    link('selection.js')
    code="'use strict';const modules={};\n"+'\n'.join(modules.values())
    html=(root/'index.html').read_text()
    html=re.sub(r'<link rel="stylesheet".*?>',lambda _:'<style>'+(root/'style.css').read_text()+Path('workshop.css').read_text()+'</style>',html)
    html=re.sub(r'<script type="module".*?</script>',lambda _:'<button id="return">창고로 돌아가기 ×</button><script>'+code+'</script>',html)
    return 'const craftHTML='+json.dumps(html,ensure_ascii=False).replace('<','\\u003c')+';\n'
