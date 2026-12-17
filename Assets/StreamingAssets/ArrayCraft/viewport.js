export function sceneCenterOffset(bounds,center) {
  const valid=bounds.filter(rect=>Number.isFinite(rect.left) && Number.isFinite(rect.right));
  return valid.length ? center-(Math.min(...valid.map(rect=>rect.left))+Math.max(...valid.map(rect=>rect.right)))/2 : 0;
}
export function worldPoint(view,x,y) { return {x:(x-view.x)/view.scale,y:(y-view.y)/view.scale}; }
export function zoomAt(view,x,y,scale) {
  const point = worldPoint(view,x,y);
  const next = Math.max(.35,Math.min(2.5,scale));
  return {x:x-point.x*next,y:y-point.y*next,scale:next};
}
export function createViewport(main) {
  let view = {x:0,y:0,scale:1},pan = null,onBackgroundClick = () => {};
  let sceneOffset=0,cameraAnimation=null;
  const world = document.createElement('div');
  world.className = 'craft-world';
  document.body.append(world);
  world.append(main);
  const controls = document.createElement('nav');
  controls.className = 'viewport-controls';
  controls.setAttribute('aria-label','화면 확대 축소');
  controls.innerHTML = '<button data-view="out" aria-label="축소">−</button><button data-view="reset" aria-label="화면 위치와 배율 초기화">100%</button><button data-view="in" aria-label="확대">+</button>';
  document.body.append(controls);
  function effectiveView() {
    if (cameraAnimation?.playState==='running') {
      const matrix=new DOMMatrixReadOnly(getComputedStyle(world).transform);
      return {x:matrix.e,y:matrix.f,scale:matrix.a};
    }
    return {...view,x:view.x+sceneOffset*view.scale};
  }
  function zoomView(x,y,scale) {
    cameraAnimation?.finish();
    const next=zoomAt(effectiveView(),x,y,scale);
    return {...next,x:next.x-sceneOffset*next.scale};
  }
  function apply() {
    world.style.transform = `translate(${view.x+sceneOffset*view.scale}px,${view.y}px) scale(${view.scale})`;
    controls.querySelector('[data-view="reset"]').textContent = `${Math.round(view.scale*100)}%`;
  }
  const fixedUi = target => target.closest('.sorting-completion,.warehouse-confirm,.history-toolbar,.version-nav,.recording-dock,.tool-space-toggle,.recording-run-panel,.recording-live-panel,.section-delete-modal,.viewport-controls');
  const background = target => !target.closest('.array li,.section-border-hit,.section-handle,.section-position-controls,.section-space-actions,.split-choices,.section-extrema,.section-delete,.empty-space,.swap-comparison');
  document.addEventListener('pointerdown',event => {
    if (!event.isPrimary || fixedUi(event.target) || (event.button !== 0 && event.button !== 1)) return;
    if (event.button === 0 && !background(event.target)) return;
    cameraAnimation?.finish();
    pan = {id:event.pointerId,x:event.clientX,y:event.clientY,startX:view.x,startY:view.y,moved:false};
    document.documentElement.setPointerCapture(event.pointerId);
    document.body.classList.add('is-panning');
    event.preventDefault();
    event.stopImmediatePropagation();
  },{capture:true});
  document.addEventListener('pointermove',event => {
    if (!pan || event.pointerId !== pan.id) return;
    const dx = event.clientX-pan.x,dy = event.clientY-pan.y;
    if (Math.hypot(dx,dy)>4) pan.moved = true;
    if (pan.moved) {view={...view,x:pan.startX+dx,y:pan.startY+dy};apply();}
    event.preventDefault();event.stopImmediatePropagation();
  },{capture:true});
  function finish(event,canceled = false) {
    if (!pan || event.pointerId !== pan.id) return;
    const click = !pan.moved && !canceled;
    pan = null;
    document.body.classList.remove('is-panning');
    if (document.documentElement.hasPointerCapture(event.pointerId)) document.documentElement.releasePointerCapture(event.pointerId);
    event.stopImmediatePropagation();
    if (click) onBackgroundClick();
  }
  document.addEventListener('pointerup',event=>finish(event),{capture:true});
  document.addEventListener('pointercancel',event=>finish(event,true),{capture:true});
  document.addEventListener('wheel',event => {
    if (fixedUi(event.target) && !event.target.closest('.tool-space-inline,.tool-space-toggle')) return;
    event.preventDefault();
    const delta = event.deltaY*(event.deltaMode === 1 ? 16 : event.deltaMode === 2 ? innerHeight : 1);
    view=zoomView(event.clientX,event.clientY,view.scale*Math.exp(-delta*.0015));
    apply();
  },{passive:false});
  controls.addEventListener('click',event => {
    const action=event.target.closest('[data-view]')?.dataset.view;
    if (!action) return;
    cameraAnimation?.finish();
    view=action==='reset' ? {x:0,y:0,scale:1} : zoomView(innerWidth/2,innerHeight/2,view.scale*(action==='in'?1.15:1/1.15));
    apply();
  });
  apply();
  return {
    world,
    point:(x,y)=>worldPoint(effectiveView(),x,y),
    eventPoint:event=>worldPoint(effectiveView(),event.clientX,event.clientY),
    rect(element) {
      const rect=element.getBoundingClientRect(),current=effectiveView(),point=worldPoint(current,rect.left,rect.top);
      return {left:point.x,top:point.y,right:point.x+rect.width/current.scale,bottom:point.y+rect.height/current.scale,width:rect.width/current.scale,height:rect.height/current.scale};
    },
    centerScene(bounds) {
      const offset=sceneCenterOffset(bounds,innerWidth/2);
      if (Math.abs(offset-sceneOffset)<.1) return null;
      const from=getComputedStyle(world).transform;
      cameraAnimation?.cancel();sceneOffset=offset;apply();
      if (matchMedia('(prefers-reduced-motion: reduce)').matches) return null;
      const animation=world.animate([{transform:from},{transform:world.style.transform}],{duration:180,easing:'cubic-bezier(.22,.7,.25,1)'});
      cameraAnimation=animation;
      animation.finished.catch(()=>{}).finally(()=>{if(cameraAnimation===animation)cameraAnimation=null;});
      return animation;
    },
    setBackgroundClick(callback) {onBackgroundClick=callback;}
  };
}
