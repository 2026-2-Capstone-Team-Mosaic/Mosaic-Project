import {arrayRuns,arrayRowMetrics,boundaryGaps} from './section-layout.js?v=133';
export function splitInHalf(values) {
  const middle = Math.ceil(values.length/2);
  return [values.slice(0,middle),values.slice(middle)];
}
export function relatedSpacePosition(space,width,getBounds) {
  if (!space.relation || space.kind === 'section') return null;
  const relation = space.relation;
  relation.anchors ??= {};
  for (const id of relation.sectionIds) {
    const bounds = getBounds(id);
    if (bounds) relation.anchors[id] = {...bounds};
  }
  const bounds = relation.sectionIds.map(id => relation.anchors[id]).filter(Boolean);
  if (!bounds.length) return null;
  const y = Math.max(...bounds.map(rect => rect.bottom))+(relation.offsetY ?? 82);
  if (relation.type === 'merge') {
    bounds.sort((a,b)=>a.left-b.left);
    const center = bounds.length > 1 ? (bounds[0].right+bounds.at(-1).left)/2 : (bounds[0].left+bounds[0].right)/2;
    return {x:center-width/2,y};
  }
  const center = (bounds[0].left+bounds[0].right)/2;
  const middleGap = 12;
  return {x:relation.part === 0 ? center-width-middleGap : center+middleGap,y};
}
export function resolveMergeIdentity(space,exists,nextColor) {
  if (space.kind === 'section' || space.relation?.type !== 'merge') return false;
  if (space.relation.sectionIds.some(exists)) return false;
  space.kind = 'section';
  space.sectionId = `space:${space.id}`;
  space.color = nextColor(space.relation.colors ?? []);
  return true;
}
export function createEmptySpaces(api) {
  let spaces = [],nextId = 1,splitGroups = [],nextSplitId = 1;
  const dirtySpaces = new Set();
  let floorCenters = new Map();
  const floorFrames = document.createElement('div');
  floorFrames.className = 'array-floors';
  (api.surface ?? api.root ?? document.body).append(floorFrames);
  const floorTop = level => api.floorBounds().top + level*(api.cellSize()+210);
  function arrangeFloors() {
    floorFrames.replaceChildren();
    function frame(key,bounds) {
      if(!bounds)return;
      const element=document.createElement('div');element.className='array-floor-frame';element.dataset.level=key;
      element.style.cssText=`left:${bounds.left}px;top:${bounds.top}px;width:${bounds.right-bounds.left}px;height:${bounds.bottom-bounds.top}px`;
      floorFrames.append(element);
    }
    for(const rowId of api.mainRows?.() ?? ['main'])frame(rowId,api.rowBounds(rowId));
    const rights=new Map();
    for(const space of [...spaces].filter(space=>!(space.exhausted && !space.values.length)).sort((a,b)=>(a.level-b.level)||((a.anchorX ?? a.x)-(b.anchorX ?? b.x))||a.id-b.id)) {
      space.level ??= 1;space.y=floorTop(space.level);
      const element=[...area.children].find(element=>Number(element.dataset.spaceId)===space.id);if(!element)continue;
      const size=api.cellSize(),gap=api.rowGap?.() ?? 10,tokens=space.values.length ? space.cellIds : [null];
      const center=space.anchorX ?? space.x+spaceWidth(space)/2;
      const metrics=api.layoutRow?.(space.level,tokens,center,space.id) ?? {...arrayRowMetrics(tokens.length,size,gap),gaps:[],left:center-spaceWidth(space)/2+12};
      let left=metrics.left;
      const minimum=(rights.get(space.level) ?? -Infinity)+16;
      const x=Math.max(left-12,minimum),delta=x-(left-12);
      metrics.left+=delta;metrics.center=(metrics.center ?? center)+delta;
      space.x=x;space.anchorX=metrics.center;
      element.style.left=`${x}px`;element.style.top=`${space.y}px`;element.style.width=`${metrics.width+24}px`;
      [...element.querySelectorAll('.empty-space-value')].forEach((cell,index)=>{cell.style.marginLeft=index ? `${metrics.offsets[index]-metrics.offsets[index-1]-size}px` : '0';});
      rights.set(space.level,x+metrics.width+24);
      const transfer=element.querySelector('.space-transfer-button');if(transfer)transfer.hidden=!api.canTransferTo?.(space.id);
      if(space.values.length) {
        for(const rowId of api.spaceRows?.(space.id) ?? [`floor:${space.level}`])frame(`${space.level}:${rowId}`,api.rowBounds(rowId));
      } else frame(`${space.level}:space:${space.id}`,{left:x-8,right:x+metrics.width+32,top:space.y-8,bottom:space.y+size+32});
    }
  }
  const area = document.createElement('div');
  area.className = 'empty-spaces';
  area.setAttribute('aria-label','옮겨 담을 빈 공간');
  (api.surface ?? api.root ?? document.body).append(area);
  const optionsLayer = document.createElement('div');
  optionsLayer.className = 'split-options-layer';
  (api.surface ?? api.root ?? document.body).append(optionsLayer);
  function spaceWidth(space) {
    const size = api.cellSize();
    return Math.max(1,space.values.length)*size+Math.max(0,space.values.length-1)*(api.rowGap?.() ?? 10)+24;
  }
  function finalizeSplit(group) {
    const left = spaces.find(space=>space.id===group.leftId),right = spaces.find(space=>space.id===group.rightId);
    if (!left || !right || group.done) return false;
    if ((api.sectionValues(group.sourceId)?.length ?? 0)<2) return false;
    const beforeScene=api.captureScene?.();
    const source=api.section?.(group.sourceId);
    // Retain the current anchor before extracting the source elements.
    layout();
    const center = group.anchorCenter ?? ((left.x+spaceWidth(left)+right.x)/2);
    const y = left.y;
    const positions=api.sectionCellBounds?.(group.sourceId);
    const cellIds = api.sectionCellIds?.(group.sourceId);
    const values = api.extractSection(group.sourceId);
    if (!values?.length) return false;
    const halves = splitInHalf(values);
    const firstColor = api.nextColor([group.sourceColor]);
    const secondColor = api.nextColor([group.sourceColor,firstColor]);
    [left,right].forEach((space,index)=>{
      space.values = halves[index];
      const start=index===0 ? 0 : halves[0].length;
      if(positions?.[start] && positions[start+halves[index].length-1]) space.anchorX=(positions[start].left+positions[start+halves[index].length-1].right)/2;
      space.cellIds = cellIds ? splitInHalf(cellIds)[index] : [];
      dirtySpaces.add(space.id);
      space.kind = 'section';
      space.sectionId = `space:${space.id}`;
      space.color = index === 0 ? firstColor : secondColor;
      space.y = y;
      space.exhausted = !halves[index].length;
      space.suppressRoot = !halves[index].length;
    });
    left.x = center-spaceWidth(left)-12;
    right.x = center+12;
    group.done = true;
    api.retireEmptySections?.();
    paint();
    const outputs=[left,right].map(space=>api.section?.(space.actualSectionId) ?? null);
    api.onSplit?.(source,outputs,beforeScene);
    return true;
  }
  function selectHalf(group) {
    if (!group || group.done || (api.sectionValues(group.sourceId)?.length ?? 0)<2) return;
    api.checkpoint();
    if (finalizeSplit(group)) api.render();
  }
  function cancelSplit(group) {
    if (!group || group.done) return;
    api.checkpoint();
    spaces=spaces.filter(space=>space.id!==group.leftId && space.id!==group.rightId);
    splitGroups=splitGroups.filter(item=>item.id!==group.id);
    paint();api.render?.();
    api.onSpaceChange?.('split.cancel',{source_section_id:group.sourceId,space_ids:[group.leftId,group.rightId]});
  }
  function paintSplitOptions() {
    const existing = new Map([...optionsLayer.children].map(element=>[Number(element.dataset.splitId),element]));
    const active = splitGroups.filter(group=>!group.done && api.sectionExists?.(group.sourceId));
    const ids = new Set(active.map(group=>group.id));
    for (const [id,element] of existing) if (!ids.has(id)) element.remove();
    for (const group of active) {
      const source = api.sourceBounds(group.sourceId);
      const left = spaces.find(space=>space.id===group.leftId);
      if (!source || !left) continue;
      group.anchorCenter = (source.left+source.right)/2;
      let controls = existing.get(group.id);
      if (!controls) {
        controls = document.createElement('div');
        controls.className = 'split-choices';
        controls.dataset.splitId = group.id;
        const half = document.createElement('button');
        half.textContent = '1/2';
        half.title = '반으로 분할 · 홀수는 왼쪽이 하나 더 많음';
        half.addEventListener('click',()=>selectHalf(splitGroups.find(item=>item.id===group.id)));
        controls.append(half);
        optionsLayer.append(controls);
      }
      controls.style.setProperty('--split-color',group.sourceColor);
      controls.style.left = `${group.anchorCenter}px`;
      controls.style.top = `${(source.bottom+left.y)/2-17}px`;
      controls.children[0].disabled = (api.sectionValues(group.sourceId)?.length ?? 0)<2;
    }
  }
  function canAccept(id,source) {
    const space = spaces.find(space=>space.id===id);
    if (!space || (source && space.actualSectionId===source.sectionId)) return false;
    return !splitGroups.some(group=>!group.done && (group.leftId===id || group.rightId===id));
  }

  const button = document.createElement('button');
  button.className = 'add-empty-space';
  button.title = '빈 공간 만들기';
  button.setAttribute('aria-label',button.title);
  button.innerHTML = '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="3" width="18" height="18" rx="3" stroke-dasharray="3 3"/><path d="M12 8v8m-4-4h8"/></svg>';
  document.querySelector('.recording-dock:not(.tool-dock)')?.append(button);
  let placement = null,preview = null;
  const point = event => api.point(event.clientX,event.clientY);
  function updatePreview(event) {
    if (!placement || event.pointerId !== placement.id) return;
    if (Math.hypot(event.clientX-placement.startX,event.clientY-placement.startY) < 7 && !preview) return;
    const size = api.cellSize(),width = size+24;
    const position = point(event);
    if (!preview) {
      preview = document.createElement('div');
      preview.className = 'empty-space empty-space-placement-preview';
      preview.setAttribute('aria-hidden','true');
      const placeholder = document.createElement('div');
      placeholder.className = 'empty-space-placeholder';
      preview.append(placeholder);
      (api.root ?? document.body).append(preview);
    }
    placement.x = position.x-width/2;
    placement.level = Math.max(1,Math.round((position.y-api.floorBounds().top)/(size+210)));
    placement.y = floorTop(placement.level);
    preview.style.setProperty('--space-cell-size',`${size}px`);
    preview.style.width = `${width}px`;
    preview.style.left = `${placement.x}px`;
    preview.style.top = `${placement.y}px`;
  }
  function clearPlacement() {
    preview?.remove();
    preview = null;
    placement = null;
    button.classList.remove('is-placing');
  }
  button.addEventListener('pointerdown',event => {
    if (event.button !== 0 || !event.isPrimary) return;
    placement = {id:event.pointerId,startX:event.clientX,startY:event.clientY};
    button.setPointerCapture(event.pointerId);
    button.classList.add('is-placing');
    event.preventDefault();
  });
  button.addEventListener('pointermove',updatePreview);
  button.addEventListener('pointerup',event => {
    if (!placement || event.pointerId !== placement.id) return;
    updatePreview(event);
    const target = document.elementFromPoint(event.clientX,event.clientY);
    const overUi = target?.closest('.recording-dock,.recording-run-panel,.recording-live-panel,.sorting-completion,.judgment-panel,.history-toolbar,.version-nav,.viewport-controls,.section-delete-modal');
    const valid = preview && !overUi && event.clientX >= 0 && event.clientX <= innerWidth && event.clientY >= 0 && event.clientY <= innerHeight;
    const position = {x:placement.x,y:placement.y,level:placement.level};
    clearPlacement();
    if (button.hasPointerCapture(event.pointerId)) button.releasePointerCapture(event.pointerId);
    if (!valid) return;
    api.checkpoint();
    spaces.push({id:nextId++,values:[],...position});
    paint();
    api.onSpaceChange?.('space.create',{space_id:spaces.at(-1).id});
  });
  button.addEventListener('pointercancel',clearPlacement);
  button.addEventListener('lostpointercapture',clearPlacement);
  button.addEventListener('dragstart',event => event.preventDefault());
  function flushValues() {
    if (!api.readSpace) return;
    for (const space of spaces) {
      if (dirtySpaces.has(space.id)) continue;
      const live = api.readSpace(space.id);
      if (live) {
        if (space.actualSectionId && space.values.length && !live.values.length) space.exhausted=true;
        space.values = live.values;space.cellIds=live.cellIds;
      }
    }
  }
  function paint(restoring = false) {
    api.settleLayout?.();
    // Read source geometry while every old cell is still attached.
    const sourceBounds=new Map();
    for (const space of spaces) for (const id of space.relation?.sectionIds ?? []) {
      if (!restoring && !sourceBounds.has(id)) sourceBounds.set(id,api.sourceBounds?.(id));
    }
    flushValues();
    const existing = new Map([...area.children].map(element => [Number(element.dataset.spaceId),element]));
    const size = api.cellSize();
    area.style.setProperty('--space-cell-size',`${size}px`);
    const ids = new Set(spaces.map(space => space.id));
    for (const [id,element] of existing) if (!ids.has(id)) element.remove();
    for (const space of spaces) {
      const element = existing.get(space.id) ?? document.createElement('div');
      const linkedMerge = space.relation?.type === 'merge' && space.kind !== 'section';
      element.className = 'empty-space' + (linkedMerge ? ' is-merge-linked' : '') + (space.kind === 'section' ? ' is-standalone-section' : '') + (space.relation?.type === 'split' ? ' is-split-space' : '');
      if (space.values.length) space.exhausted=false;
      element.hidden=Boolean(space.exhausted && !space.values.length);
      element.dataset.spaceKind = space.kind ?? 'space';
      element.classList.toggle('has-live-section',Boolean(space.actualSectionId && !space.suppressRoot));
      element.classList.toggle('is-unsectioned',Boolean(space.suppressRoot));
      if (linkedMerge) {
        element.style.setProperty('--merge-first',space.relation.colors?.[0] ?? '#f3bf25');
        element.style.setProperty('--merge-second',space.relation.colors?.[1] ?? '#7faaff');
      }
      if (space.color) element.style.setProperty('--space-color',space.color);
      else if (space.relation?.type === 'split') element.style.setProperty('--space-color',space.relation.colors?.[0] ?? '#61758c');
      element.dataset.spaceId = space.id;
      space.level ??= 1;
      element.dataset.level = space.level;
      element.setAttribute('aria-label',`공간 ${space.id}, 요소 ${space.values.length}개`);
      const width = spaceWidth(space);
      if (!restoring && api.sourceBounds) Object.assign(space,relatedSpacePosition(space,width,id=>sourceBounds.get(id)) ?? {});
      element.style.width = `${width}px`;
      element.style.gap = space.values.length ? '0' : '10px';
      element.style.left = `${space.x ?? innerWidth/2-(size+24)/2}px`;
      element.style.top = `${space.y ?? innerHeight/2+145}px`;
      element.replaceChildren();
      if (!space.values.length) {
        const placeholder = document.createElement('div');
        placeholder.className = 'empty-space-placeholder';
        placeholder.setAttribute('aria-hidden','true');
        element.append(placeholder);
      } else for (const [index,value] of space.values.entries()) {
        space.cellIds ??= [];
        if (!space.cellIds[index]) space.cellIds[index] = api.allocateCellId?.() ?? `space:${space.id}:${index}`;
        const cell = document.createElement('div');
        cell.className = 'empty-space-value';
        cell.tabIndex = 0;
        cell.dataset.cellId = space.cellIds[index];
        cell.dataset.rowId = `floor:${space.level}`;
        cell.dataset.spaceId = space.id;
        cell.textContent = value;
        element.append(cell);
      }
      const transfer=document.createElement('button');
      transfer.className='space-transfer-button';
      transfer.setAttribute('aria-label','선택한 섹션에서 요소 가져오기');
      transfer.title='선택한 섹션에서 요소 가져오기';
      transfer.innerHTML='<svg viewBox="0 0 24 24"><path d="M12 3v12m-5-5 5 5 5-5M4 15v5h16v-5"/></svg>';
      transfer.addEventListener('click',()=>api.requestTransfer?.(space.id));
      element.append(transfer);
      space.slotIds ??= [];
      for(const token of space.cellIds ?? [])if(!space.slotIds.includes(token))space.slotIds.push(token);
      for(const run of arrayRuns(space.cellIds ?? [],space.slotIds)) {
        for(const cell of element.querySelectorAll('.empty-space-value'))if(run.includes(cell.dataset.cellId))cell.dataset.rowId=`floor:${space.level}:space:${space.id}:run:${run[0]}`;
      }
      if (element.parentElement !== area) area.append(element);
    }
    dirtySpaces.clear();
    api.registerSpaces?.(spaces,[...area.children]);
    arrangeFloors();
    paintSplitOptions();
  }
  function layout() {
    if (!api.sourceBounds) return;
    const size = api.cellSize();
    area.style.setProperty('--space-cell-size',`${size}px`);
    for (const space of spaces) {
      const element = [...area.children].find(element => Number(element.dataset.spaceId) === space.id);
      if (!element) continue;
      const width = spaceWidth(space);
      element.style.width=`${width}px`;
      const position = relatedSpacePosition(space,width,api.sourceBounds);
      if (position) Object.assign(space,position);
      element.style.left = `${space.x}px`;
      element.style.top = `${space.y}px`;
    }
    arrangeFloors();
    paintSplitOptions();
  }
  function atPoint(x,y) {
    const element = [...area.children].find(element => {
      if (element.hidden) return false;
      const rect = api.rect(element);
      return x>=rect.left && x<=rect.right && y>=rect.top && y<=rect.bottom;
    });
    return element ? Number(element.dataset.spaceId) : null;
  }
  function syncSources() {
    if (!api.sectionExists) return;
    let changed = false;
    for (const space of spaces) if (resolveMergeIdentity(space,api.sectionExists,api.nextColor)) changed = true;
    if (changed) paint();
  }
  return {
    atPoint,
    cancelPendingSplits() {
      const pending=splitGroups.filter(group=>!group.done);
      for (const group of pending) cancelSplit(group);
      return pending.length>0;
    },
    hasPendingSplit:id=>splitGroups.some(group=>group.sourceId===id && !group.done),
    layout,
    elements:()=>[...area.children],
    syncSources,
    createRelated(mode,sources,positions) {
      api.checkpoint();
      const beforeScene=api.captureScene?.();
      const initialBounds = sources.map(section => api.sourceBounds?.(section.id)).filter(Boolean);
      const offsetY = initialBounds.length ? positions[0].y-Math.max(...initialBounds.map(bounds => bounds.bottom)) : 82;
      const level = Math.max(...sources.map(section=>api.sectionLevel(section.id)))+1;
      const created = positions.map((position,part) => ({id:nextId++,values:[],...position,level,
        relation:{type:mode,sectionIds:sources.map(section => section.id),colors:sources.map(section => section.color),part,offsetY}}));
      spaces.push(...created);
      if (mode === 'split') splitGroups.push({id:nextSplitId++,sourceId:sources[0].id,sourceColor:sources[0].color,leftId:created[0].id,rightId:created[1].id,done:false});
      paint();
      if (mode==='merge') api.onMerge?.(sources,created[0].id,beforeScene);
      else api.onSpaceChange?.('split.prepare',{source_section_id:sources[0].id,space_ids:created.map(space=>space.id)});
      api.render?.();
      return created;
    },
    highlight(id) { for (const element of area.children) element.classList.toggle('is-drop-target',Number(element.dataset.spaceId) === id); },
    canAccept,
    removeSection(id) {
      const space=spaces.find(space=>space.actualSectionId===id);
      if (space) {
        // Removing an outline keeps the row's values and its resolved split placement.
        space.suppressRoot=true;
        space.kind='section';
        delete space.actualSectionId;
        const element=[...area.children].find(element=>Number(element.dataset.spaceId)===space.id);
        element?.classList.remove('has-live-section','is-merge-linked');
        element?.classList.add('is-unsectioned','is-standalone-section');
      }
    },
    addValue(id,value,source,cellId) {
      const space=spaces.find(item=>item.id===id);
      if (!space || !canAccept(id,source)) return false;
      flushValues();
      space.values.push(value);
      space.cellIds ??= [];
      space.cellIds.push(cellId ?? api.allocateCellId?.() ?? `space:${space.id}:${space.values.length-1}`);
      dirtySpaces.add(space.id);
      paint();return true;
    },
    finishDrop() { api.retireEmptySections?.(); },
    space:id=>spaces.find(space=>space.id===id),
    split(source) {
      if (!source || (api.sectionValues(source.id)?.length ?? 0)<2) return null;
      const pending=splitGroups.find(group=>group.sourceId===source.id && !group.done);
      if (!pending) {
        const bounds=api.sourceBounds(source.id),width=api.cellSize()+24,center=(bounds.left+bounds.right)/2;
        this.createRelated('split',[source],[{x:center-width-12,y:bounds.bottom+88},{x:center+12,y:bounds.bottom+88}]);
      }
      const group=splitGroups.find(group=>group.sourceId===source.id && !group.done);
      if (!finalizeSplit(group)) return null;
      api.render?.();
      return [group.leftId,group.rightId].map(id=>api.section?.(spaces.find(space=>space.id===id)?.actualSectionId) ?? null);
    },
    refresh:paint,
    capture:() => { flushValues();return structuredClone({spaces,nextId,splitGroups,nextSplitId,floorCenters:[...floorCenters]}); },
    restore(state) { floorCenters=new Map(state?.floorCenters ?? []);spaces=structuredClone(state?.spaces ?? []);nextId=Math.max(nextId,state?.nextId ?? 1);splitGroups=structuredClone(state?.splitGroups ?? []);nextSplitId=Math.max(nextSplitId,state?.nextSplitId ?? 1);spaces.forEach(space=>dirtySpaces.add(space.id));paint(true); },
    paint
  };
}
