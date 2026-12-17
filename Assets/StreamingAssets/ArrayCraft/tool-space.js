function boxOrder(nodes) {
  return [...nodes].sort((a,b)=>(a.insertOrder ?? 0)-(b.insertOrder ?? 0) || a.x-b.x || a.y-b.y);
}

export function createToolSpace(panel, dock, tools, run, checkpoint, stateKey, activity, requestStop) {
  panel.classList.add('tool-space');
  panel.innerHTML = `
    <header><span>TOOL SPACE</span><button data-close aria-label="닫기">×</button></header>
    <div class="tool-board"><div class="tool-canvas"></div></div>
    <footer><button data-group aria-label="툴 묶음 만들기" title="툴 묶음 만들기"><svg viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="3" width="18" height="18" rx="3"/><path d="M12 8v8m-4-4h8"/></svg></button><button data-play aria-label="실행">▷</button><button data-stop aria-label="실행 중단" hidden>■</button><span role="status"></span></footer>`;
  const board = panel.querySelector('.tool-board');
  const canvas = panel.querySelector('.tool-canvas');
  const arrows=document.createElementNS('http://www.w3.org/2000/svg','svg');
  arrows.setAttribute('class','tool-sequence-arrows');
  arrows.setAttribute('aria-hidden','true');
  const palette = document.createElement('div');
  palette.className = 'tool-palette';
  palette.setAttribute('aria-label','기록한 행동');
  const frame = document.createElement('span');
  frame.className = 'tool-dock-frame';
  frame.setAttribute('aria-hidden','true');
  dock.prepend(frame,palette);
  let renderedTools = [];
  const status = panel.querySelector('[role=status]');
  let nodes = [], nextId = 1, busy = false, stopRequested = false, drag = null, selectedId = null;
  const running = new Map();
  const past = [], future = [];
  const scene = () => structuredClone({nodes,nextId});
  function checkpointCanvas() {
    past.push(scene());
    future.length = 0;
  }
  document.addEventListener('keydown',event => {
    if (panel.hidden || !(event.ctrlKey || event.metaKey) || event.altKey
      || event.target.closest('input,textarea,[contenteditable="true"]')) return;
    const key = event.key.toLowerCase();
    if (key !== 'z' && key !== 'y') return;
    event.preventDefault();
    event.stopImmediatePropagation();
    if (busy) return;
    const redo = key === 'y' || event.shiftKey;
    const source = redo ? future : past, target = redo ? past : future;
    if (!source.length) return;
    target.push(scene());
    const state = source.pop();
    nodes = state.nodes; nextId = state.nextId;
    drag = null;
    paint();
  },{capture:true});
  const point = event => {
    const rect = canvas.getBoundingClientRect();
    return {x:(event.clientX-rect.left)*(canvas.offsetWidth/rect.width),y:(event.clientY-rect.top)*(canvas.offsetHeight/rect.height)};
  };
  const text = tool => {
    const step = tool.steps[0];
    if (tool.steps.length > 1) return '툴';
    return {move:step.delta<0?'←':'→',resize:'↔',split:'½',merge:'⋈',transfer:'↓',
      compare:step.operator,lock:step.locked?'잠금':'해제','reset-position':'↶',highlight:step.kind}[step.type] ?? step.type;
  };
  function card(tool) {
    const element = document.createElement('span');
    element.className = 'tool-card';
    element.textContent = text(tool);
    const step = tool.steps[0];
    const paths = {
      left:'<path d="m12 19-7-7 7-7"/><path d="M19 12H5"/>',
      right:'<path d="M5 12h14"/><path d="m12 5 7 7-7 7"/>',
      'reset-position':'<path d="M3 10a9 9 0 1 1 2.5 8M3 4v6h6"/>',
      compare:'<path d="M4 7h16m-4-4 4 4-4 4M20 17H4m4-4-4 4 4 4"/>'
    };
    const icon = step.type === 'move' ? (step.delta < 0 ? 'left' : 'right') : step.type;
    if (tool.steps.length === 1 && paths[icon]) {
      element.innerHTML = `<svg viewBox="0 0 24 24" aria-hidden="true">${paths[icon]}</svg>`;
      element.setAttribute('aria-label',text(tool));
    }
    element.style.setProperty('--card-color',tool.color ?? '#7faaff');
    element.title = tool.steps.map(step=>step.type).join(' → ');
    return element;
  }
  function refresh(added = false) {
    if (renderedTools.length === tools.length && renderedTools.every((tool,index) => tool === tools[index])) {
      for (const item of palette.children) {
        item.draggable = !busy;
        item.querySelector('.tool-card-delete').disabled = busy;
      }
      return;
    }
    const animate = added && !matchMedia('(prefers-reduced-motion: reduce)').matches;
    const previousTop = animate ? frame.getBoundingClientRect().top : 0;
    const previousCardTops = animate
      ? new Map(renderedTools.map((tool,index) => [tool,palette.children[index].getBoundingClientRect().top]))
      : null;
    frame.getAnimations().forEach(animation => animation.cancel());
    renderedTools = tools.slice();
    palette.replaceChildren();
    tools.forEach((tool,index) => {
      const item=card(tool);
      item.draggable=!busy;
      item.addEventListener('dragstart',event=>event.dataTransfer.setData('application/x-mosaic-card',String(index)));
      const remove = document.createElement('button');
      remove.type = 'button';
      remove.className = 'tool-card-delete';
      remove.textContent = '×';
      remove.setAttribute('aria-label',`${item.textContent} 툴 삭제`);
      remove.disabled = busy;
      remove.addEventListener('click',() => {
        if (busy || tools[index] !== tool) return;
        checkpoint();
        tools.splice(index,1);
        refresh();
        const next = palette.children[index] ?? palette.lastElementChild;
        (next?.querySelector('.tool-card-delete') ?? dock.querySelector('.tool-space-toggle') ?? panel.previousElementSibling)?.focus();
      });
      item.append(remove);
      palette.append(item);
    });
    if (added) palette.scrollTop = palette.scrollHeight;
    if (animate) {
      const rise = previousTop - frame.getBoundingClientRect().top;
      const timing = {duration:380};
      const ascent = 'cubic-bezier(.2,.75,.25,1)';
      frame.animate([
        {top:`${rise - 1}px`, easing:ascent},
        {top:'-6px', offset:.73, easing:'ease-in-out'},
        {top:'-1px'}
      ],timing);
      const cardOffsets = [...palette.children].map((item,index) => {
        const previousTop = previousCardTops.get(tools[index]);
        return previousTop === undefined ? null : previousTop - item.getBoundingClientRect().top;
      });
      [...palette.children].forEach((item,index) => {
        const offset = cardOffsets[index];
        const isNew = offset === null;
        if (offset === 0) return;
        item.animate([
          {transform:`translateY(${isNew ? Math.max(16,rise) : offset}px)`, opacity:isNew ? 0 : 1, easing:ascent},
          {transform:'translateY(-5px)', opacity:1, offset:.73, easing:'ease-in-out'},
          {transform:'translateY(0)', opacity:1}
        ],timing);
      });
    }
  }
  function boxNodes(start) {
    const ids = new Set([start.id]);
    let previousSize;
    do {
      previousSize = ids.size;
      for (const node of nodes) if (ids.has(node.parentId)) ids.add(node.id);
    } while (ids.size !== previousSize);
    return nodes.filter(node=>ids.has(node.id));
  }
  function outerNode(node) {
    while (node.parentId) node = nodes.find(item=>item.id===node.parentId) ?? {...node,parentId:null};
    return node;
  }
  function setRunning(node,active) {
    while (node) {
      const count = Math.max(0,(running.get(node.id) ?? 0) + (active ? 1 : -1));
      if (count) running.set(node.id,count); else running.delete(node.id);
      canvas.querySelector(`[data-node="${node.id}"]`)?.classList.toggle('is-running',Boolean(count));
      node = node.parentId ? nodes.find(item=>item.id===node.parentId) : null;
    }
  }
  function moveTree(node,dx,dy) {
    node.x += dx; node.y += dy;
    for (const child of nodes.filter(item=>item.parentId===node.id)) moveTree(child,dx,dy);
  }
  function fitGroup(node) {
    const children = boxOrder(nodes.filter(item=>item.parentId===node.id));
    children.forEach(fitGroup);
    if (!node.group) { node.width = 58; node.height = 58; node.toolBaseline = 5; return; }
    const padding = 11;
    const gap = 24;
    const itemWidth = node.items.length ? node.items.length*48+(node.items.length-1)*gap : 0;
    const footprint = child => child.height + (child.repeat ? 42 : 0);
    const childBaseline = child => padding + (child.toolBaseline ?? padding);
    node.toolBaseline = Math.max(padding,...children.map(childBaseline));
    node.toolOffset = node.items.length ? node.toolBaseline-padding : 0;
    const contentHeight = Math.max(48+node.toolOffset,...children.map(footprint));
    let x = node.x + padding + itemWidth;
    for (const child of children) {
      if (x > node.x + padding) x += 24;
      moveTree(child,x-child.x,node.y+padding-child.y);
      x += child.width;
    }
    node.width = Math.max(48,x-node.x-padding) + padding*2;
    node.height = contentHeight + padding*2;
  }
  function selectNode(id) {
    selectedId = id;
    for (const box of canvas.querySelectorAll('[data-node]')) {
      box.classList.toggle('is-selected',Number(box.dataset.node)===id);
    }
  }
  function paint() {
    nodes.filter(node=>!node.parentId).forEach(fitGroup);
    canvas.style.width=`${Math.max(720,...nodes.map(node=>node.x+(node.width ?? 58)+70))}px`;
    canvas.style.height=`${Math.max(360,...nodes.map(node=>node.y+(node.height ?? 58)+70))}px`;
    canvas.replaceChildren();
    canvas.append(arrows);
    for(let node of nodes) {
      const box=document.createElement('div');
      box.className=node.group?'tool-node tool-group':'tool-node';
      box.dataset.node=node.id;
      if (node.width) box.style.width = `${node.width}px`;
      if (node.height) box.style.height = `${node.height}px`;
      box.style.setProperty('--tool-offset',`${node.toolOffset ?? 0}px`);
      if (node.parentId) box.classList.add('is-contained');
      box.classList.toggle('is-selected',selectedId===node.id);
      box.addEventListener('pointerenter',()=>{
        canvas.querySelector(`[data-node="${outerNode(node).id}"]`)?.classList.add('is-hovered');
      });
      box.addEventListener('pointerleave',()=>{
        canvas.querySelector(`[data-node="${outerNode(node).id}"]`)?.classList.remove('is-hovered');
      });
      box.style.left=`${node.x}px`;box.style.top=`${node.y}px`;
      node.items.forEach((tool,index)=>{
        const item = card(tool);
        item.dataset.toolIndex = index;
        box.append(item);
      });
      if (!node.parentId) {
      const remove=document.createElement('button');
      remove.className='tool-node-remove';remove.textContent='×';remove.setAttribute('aria-label','박스 삭제');
      remove.addEventListener('click',()=>{
        if(busy)return;
        checkpointCanvas();
        const removed = new Set(boxNodes(node).filter(item=>outerNode(item).id===node.id).map(item=>item.id));
        nodes=nodes.filter(item=>!removed.has(item.id));
        paint();
      });
      box.append(remove);
      }
      const repeatMenu = document.createElement('div');
      repeatMenu.className = 'tool-node-repeat-menu';
      const repeat = document.createElement('button');
      repeat.className = 'tool-node-repeat';
      repeat.setAttribute('aria-label','이 박스 반복');
      repeat.setAttribute('aria-pressed',String(Boolean(node.repeat)));
      repeat.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m17 2 4 4-4 4M3 11V8a2 2 0 0 1 2-2h16M7 22l-4-4 4-4m14-1v3a2 2 0 0 1-2 2H3"/></svg>';
      repeat.addEventListener('click',()=>{
        if (busy) return;
        checkpointCanvas();
        node.repeat = !node.repeat;
        paint();
      });
      repeatMenu.append(repeat);
      box.append(repeatMenu);
      box.addEventListener('pointerdown',event=>{
        if(busy || event.button!==0 || event.target.closest('.tool-node-remove,.tool-node-repeat-menu'))return;
        const clickedId=node.id;
        const moving=outerNode(node);
        const origin=point(event);
        drag={node:moving,clickedId,origin,members:boxNodes(moving).map(member=>({node:member,x:member.x,y:member.y}))};
        canvas.setPointerCapture(event.pointerId);
      });
      canvas.append(box);
    }
    drawArrows();
  }
  function drawArrows() {
    arrows.replaceChildren();
    for(const group of nodes.filter(node=>node.group)) {
      const children=boxOrder(nodes.filter(node=>node.parentId===group.id));
      for(let index=1;index<children.length;index++) {
        const from=children[index-1],to=children[index];
        const x1=from.x+from.width+4,y1=from.y+(from.toolBaseline ?? 5)+24;
        const x2=to.x-4,y2=to.y+(to.toolBaseline ?? 5)+24,mid=(x1+x2)/2;
        const path=document.createElementNS('http://www.w3.org/2000/svg','path');
        path.setAttribute('d',`M${x1} ${y1} C${mid} ${y1} ${mid} ${y2} ${x2} ${y2} M${x2-4} ${y2-3} L${x2} ${y2} L${x2-4} ${y2+3}`);
        arrows.append(path);
      }
    }
  }
  function add(x,y,tool) {
    nodes.push({id:nextId++,x:Math.max(12,x),y:Math.max(16,y),group:!tool,items:tool?[structuredClone(tool)]:[]});
    paint();
  }
  canvas.addEventListener('pointerdown',event=>{
    if (!event.target.closest('[data-node]')) selectNode(null);
  });
  canvas.addEventListener('dragover',event=>{
    if(!busy && event.dataTransfer.types.includes('application/x-mosaic-card'))event.preventDefault();
  });
  canvas.addEventListener('drop',event=>{
    const index=event.dataTransfer.getData('application/x-mosaic-card');
    if(busy || index==='' || !tools[index])return;
    event.preventDefault();
    const target=event.target.closest('[data-node]');
    const hit=nodes.find(item=>item.id===Number(target?.dataset.node));
    const node=hit ? outerNode(hit) : null;
    if(node && !node.group)return;
    checkpointCanvas();
    if(node){
      const id=nextId++;
      nodes.push({id,parentId:node.id,insertOrder:id,x:node.x+node.width,y:node.y,items:[structuredClone(tools[index])]});
      paint();
    }
    else {const {x,y}=point(event);add(x,y,tools[index]);}
  });
  canvas.addEventListener('pointermove',event=>{
    if(!drag)return;
    const cursor=point(event);
    if(drag.moved || Math.hypot(cursor.x-drag.origin.x,cursor.y-drag.origin.y)>3){
      if(!drag.moved){checkpointCanvas();drag.moved=true;}
      const dx = Math.max(12-Math.min(...drag.members.map(member=>member.x)),cursor.x-drag.origin.x);
      const dy = Math.max(16-Math.min(...drag.members.map(member=>member.y)),cursor.y-drag.origin.y);
      for (const member of drag.members) {
        member.node.x = member.x + dx;
        member.node.y = member.y + dy;
        const box=canvas.querySelector(`[data-node="${member.node.id}"]`);
        box.style.left=`${member.node.x}px`;box.style.top=`${member.node.y}px`;
        box.classList.add('is-dragging');
      }
      drawArrows();
      for (const destination of canvas.querySelectorAll('.tool-group')) {
        const bounds = destination.getBoundingClientRect();
        destination.classList.toggle('is-drop-target', !drag.members.some(member=>member.node.id===Number(destination.dataset.node))
          && event.clientX >= bounds.left && event.clientX <= bounds.right
          && event.clientY >= bounds.top && event.clientY <= bounds.bottom);
      }
    }
  });
  canvas.addEventListener('pointerup',event=>{
    if(!drag)return;
    if (!drag.moved) selectNode(drag.clickedId);
    if (drag.moved) {
      const destination = nodes.find(node => {
        if (!node.group || node.parentId || drag.members.some(member=>member.node===node)) return false;
        const bounds = canvas.querySelector(`[data-node="${node.id}"]`).getBoundingClientRect();
        return event.clientX >= bounds.left && event.clientX <= bounds.right
          && event.clientY >= bounds.top && event.clientY <= bounds.bottom;
      });
      if (destination) {
        const members = drag.members.map(member=>member.node);
        const left = Math.min(...members.map(node=>node.x));
        const top = Math.min(...members.map(node=>node.y));
        const offsetY = destination.height ?? 80;
        let right = destination.x + 86, bottom = destination.y + offsetY;
        for (const node of members) {
          node.x += destination.x + 16 - left;
          node.y += destination.y + offsetY - top;
          if (node === drag.node) {
            node.parentId = destination.id;
            node.insertOrder = nextId++;
          }
          const element = canvas.querySelector(`[data-node="${node.id}"]`);
          right = Math.max(right,node.x + element.offsetWidth + 16);
          bottom = Math.max(bottom,node.y + element.offsetHeight + 42);
        }
        destination.width = right - destination.x;
        destination.height = bottom - destination.y;
        drag = null;
        paint();
        return;
      }
    }
    drag=null;
    canvas.querySelectorAll('.is-dragging,.is-drop-target').forEach(box=>box.classList.remove('is-dragging','is-drop-target'));
  });
  canvas.addEventListener('pointercancel',()=>{
    drag=null;
    canvas.querySelectorAll('.is-dragging,.is-drop-target').forEach(box=>box.classList.remove('is-dragging','is-drop-target'));
  });
  panel.querySelector('[data-group]').onclick=()=>{
    if (busy) return;
    checkpointCanvas();
    const y = Math.max(board.scrollTop + 24, 28 + nodes.length * 74);
    add(board.scrollLeft + 24,y);
    board.scrollTop = Math.max(board.scrollTop,y+80-board.clientHeight);
  };
  const play=panel.querySelector('[data-play]');
  const stop=panel.querySelector('[data-stop]');
  stop.onclick=()=>{
    if (!busy) return;
    stopRequested=true;
    stop.disabled=true;
    requestStop?.();
    status.textContent='중단 중…';
  };
  play.onclick=async()=>{
    if(busy || !nodes.some(node=>node.items.length))return;
    busy=true;stopRequested=false;play.disabled=true;stop.hidden=false;stop.disabled=false;refresh();status.textContent='';
    const runtime={sections:new Map(),spaces:new Map(),outcomes:[]};
    let outcome='success', result={};
    async function executeScope(parentId = null) {
      const scope = nodes.filter(node=>(node.parentId ?? null)===parentId);
      const ready = parentId===null ? scope.sort((a,b)=>a.y-b.y || a.x-b.x) : boxOrder(scope);
      while (ready.length) {
        if (stopRequested) return false;
        const node = ready.shift();
        const box = canvas.querySelector(`[data-node="${node.id}"]`);
        setRunning(node,true);
        let completed;
        do {
          const before = stateKey();
          completed = true;
          for (const [index,tool] of node.items.entries()) {
            if (stopRequested) { completed=false; break; }
            const item = box?.querySelector(`:scope > .tool-card[data-tool-index="${index}"]`);
            item?.classList.add('is-running');
            try {
              if (!await run(structuredClone(tool),node.id,runtime)) { completed=false; break; }
            } finally {
              item?.classList.remove('is-running');
            }
          }
          if (completed) completed = await executeScope(node.id);
          if (stopRequested) { setRunning(node,false); return false; }
          if (!completed && !node.repeat) { setRunning(node,false); return false; }
          if (!node.repeat || !completed || before===stateKey()) break;
        } while (true);
        setRunning(node,false);
      }
      return true;
    }
    try {
      const definitions=[];
      const graph={nodes:nodes.map(node=>({id:node.id,parent_id:node.parentId ?? null,repeat:Boolean(node.repeat),
        ...(node.group ? {child_ids:boxOrder(nodes.filter(child=>child.parentId===node.id)).map(child=>child.id)} : {}),
        tool_indices:node.items.map(tool=>{definitions.push(tool);return definitions.length-1;})})),
        links:[],
        start_order:nodes.filter(node=>!node.parentId).sort((a,b)=>a.y-b.y || a.x-b.x).map(node=>node.id)};
      activity?.queueStart?.([],definitions,false,{graph});
      result.scope_completed=await executeScope();
      if (stopRequested) {outcome='cancelled';status.textContent='실행을 중단했어요.';}
      else if (!result.scope_completed) {outcome='blocked';status.textContent='현재 섹션에서 실행할 수 없어 멈췄어요.';}
    } catch (error) {
      outcome='error';result={error:error.message};
      status.textContent='툴 실행 중 오류가 발생했어요.';
    } finally {
      const worst=['error','cancelled','blocked'].find(value=>runtime.outcomes.includes(value));
      if(outcome!=='error' && worst)outcome=worst;
      activity?.queueEnd?.(outcome,{...result,tool_outcomes:runtime.outcomes});
      busy=false;play.disabled=false;stop.hidden=true;stop.disabled=false;refresh();
      running.clear();
      canvas.querySelectorAll('.is-running').forEach(box=>box.classList.remove('is-running'));
    }
  };
  paint();
  return {
    refresh,
    capture:()=>structuredClone({nodes,nextId}),
    restore(state){
      nodes=structuredClone(state?.nodes ?? []);
      nextId=Math.max(state?.nextId ?? 1,...nodes.map(node=>node.id+1));
      // Older groups stored cards directly; give each card a box for its own repeat setting.
      for(const group of [...nodes].filter(node=>node.group && node.items.length)) {
        group.items.forEach((tool,index)=>nodes.push({id:nextId++,parentId:group.id,x:group.x+11+index*72,y:group.y+11,items:[tool]}));
        group.items=[];
      }
      drag=null;paint();
    }
  };
}
