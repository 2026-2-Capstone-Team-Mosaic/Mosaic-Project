mergeInto(LibraryManager.library, {
  MosaicCraftOpen: function (urlPtr) {
    if (Module['arrayCraft']) return;
    var url = new URL(UTF8ToString(urlPtr), document.baseURI);
    var modal = document.createElement('dialog');
    modal.style.cssText = 'margin:0;border:0;padding:0;width:100vw;height:100vh;max-width:none;max-height:none;background:#11151c;color:white;overflow:hidden';
    var frame = document.createElement('iframe');
    frame.title = '배열 창고 정렬 공방';
    frame.style.cssText = 'border:0;width:100%;height:100%;display:block';
    var close = document.createElement('button');
    close.textContent = '창고로 돌아가기  ×';
    close.style.cssText = 'position:absolute;top:22px;right:20px;color:#f4f6fa;background:#202631;border:1px solid #424f61;border-radius:12px;padding:13px;cursor:pointer;font:15px system-ui';
    var state = Module['arrayCraft'] = {result:null};
    function message(e) {
      if (e.source !== frame.contentWindow || e.origin !== url.origin || !e.data) return;
      if (e.data.type === 'mosaic.array.ready') clearTimeout(timer);
      if (e.data.type === 'mosaic.array.apply' && typeof e.data.recipe === 'string' &&
          /^[AD](?:[0-9a-f]{4}){1,1024}$/.test(e.data.recipe)) finish(e.data.recipe);
    }
    function finish(value) {
      if (state.result !== null) return;
      state.result = value;
      clearTimeout(timer);
      window.removeEventListener('message',message);
      modal.close();
      modal.remove();
      if (Module['canvas']) Module['canvas'].focus();
    }
    state.cancel = function () { finish('cancel'); };
    modal.oncancel = close.onclick = state.cancel;
    frame.onerror = function () { finish('error'); };
    window.addEventListener('message',message);
    var timer = setTimeout(function () { finish('error'); }, 25000);
    frame.src = url.href;
    modal.append(frame,close);
    document.body.appendChild(modal);
    modal.showModal();
    frame.focus();
  },
  MosaicCraftRead: function () {
    var state = Module['arrayCraft'];
    if (!state || state.result === null) return 0;
    var size = lengthBytesUTF8(state.result) + 1;
    var ptr = _malloc(size);
    stringToUTF8(state.result,ptr,size);
    Module['arrayCraft'] = null;
    return ptr;
  },
  MosaicCraftCancel: function () {
    if (Module['arrayCraft']) Module['arrayCraft'].cancel();
    Module['arrayCraft'] = null;
  }
});
