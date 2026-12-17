import {createToolSpace} from './tool-space.js?v=180';
// A tool stores semantic selectors and relative section edits, never screen coordinates.
export function resolveSelector(indices, selector, values) {
  if (selector.kind === 'first') return indices[0] ?? null;
  if (selector.kind === 'last') return indices.at(-1) ?? null;
  if (selector.kind === 'index') return indices[selector.offset] ?? null;
  if (!indices.length) return null;
  const extreme = Math[selector.kind](...indices.map(index => Number(values[index])));
  return indices.find(index => Number(values[index]) === extreme) ?? null;
}
export function availableIndices(indices,locked) {
  return indices.filter(index => !locked.has(index));
}
export function recordElementSelector(section,index,values,semantic) {
  if (semantic?.sectionId === section.id && ['first','last'].includes(semantic.kind)) return {kind:semantic.kind};
  if (semantic?.sectionId === section.id && ['min','max'].includes(semantic.kind)) {
    const extreme = Math[semantic.kind](...section.indices.map(position => Number(values[position])));
    if (Number(values[index]) === extreme) return {kind:semantic.kind};
  }
  return {kind:'index',offset:section.indices.indexOf(index)};
}
export function comparisonSelectors(owners,indices,values,semanticRefs,available,pending = {}) {
  return owners.map((owner,offset)=>{
    const semantic=Array.isArray(semanticRefs) ? semanticRefs[offset] : semanticRefs?.[indices[offset]];
    return recordElementSelector({...owner,indices:available(owner)},indices[offset],values,
      semantic?.sectionId===owner.id ? semantic : pending[owner.id]);
  });
}
export function testCondition(left, operator, right) {
  return operator === '<' ? left < right : operator === '>' ? left > right : left === right;
}
export function editRange(indices, action, count) {
  const start = indices[0], end = indices.at(-1);
  const left = action.type === 'move' ? start+action.delta : start+(action.edge === 'left' ? action.delta : 0);
  const right = action.type === 'move' ? end+action.delta : end+(action.edge === 'right' ? action.delta : 0);
  if (left < 0 || right >= count || left > right) return null;
  return Array.from({length:right-left+1}, (_,index) => left+index);
}
function actionRoles(action) {
  return [...new Set([action.role,action.otherRole,action.neighborRole,action.parentRole,action.leftRole,action.rightRole,action.outputRole,...(action.sourceRoles ?? [])].filter(role=>role!==undefined && role!==null))];
}
export function toolBindings(tool,byId,selected = [],available = section=>section.indices) {
  const produced=new Set(),required=new Set(),introduced=new Set();
  for (const action of tool.steps) {
    const outputs=(action.type==='split' ? [action.leftRole,action.rightRole] : action.type==='transfer' ? [action.outputRole] : []).filter(role=>role!==null && role!==undefined);
    for (const role of actionRoles(action).filter(role=>!outputs.includes(role))) if (!introduced.has(role)) required.add(role);
    for (const role of outputs) {if (!required.has(role)) produced.add(role);introduced.add(role);}
  }
  const reusable=new Set(tool.steps.flatMap(action=>['split','transfer'].includes(action.type) ? [action.role] : action.type==='merge' ? action.sourceRoles : []));
  const bindings=new Map(),used=new Set();
  const usedRoles=new Set(tool.steps.flatMap(actionRoles));
  const definitions=Object.entries(tool.roles).filter(([role])=>usedRoles.has(role));
  function usable(role,section) {
    if (!section?.indices.length) return false;
    const first=tool.steps.find(action=>actionRoles(action).includes(role));
    const minimum=first?.type==='split' ? 2 : ['transfer','merge','compare','highlight'].includes(first?.type) ? 1 : 0;
    return available(section).length>=minimum;
  }
  for (const [role,definition] of definitions) {
    if (produced.has(role)) {bindings.set(role,null);continue;}
    const section=byId(definition.sectionId);
    if (usable(role,section)) {bindings.set(role,section);used.add(section.id);}
  }
  for (const [role] of definitions) {
    if (bindings.has(role)) continue;
    const replacement=reusable.has(role) ? selected.find(section=>usable(role,section) && !used.has(section.id)) : null;
    if (!replacement) return null;
    bindings.set(role,replacement);used.add(replacement.id);
  }
  return bindings;
}
export function referencedSectionIds(tool) {
  return [...new Set(tool.steps.flatMap(actionRoles).map(role=>tool.roles[role]?.sectionId).filter(id=>id!==undefined))];
}
export function createRecorder(api) {
  let draft = null, roleById = new Map(), playing = false;
  const tools = [];
  const queue = [];
  let nextQueueId = 1;
  let queueBusy = false, stopRequested = false, activeQueueIndex = -1, repeatRunning = false;
  const playIcon = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m9 5 11 7-11 7Z"/></svg>';
  const panel = document.createElement('aside');
  panel.className = 'recording-run-panel';
  panel.hidden = true;
  panel.setAttribute('aria-label','녹화한 툴 실행');
  panel.innerHTML = '<header><span>RUN</span><button class="run-close" aria-label="실행 패널 닫기">×</button></header><div class="run-queue" aria-label="실행할 툴 순서"></div><footer><span class="run-status" role="status" aria-live="polite"></span><div class="run-controls"><button class="run-repeat" aria-label="반복 실행" title="반복 실행"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="m17 2 4 4-4 4M3 11V8a2 2 0 0 1 2-2h16M7 22l-4-4 4-4m14-1v3a2 2 0 0 1-2 2H3"/></svg></button><button class="run-start" aria-label="선택한 섹션에서 실행"></button></div></footer>';
  document.body.append(panel);
  const queueArea = panel.querySelector('.run-queue');
  const startButton = panel.querySelector('.run-start');
  const repeatButton = panel.querySelector('.run-repeat');
  const status = panel.querySelector('.run-status');
  const runToggle = document.createElement('button');
  runToggle.className = 'run-panel-toggle';
  runToggle.innerHTML = playIcon;
  runToggle.setAttribute('aria-label','실행 패널 열기');
  runToggle.setAttribute('aria-expanded','false');
  let toolSpace;
  function layoutToolSpace() {
    if (!api.toolSpaceBounds) return;
    const bounds=api.toolSpaceBounds();
    runToggle.style.left=`${bounds.right+20}px`;
    runToggle.style.top=`${bounds.top+Math.max(0,(bounds.height-42)/2)}px`;
    panel.style.left=`${bounds.right+82}px`;
    panel.style.top=`${bounds.top+Math.max(21,bounds.height/2)}px`;
  }
  function openPanel(open = true) {
    panel.hidden = !open;
    runToggle.setAttribute('aria-expanded',String(open));
    layoutToolSpace();
  }
  panel.querySelector('.run-close').addEventListener('click',() => openPanel(false));
  runToggle.addEventListener('click',() => openPanel(panel.hidden));
  function enqueue(index,at = queue.length) {
    if (!tools[index] || queueBusy || playing) return;
    queue.splice(at,0,{id:nextQueueId++,toolIndex:index,repeat:false,children:[]});
    status.textContent = '';
    openPanel();
    paint();
  }
  function paintQueue() {
    queueArea.replaceChildren();
    function draw(nodes,container,inGroup = false) {
      nodes.forEach((node,nodeIndex) => {
        if (nodeIndex > 0) {
          const join = document.createElement('button');
          join.className = 'run-join';
          join.setAttribute('aria-label','위아래 항목을 하나로 연결');
          join.title = '하나로 연결';
          join.disabled = playing || queueBusy;
          join.addEventListener('click',()=>{
            if (playing || queueBusy) return;
            const at=nodes.indexOf(node);
            if (at<1) return;
            const members=nodes.splice(at-1,2);
            nodes.splice(at-1,0,{id:nextQueueId++,group:true,toolIndex:members[0].toolIndex,repeat:false,children:members});
            paint();
          });
          container.append(join);
        }
        const toolIndex = node.toolIndex, tool = tools[toolIndex] ?? {color:'#65dfa9',steps:[]};
        const wrapper = document.createElement('div');
        wrapper.className = 'run-queue-node' + (node.group ? ' is-group' : '');
        const row = document.createElement('div');
        row.className = 'run-queue-item' + (node.id === activeQueueIndex ? ' is-running' : '');
        row.dataset.queueId = node.id;
        row.style.setProperty('--tool-color',tool.color);
        row.draggable = !inGroup && !queueBusy && !playing;
        row.innerHTML = `<span class="run-tool-number">${node.group ? '' : toolIndex+1}</span><button class="run-item-repeat${node.repeat ? ' is-active' : ''}" aria-label="이 툴 반복" title="이 툴 반복" aria-pressed="${Boolean(node.repeat)}"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="m17 2 4 4-4 4M3 11V8a2 2 0 0 1 2-2h16M7 22l-4-4 4-4m14-1v3a2 2 0 0 1-2 2H3"/></svg></button><button class="run-item-delete" aria-label="실행 목록에서 제거">×</button>`;
        row.title = node.group ? '연결된 묶음 · 순서대로 실행' : `툴 ${toolIndex+1}`;
        row.querySelector('.run-item-delete').disabled = queueBusy || playing;
        row.querySelector('.run-item-delete').addEventListener('click',() => { const found=locate(node.id); if(found)found.list.splice(found.index,1); paint(); });
        row.querySelector('.run-item-repeat').disabled = queueBusy || playing;
        row.querySelector('.run-item-repeat').addEventListener('click',() => { node.repeat = !node.repeat; paint(); });
        row.addEventListener('dragstart',event => { event.stopPropagation(); event.dataTransfer.setData('application/x-crafted-v2-queue',String(node.id)); });
        if (inGroup) {
          row.querySelector('.run-item-repeat').remove();
          row.querySelector('.run-item-delete').remove();
        }
        wrapper.append(row);
        if (node.children.length) {
          const children = document.createElement('div');
          children.className = 'run-queue-children';
          draw(node.children,children,inGroup || Boolean(node.group));
          wrapper.append(children);
        }
        container.append(wrapper);
      });
    }
    draw(queue,queueArea);
    startButton.disabled = (!queueBusy && !playing && !queue.length);
    startButton.innerHTML = queueBusy || playing ? '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="6" y="6" width="12" height="12" rx="1"/></svg>' : playIcon;
    startButton.setAttribute('aria-label',queueBusy || playing ? '실행 중지' : '녹화한 원본 섹션에서 실행');
    repeatButton.disabled = (!queueBusy && !playing && !queue.length) || ((queueBusy || playing) && !repeatRunning);
    repeatButton.classList.toggle('is-active',repeatRunning);
    repeatButton.setAttribute('aria-pressed',String(repeatRunning));
    repeatButton.title = repeatRunning ? '반복 실행 중지' : '반복 실행';
  }
  function locate(id,list = queue) {
    for (let index=0; index<list.length; index++) {
      if (list[index].id === id) return {list,index,node:list[index]};
      const found = locate(id,list[index].children);
      if (found) return found;
    }
    return null;
  }
  function flatten(nodes) { return nodes.flatMap(node => [node,...flatten(node.children)]); }
  function dropLocation(event) {
    const row = event.target.closest('.run-queue-item');
    if (!row) return {list:queue,index:queue.length};
    const found = locate(Number(row.dataset.queueId));
    const rect = row.getBoundingClientRect();
    const ratio = (event.clientY-rect.top)/rect.height;
    if (ratio > .22 && ratio < .78) return {list:found.node.children,index:found.node.children.length,parent:found.node,row};
    return {list:found.list,index:found.index+(ratio >= .78 ? 1 : 0),row};
  }
  function clearDropHint() {
    queueArea.classList.remove('is-drop-target');
    queueArea.querySelectorAll('.is-nest-target').forEach(row => row.classList.remove('is-nest-target'));
  }
  queueArea.addEventListener('dragover',event => {
    if (queueBusy || playing) return;
    if (![...event.dataTransfer.types].some(type => ['application/x-crafted-v2-tool','application/x-crafted-v2-queue','application/x-crafted-v2-action'].includes(type))) return;
    event.preventDefault();
    clearDropHint();
    const target = dropLocation(event);
    if (target.parent) target.row.classList.add('is-nest-target');
    else queueArea.classList.add('is-drop-target');
  });
  queueArea.addEventListener('dragleave',event => { if (!queueArea.contains(event.relatedTarget)) clearDropHint(); });
  queueArea.addEventListener('dragend',clearDropHint);
  queueArea.addEventListener('drop',event => {
    event.preventDefault();
    clearDropHint();
    if (queueBusy || playing) return;
    const destination = dropLocation(event);
    const source = event.dataTransfer.getData('application/x-crafted-v2-queue');
    if (source !== '') {
      const found = locate(Number(source));
      if (!found || (destination.parent && flatten([found.node]).some(node => node.id === destination.parent.id))) return;
      if (destination.row && flatten([found.node]).some(node => node.id === Number(destination.row.dataset.queueId))) return;
      let at = destination.index;
      if (found.list === destination.list && found.index < at) at--;
      found.list.splice(found.index,1);
      destination.list.splice(at,0,found.node);
    } else {
      const live = readActionTransfer(event.dataTransfer);
      const data = event.dataTransfer.getData('application/x-crafted-v2-tool');
      let toolIndex;
      if (live) { toolIndex=tools.length;tools.push(live); }
      else { if (data === '' || !tools[Number(data)]) return;toolIndex=Number(data); }
      destination.list.splice(destination.index,0,{id:nextQueueId++,toolIndex,repeat:false,children:[]});
    }
    status.textContent = '';
    paint();
  });
  async function executeNodes(nodes) {
    for (const node of nodes) {
      if (stopRequested) return false;
      let completed;
      do {
        const before = api.stateKey();
        activeQueueIndex = node.id;
        paint();
        completed = node.group ? true : await run(tools[node.toolIndex],node.id);
        if (stopRequested) return false;
        if (!completed) {
          if (!node.repeat || status.textContent === '!') return false;
          break;
        }
        if (!(await executeNodes(node.children))) {
          if (stopRequested || !node.repeat || status.textContent === '!') return false;
          break;
        }
        if (!node.repeat) break;
        if (before === api.stateKey()) break;
      } while (!stopRequested);
    }
    return !stopRequested;
  }
  async function runQueue(repeat = false) {
    if (queueBusy || playing) { stopRequested = true; return; }
    if (!queue.length) {
      status.textContent = '!';
      status.title = '실행할 툴을 넣어 주세요';
      return;
    }
    queueBusy = true;
    repeatRunning = repeat;
    stopRequested = false;
    status.textContent = '';
    let outcome = 'success', result = {};
    try {
      api.activity?.queueStart?.(queue,tools,repeat);
      let completed = true;
      do {
        completed = await executeNodes(queue);
        // A repeated tool can return to its initial range. That is a completed
        // pass, not an instruction to end the outer repeat.
        if (repeat && completed && !stopRequested) {
          await new Promise(resolve => setTimeout(resolve,500));
        }
      } while (repeat && completed && !stopRequested);
      outcome = stopRequested ? 'cancelled' : completed ? 'success' : 'blocked';
      if (status.textContent !== '!') {
        status.textContent = stopRequested ? '■' : '✓';
        status.title = stopRequested ? '실행 중지됨' : '실행 종료';
      }
    } catch (error) {
      outcome = 'error';result = {error:error.message};
      status.textContent = '!';
      status.title = error.message;
    } finally {
      queueBusy = false;
      repeatRunning = false;
      activeQueueIndex = -1;
      api.activity?.queueEnd?.(outcome,result);
      paint();
    }
  }
  startButton.addEventListener('click',() => runQueue(false));
  repeatButton.addEventListener('click',() => runQueue(true));
  const dock = document.createElement('nav');
  dock.className = 'recording-dock';
  dock.setAttribute('aria-label','녹화와 툴');
  const record = document.createElement('button');
  record.className = 'record-button';
  record.setAttribute('aria-label','툴 녹화 시작');
  record.title = '툴 녹화 시작';
  record.innerHTML = '<span></span>';
  const tray = document.createElement('div');
  tray.className = 'recorded-tools';
  dock.append(runToggle,record,tray);
  document.body.append(dock);
  const livePanel = document.createElement('aside');
  livePanel.className = 'recording-live-panel';
  livePanel.hidden = true;
  livePanel.setAttribute('aria-label','녹화 중인 원자적 행동');
  livePanel.innerHTML = '<header><span class="recording-live-dot"></span><span>REC</span></header><div class="recording-actions" aria-live="polite"></div>';
  document.body.append(livePanel);
  const actionList = livePanel.querySelector('.recording-actions');
  if (api.automaticTools) {
    dock.classList.add('tool-dock');
    runToggle.classList.add('tool-space-toggle');
    runToggle.innerHTML='<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M14.7 6.3a4 4 0 0 0-5-5l2.2 2.2-2.4 2.4-2.2-2.2a4 4 0 0 0 5 5l6.1 6.1a1.7 1.7 0 1 0 2.4-2.4Z" transform="translate(-2 3)"/></svg>';
    runToggle.setAttribute('aria-label','툴 공간');
    runToggle.title='툴 공간';
    toolSpace=createToolSpace(panel,dock,tools,run,api.checkpoint,api.stateKey,api.activity,()=>{stopRequested=true;});
    if (api.toolSpaceRoot) {
      panel.classList.add('tool-space-inline');
      runToggle.classList.add('section-tool-toggle');
      api.toolSpaceRoot.append(runToggle,panel);
    }
    panel.querySelector('[data-close]').addEventListener('click',()=>openPanel(false));
    draft=newDraft();
  }
  function newDraft() {
    return {roles:{},spaces:{},steps:[],beforeScenes:[],pendingSelectors:{},color:'#7faaff'};
  }
  function actionKey(tool) {
    const step={...tool.steps[0]};
    for(const key of ['leftRole','rightRole','outputRole'])delete step[key];
    if(step.type==='merge')delete step.spaceRole;
    const inputs=new Set(actionRoles(step));
    const roles=Object.fromEntries(Object.entries(tool.roles).filter(([role])=>inputs.has(role))
      .map(([role,section])=>[role,section.sectionId]));
    return JSON.stringify([step,roles]);
  }
  function saveAction(action) {
    const originalRoles=actionRoles(action);
    const mapped=new Map(originalRoles.map((role,index)=>[role,String(index)]));
    const step={...action};
    for(const key of ['role','otherRole','neighborRole','parentRole','leftRole','rightRole','outputRole']){
      if(mapped.has(step[key]))step[key]=mapped.get(step[key]);
    }
    if(step.sourceRoles)step.sourceRoles=step.sourceRoles.map(role=>mapped.get(role));
    const roles=Object.fromEntries(originalRoles.map(role=>[mapped.get(role),draft.roles[role]]));
    const spaces=action.spaceRole===undefined?{}:{[action.spaceRole]:draft.spaces[action.spaceRole]};
    if(step.type==='merge'){spaces.output=spaces[step.spaceRole];delete spaces[step.spaceRole];step.spaceRole='output';}
    const tool=structuredClone({roles,spaces,steps:[step],color:draft.roles[action.role]?.color ?? draft.color});
    if(tools.some(item=>item.steps.length===1 && actionKey(item)===actionKey(tool)))return;
    tools.push(tool);
    if (api.activity?.collected) api.activity.collected(tool);
    else api.activity?.created(tool);
    toolSpace.refresh(true);
  }

  function paintDraft() {
    api.clearActionPreview();
    livePanel.hidden = !draft;
    actionList.replaceChildren();
    if (!draft) return;
    const selectorLabel = selector => selector.kind === 'min' ? 'min' : selector.kind === 'max' ? 'MAX' : selector.kind === 'first' ? '←' : selector.kind === 'last' ? '→' : String(selector.offset);
    draft.steps.forEach((action,actionIndex) => {
      const row = document.createElement('div');
      row.className = 'recording-atomic-action';
      row.draggable = !playing && !queueBusy;
      row.addEventListener('dragstart',event=>{
        if (event.target.closest('.atomic-delete') || playing || queueBusy) { event.preventDefault();return; }
        const roles = Object.fromEntries(actionRoles(action).map(role=>[role,draft.roles[role]]));
        const tool = {roles,steps:[action],spaces:{...draft.spaces},color:api.byId(draft.roles[action.role]?.sectionId)?.color ?? draft.color};
        event.dataTransfer.setData('application/x-crafted-v2-action',JSON.stringify(tool));
        event.dataTransfer.effectAllowed = 'copy';
        api.clearActionPreview();
      });
      row.addEventListener('pointerenter',() => api.previewAction(action,draft.roles));
      row.addEventListener('pointerleave',api.clearActionPreview);
      const section = api.byId(draft.roles[action.role]?.sectionId);
      row.style.setProperty('--action-color',section?.color ?? draft.roles[action.role]?.color ?? draft.color);
      const icon = document.createElement('span');
      icon.className = 'atomic-icon';
      const detail = document.createElement('span');
      const svg = paths => `<svg viewBox="0 0 24 24" aria-hidden="true">${paths}</svg>`;
      if (action.type === 'split') {
        icon.textContent='1/2';row.title='반으로 분할';
      }
      if (action.type === 'merge') {
        icon.textContent='⋈';row.title='병합 공간 만들기';
      }
      if (action.type === 'transfer') {
        icon.textContent='↓';detail.textContent=selectorLabel(action.element);row.title='공간으로 요소 보내기';
      }
      if (action.type === 'highlight') {
        icon.textContent = action.kind === 'min' ? 'min' : 'MAX';
        row.title = action.kind === 'min' ? '최솟값 강조' : '최댓값 강조';
      }
      if (action.type === 'compare') {
        icon.innerHTML = svg('<path d="m8 3-4 4 4 4"/><path d="M4 7h16"/><path d="m16 21 4-4-4-4"/><path d="M20 17H4"/>');
        const left = document.createElement('span');
        left.textContent = selectorLabel(action.left);
        left.style.color = section?.color ?? draft.roles[action.role]?.color ?? draft.color;
        const operator = document.createElement('span');
        operator.textContent = action.operator;
        const right = document.createElement('span');
        right.textContent = selectorLabel(action.right);
        const other = api.byId(draft.roles[action.otherRole]?.sectionId);
        right.style.color = other?.color ?? draft.roles[action.otherRole]?.color ?? draft.color;
        detail.className = 'atomic-comparison';
        detail.append(left,operator,right);
        row.title = '조건이 맞으면 교환';
      }
      if (action.type === 'move') {
        icon.classList.add('atomic-movement');
        icon.innerHTML = svg(action.delta < 0 ? '<path d="m12 19-7-7 7-7"/><path d="M19 12H5"/>' : '<path d="M5 12h14"/><path d="m12 5 7 7-7 7"/>');
        row.title = `${action.delta < 0 ? '왼쪽' : '오른쪽'}으로 ${Math.abs(action.delta)}칸 이동`;
      }
      if (action.type === 'resize') {
        icon.innerHTML = svg('<path d="m18 8 4 4-4 4"/><path d="M2 12h20"/><path d="m6 8-4 4 4 4"/>');
        detail.textContent = `${action.edge === 'left' ? '왼쪽' : '오른쪽'} · ${action.delta > 0 ? '+' : ''}${action.delta}칸`;
      }
      if (action.type === 'lock') {
        icon.innerHTML = svg(`<rect x="4" y="10" width="16" height="11" rx="2"/><path d="${action.locked ? 'M8 10V7a4 4 0 0 1 8 0v3' : 'M8 10V7a4 4 0 0 1 8 0'}"/><path d="M12 14v3"/>`);
        detail.textContent = action.element.offset;
        row.title = action.locked ? '잠금' : '잠금 해제';
      }
      if (action.type === 'reset-position') {
        icon.innerHTML = svg('<path d="M3 10a9 9 0 1 1 2.5 8M3 4v6h6"/>');
        row.title = '위치 초기화';
      }
      row.append(icon);
      if (!['highlight','reset-position','move','split','merge'].includes(action.type)) row.append(detail);
      if (actionIndex === draft.steps.length-1) {
        const remove = document.createElement('button');
        remove.className = 'atomic-delete';
        remove.textContent = '×';
        remove.title = '마지막 동작 삭제하고 이전 상태로 돌아가기';
        remove.setAttribute('aria-label',remove.title);
        remove.addEventListener('click',removeLastAction);
        row.append(remove);
      }
      actionList.append(row);
    });
    actionList.scrollTop = actionList.scrollHeight;
  }
  function bind(section) {
    if (!draft || !section) return null;
    if (roleById.has(section.id)) return roleById.get(section.id);
    const role = String(Math.max(-1,...Object.keys(draft.roles).map(Number))+1);
    draft.roles[role] = {sectionId:section.id,color:section.color};
    roleById.set(section.id,role);
    return role;
  }
  function add(action,beforeScene = null) {
    if (!draft || playing) return;
    if(toolSpace){saveAction(action);return;}
    draft.beforeScenes ??= [];
    draft.beforeScenes.push(structuredClone(beforeScene ?? api.captureScene()));
    draft.steps.push(structuredClone(action));
    record.dataset.count = draft.steps.length;
    paintDraft();
  }
  function removeLastAction() {
    if (!draft?.steps.length || playing) return;
    api.checkpoint();
    const before = draft.beforeScenes?.pop();
    draft.steps.pop();
    const used = new Set(draft.steps.flatMap(actionRoles));
    for (const role of Object.keys(draft.roles)) if (!used.has(role)) delete draft.roles[role];
    roleById = new Map(Object.entries(draft.roles).map(([role,definition]) => [definition.sectionId,role]));
    draft.pendingSelectors = {};
    for (const action of draft.steps) {
      const id = draft.roles[action.role]?.sectionId;
      if (action.type === 'highlight') draft.pendingSelectors[id] = {sectionId:id,kind:action.kind};
      if (action.type === 'compare') {
        delete draft.pendingSelectors[id];
        delete draft.pendingSelectors[draft.roles[action.otherRole]?.sectionId];
      }
    }
    if (before) api.restoreScene(before);
    api.activity?.removed(before?.activityHead);
    record.dataset.count = draft.steps.length;
    paint();
  }
  function paint() {
    layoutToolSpace();
    if(toolSpace){toolSpace.refresh();return;}
    paintDraft();
    record.classList.toggle('is-recording',Boolean(draft));
    record.setAttribute('aria-pressed',String(Boolean(draft)));
    record.setAttribute('aria-label',draft ? '녹화 종료하고 툴 만들기' : '툴 녹화 시작');
    record.title = draft ? '녹화 종료하고 툴 만들기' : '툴 녹화 시작';
    record.disabled = playing || queueBusy;
    tray.replaceChildren();
    tools.forEach((tool,index) => {
      const button = document.createElement('button');
      button.className = 'recorded-tool';
      button.textContent = index+1;
      button.style.setProperty('--tool-color',tool.color);
      button.title = `툴 ${index+1} · ${tool.steps.length}개 동작 · 클릭하면 한 번 실행 · 실행창으로 드래그`;
      button.setAttribute('aria-label',button.title);
      button.disabled = playing || queueBusy || !toolBindings(tool,api.byId,api.selectedAll?.() ?? [api.selected()].filter(Boolean),api.available);
      if (button.disabled && !playing && !queueBusy) button.title=tool.steps.some(action=>['split','merge','transfer'].includes(action.type)) ? '실행할 원본 섹션을 선택해 주세요' : '참조한 섹션이 종료되어 실행할 수 없습니다';
      button.draggable = !button.disabled;
      button.addEventListener('click',() => run(tool));
      button.addEventListener('dragstart',event => event.dataTransfer.setData('application/x-crafted-v2-tool',String(index)));
      tray.append(button);
    });
    paintQueue();
  }
  record.addEventListener('click',() => {
    if (draft) {
      if (draft.steps.length) {
        tools.push(structuredClone({roles:draft.roles,steps:draft.steps,spaces:draft.spaces,color:draft.color}));
        api.activity?.created(tools.at(-1));
      }
      draft = null;
    } else {
      roleById = new Map();
      draft = {roles:{},spaces:{},steps:[],beforeScenes:[],pendingSelectors:{},color:api.selected()?.color ?? '#f3bf25'};
      bind(api.selected());
    }
    paint();
  });
  async function run(tool,queueNodeId,runtime) {
    if (playing || !tool) return false;
    const originalRoles=runtime ? structuredClone(tool.roles) : null;
    const originalSpaces=runtime ? {...tool.spaces} : null;
    if(runtime){
      for(const role of Object.values(tool.roles))role.sectionId=runtime.sections.get(role.sectionId) ?? role.sectionId;
      for(const [role,id] of Object.entries(tool.spaces ?? {}))tool.spaces[role]=runtime.spaces.get(id) ?? id;
    }
    const bindings=toolBindings(tool,api.byId,api.selectedAll?.() ?? [api.selected()].filter(Boolean),api.available);
    if (!bindings) {
      status.textContent='!';status.title='실행할 원본 섹션을 선택해 주세요';
      runtime?.outcomes?.push('blocked');
      api.activity?.start(tool,{},{queue_node_id:queueNodeId});api.activity?.end('blocked');return false;
    }
    const spaceBindings=new Map(Object.entries(tool.spaces ?? {}));
    playing = true;
    if (!queueBusy) stopRequested = false;
    let completed = true, outcome = 'success';
    api.beforeRun();
    const bindingIds=()=>Object.fromEntries([...bindings].map(([role,section])=>[role,section?.id ?? null]));
    api.activity?.start(tool,bindingIds(),{queue_node_id:queueNodeId});
    document.body.classList.add('tool-playing');
    paint();
    function scope(role) {
      return bindings.get(role) ?? null;
    }
    function bindResult(role,section) {
      if (role===null || role===undefined) return;
      bindings.set(role,section);
      if (section && tool.roles[role]) tool.roles[role]={sectionId:section.id,color:section.color};
    }
    try {
      for (const action of tool.steps) {
        if (stopRequested) { completed = false; break; }
        let stepStatus='blocked', stepResult={};
        const resolvedBindings=bindingIds();
        const resolvedSpaces=Object.fromEntries(spaceBindings);
        try {
        const section = scope(action.role);
        if (!section?.indices.length) { completed = false; break; }
        if (tool.roles[action.role]) tool.roles[action.role]={sectionId:section.id,color:section.color};
        api.clearHighlight();
        api.focus(section);
        if (action.type === 'split') {
          const outputs=api.split(section);
          if (!outputs) {completed=false;break;}
          bindResult(action.leftRole,outputs[0]);bindResult(action.rightRole,outputs[1]);
          stepResult={output_section_ids:outputs.map(output=>output?.id ?? null)};
        } else if (action.type === 'merge') {
          const sources=action.sourceRoles.map(scope);
          if (sources.some(source=>!source?.indices.length)) {completed=false;break;}
          const spaceId=api.merge(sources);
          if (spaceId===null || spaceId===undefined) {completed=false;break;}
          spaceBindings.set(action.spaceRole,spaceId);
          tool.spaces ??= {};tool.spaces[action.spaceRole]=spaceId;
          stepResult={space_id:spaceId,source_section_ids:sources.map(source=>source.id)};
        } else if (action.type === 'transfer') {
          const spaceId=spaceBindings.get(action.spaceRole);
          const index=resolveSelector(api.available?.(section) ?? section.indices,action.element,api.values());
          stepResult={source_section_id:section.id,destination_space_id:spaceId,
            target:{element_id:api.elementId?.(index) ?? null,selector:action.element}};
          const result=api.transfer(section,spaceId,action.element);
          if (!result) {completed=false;break;}
          stepResult.output_section_id=result.id;
          if (action.outputRole!==null && action.outputRole!==undefined) bindResult(action.outputRole,result);
        } else if (action.type === 'highlight') {
          api.highlight(section,action.kind);
        } else if (action.type === 'compare') {
          const other = scope(action.otherRole);
          if (!other) { completed = false; break; }
          const values = api.values();
          const leftSelector = action.left;
          const rightSelector = action.right;
          const left = resolveSelector(api.available(section),leftSelector,values);
          const right = resolveSelector(api.available(other),rightSelector,values);
          if (left === null || right === null) { completed = false; break; }
          const matches = testCondition(Number(values[left]),action.operator,Number(values[right]));
          stepResult={left_value:Number(values[left]),right_value:Number(values[right]),matches,swapped:false,targets:[left,right].map((index,offset)=>({element_id:api.elementId?.(index) ?? null,index,available:api.available(offset===0?section:other),selector:offset===0?leftSelector:rightSelector}))};
          api.showComparison(section,other,left,right,action.operator,matches,[leftSelector,rightSelector]);
          await new Promise(resolve => setTimeout(resolve,500));
          api.hideComparison();
          if (stopRequested) { completed = false; break; }
          if (left !== right && !api.locked(left) && !api.locked(right) && matches) {api.swap(left,right);stepResult.swapped=true;}
        } else if (action.type === 'move' || action.type === 'resize') {
          const indices = editRange(section.indices,action,api.values().length);
          if (!indices || !api.validateRange(section,indices,action.neighborRole !== undefined ? [tool.roles[action.neighborRole].sectionId] : [])) { completed = false; break; }
          let neighbor = null, neighborIndices = null;
          if (action.neighborRole !== undefined) {
            neighbor = scope(action.neighborRole);
            if (!neighbor) { completed = false; break; }
            const adjacent = action.edge === 'left' ? neighbor.indices.at(-1) === section.indices[0]-1 : neighbor.indices[0] === section.indices.at(-1)+1;
            const remaining = action.edge === 'left' ? indices[0]-neighbor.indices[0] : neighbor.indices.at(-1)-indices.at(-1);
            if (!adjacent || remaining < 1) { completed = false; break; }
            neighborIndices = action.edge === 'left'
              ? Array.from({length:indices[0]-neighbor.indices[0]},(_,index) => neighbor.indices[0]+index)
              : Array.from({length:neighbor.indices.at(-1)-indices.at(-1)},(_,index) => indices.at(-1)+1+index);
            if (!neighborIndices.length || !api.validateRange(neighbor,neighborIndices,[section.id])) { completed = false; break; }
          }
          section.indices = indices;
          if (neighbor) neighbor.indices = neighborIndices;
          api.render();
        } else if (action.type === 'reset-position') {
          if (!api.resetPosition(section)) { completed = false; break; }
        } else if (action.type === 'lock') {
          const candidates = action.locked ? api.available(section) : section.indices.filter(index => api.locked(index));
          const index = resolveSelector(candidates,action.element,api.values());
          if (index === null) { completed = false; break; }
          api.setLocked(index,action.locked);
          api.render();
        } else { completed=false;break; }
        stepStatus='success';
        } catch (error) {
          stepStatus='error';stepResult.error=error.message;throw error;
        } finally {
          if (stopRequested && stepStatus!=='error') stepStatus='cancelled';
          api.activity?.step(action,{before:resolvedBindings,after:bindingIds(),spaces_before:resolvedSpaces,spaces_after:Object.fromEntries(spaceBindings)},stepResult,stepStatus);
        }
        await new Promise(resolve => setTimeout(resolve,500));
      }
    } catch (error) {
      outcome='error';throw error;
    } finally {
      api.hideComparison();
      playing = false;
      document.body.classList.remove('tool-playing');
      paint();
      api.afterRun();
      const finalOutcome=outcome==='error'?'error':stopRequested?'cancelled':completed?'success':'blocked';
      runtime?.outcomes?.push(finalOutcome);
      api.activity?.end(finalOutcome);
    }
    if (completed && runtime) {
      for(const [role,definition] of Object.entries(originalRoles)){
        const resolved=bindings.get(role);
        if(resolved && resolved.id!==definition.sectionId)runtime.sections.set(definition.sectionId,resolved.id);
      }
      for(const [role,id] of Object.entries(originalSpaces)){
        const resolved=spaceBindings.get(role);
        if(resolved!==undefined && resolved!==id)runtime.spaces.set(id,resolved);
      }
    }
    return completed;
  }
  function readActionTransfer(transfer) {
    const data=transfer.getData('application/x-crafted-v2-action');
    if (!data) return null;
    try {
      const tool=JSON.parse(data);
      if (!tool.roles || !Array.isArray(tool.steps) || tool.steps.length!==1 || !toolBindings(tool,api.byId,api.selectedAll?.() ?? [api.selected()].filter(Boolean),api.available)) return null;
      return tool;
    } catch { return null; }
  }
  api.surface.addEventListener('dragover',event => {
    if (!playing && !queueBusy && Array.from(event.dataTransfer.types).some(type=>['application/x-crafted-v2-tool','application/x-crafted-v2-action'].includes(type))) event.preventDefault();
  });
  api.surface.addEventListener('drop',event => {
    const data = event.dataTransfer.getData('application/x-crafted-v2-tool');
    const live = readActionTransfer(event.dataTransfer);
    if (!data && !live) return;
    event.preventDefault();
    const tool = live ?? tools[Number(data)];
    const host = api.atPoint(event.clientX,event.clientY);
    if (tool && host) run(tool);
  });
  paint();
  return {
    isBusy:()=>playing || queueBusy,
    stop(){if(playing || queueBusy)stopRequested=true;},
    addSuggestedTool(tool) {
      const selector=value=>value && (['first','last','min','max'].includes(value.kind) || (value.kind==='index' && Number.isSafeInteger(value.offset) && value.offset>=0));
      if(playing || queueBusy || !tool?.roles || !Array.isArray(tool.steps) || tool.steps.length<2 || tool.steps.length>6)return false;
      for(const step of tool.steps){
        if(!step || !Object.hasOwn(tool.roles,step.role))return false;
        if(step.type==='compare') {if(!Object.hasOwn(tool.roles,step.otherRole) || !['<','>','='].includes(step.operator) || !selector(step.left) || !selector(step.right))return false;}
        else if(step.type==='move') {if(!Number.isSafeInteger(step.delta) || !step.delta)return false;}
        else if(step.type!=='reset-position')return false;
      }
      if(!toolBindings(tool,api.byId,api.selectedAll?.() ?? [api.selected()].filter(Boolean),api.available))return false;
      api.checkpoint();
      const saved=structuredClone(tool);
      tools.push(saved);
      api.activity?.created(saved);
      if (toolSpace) toolSpace.refresh(true);
      else paint();
      return true;
    },
    capture() {
      return structuredClone({tools,queue,nextQueueId,draft,roles:[...roleById],toolSpace:toolSpace?.capture()});
    },
    restore(state) {
      if (!state) return;
      tools.splice(0,tools.length,...structuredClone(state.tools));
      queue.splice(0,queue.length,...state.queue);
      nextQueueId = state.nextQueueId;
      draft = structuredClone(state.draft) ?? (toolSpace ? newDraft() : null);
      toolSpace?.restore(state.toolSpace);
      roleById = new Map(state.roles);
      paint();
    },
    async confirmSectionDeletion(id) {
      const affected = tools.flatMap((tool,index) => referencedSectionIds(tool).includes(id) ? [{tool,index}] : []);
      const recording = draft && referencedSectionIds(draft).includes(id);
      if (!affected.length && !recording) return true;
      return new Promise(resolve => {
        const dialog = document.createElement('dialog');
        dialog.className = 'section-delete-modal';
        dialog.setAttribute('aria-labelledby','section-delete-title');
        dialog.innerHTML = `<h2 id="section-delete-title">섹션을 삭제할까요?</h2><p>관련된 툴이 있습니다.<br>이 섹션을 삭제하면 아래 툴과 실행 목록에서도 함께 삭제됩니다.</p><div class="delete-related-tools">${affected.map(({tool,index}) => `<span class="delete-tool-icon" style="--tool-color:${tool.color}" title="툴 ${index+1}">${index+1}</span>`).join('')}${recording ? '<span class="delete-recording-icon" title="진행 중인 녹화">●</span>' : ''}</div>${recording ? '<p class="delete-recording-note">진행 중인 관련 녹화도 취소됩니다.</p>' : ''}<div class="delete-dialog-actions"><button data-cancel autofocus>취소</button><button data-confirm>삭제</button></div>`;
        let settled = false;
        function finish(confirmed) {
          if (settled) return;
          settled = true;
          dialog.close();
          dialog.remove();
          resolve(confirmed);
        }
        dialog.querySelector('[data-cancel]').addEventListener('click',() => finish(false));
        dialog.querySelector('[data-confirm]').addEventListener('click',() => finish(true));
        dialog.addEventListener('cancel',event => { event.preventDefault(); finish(false); });
        dialog.addEventListener('close',() => finish(false));
        dialog.addEventListener('click',event => {
          if (event.target !== dialog) return;
          const rect = dialog.getBoundingClientRect();
          if (event.clientX < rect.left || event.clientX > rect.right || event.clientY < rect.top || event.clientY > rect.bottom) finish(false);
        });
        document.body.append(dialog);
        dialog.showModal();
      });
    },
    removeSectionTools(id) {
      const kept = [], remap = new Map();
      tools.forEach((tool,index) => {
        if (!referencedSectionIds(tool).includes(id)) { remap.set(index,kept.length); kept.push(tool); }
      });
      function retain(nodes) {
        return nodes.flatMap(node => {
          const children = retain(node.children);
          if (node.group) return children.length ? [{...node,toolIndex:children[0].toolIndex,children}] : [];
          return remap.has(node.toolIndex) ? [{...node,toolIndex:remap.get(node.toolIndex),children}] : children;
        });
      }
      const nextQueue = retain(queue);
      tools.splice(0,tools.length,...kept);
      queue.splice(0,queue.length,...nextQueue);
      if (draft && referencedSectionIds(draft).includes(id)) { draft = toolSpace ? newDraft() : null; roleById = new Map(); }
      paint();
    },
    refresh:paint,
    split(source,outputs,beforeScene) {
      if (!draft || playing || !source) return;
      add({type:'split',role:bind(source),leftRole:outputs[0] ? bind(outputs[0]) : null,rightRole:outputs[1] ? bind(outputs[1]) : null},beforeScene);
    },
    merge(sources,spaceId,beforeScene) {
      if (!draft || playing) return;
      draft.spaces ??= {};const spaceRole=String(spaceId);draft.spaces[spaceRole]=spaceId;
      const sourceRoles=sources.map(bind);
      add({type:'merge',role:sourceRoles[0],sourceRoles,spaceRole},beforeScene);
    },
    transfer(source,spaceId,element,output,beforeScene) {
      if (!draft || playing) return;
      draft.spaces ??= {};const spaceRole=String(spaceId);draft.spaces[spaceRole] ??= spaceId;
      add({type:'transfer',role:bind(source),spaceRole,element,outputRole:output ? bind(output) : null},beforeScene);
    },
    highlight(section,kind,beforeScene) {
      if (!draft || playing || !section) return;
      draft.pendingSelectors ??= {};
      draft.pendingSelectors[section.id] = {sectionId:section.id,kind};
      add({type:'highlight',role:bind(section),kind},beforeScene);
    },
    resetPosition(section,parent,beforeScene) {
      if (!draft || playing || !section) return;
      add({type:'reset-position',role:bind(section),...(parent ? {parentRole:bind(parent)} : {})},beforeScene);
    },
    range(section,before,after,edge,neighbor) {
      if (!draft || playing) return;
      const role = bind(section);
      const type = edge === 'move' ? 'move' : 'resize';
      const delta = edge === 'right' ? after.at(-1)-before.at(-1) : after[0]-before[0];
      if (delta) add({type,role,edge,delta,...(neighbor ? {neighborRole:bind(neighbor)} : {})});
    },
    compare(owners,indices,operator,semanticRefs) {
      if (!draft || playing) return;
      const values = api.values();
      const selectors = comparisonSelectors(owners,indices,values,semanticRefs,api.available,draft.pendingSelectors);
      add({type:'compare',role:bind(owners[0]),otherRole:bind(owners[1]),left:selectors[0],right:selectors[1],operator});
      owners.forEach(owner => { if (draft.pendingSelectors) delete draft.pendingSelectors[owner.id]; });
    },
    lock(section,index,locked,offset,beforeScene) {
      if (draft && !playing && section) add({type:'lock',role:bind(section),element:{kind:'index',offset},locked},beforeScene);
    }
  };
}
