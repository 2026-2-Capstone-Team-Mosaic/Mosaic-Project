import {bindWarehouse} from './warehouse.js';
import {captureActivityState,createWorkbenchActivity} from './activity.js?v=160';
import {createViewport} from './viewport.js?v=181';
import {createEmptySpaces} from './empty-spaces.js?v=180';
import {arrayRuns,layoutArrayRow,arrayRowMetrics,boundaryGaps,sectionVisualBounds,anchorOffsetAtIndex,offsetForAnchor} from './section-layout.js?v=133';
import {rememberOrigin,positionInParent,validSectionRange,sectionDomain,resetOneSection,followParentChanges,projectSectionRanges} from './section-hierarchy.js?v=93';
import {createRecorder,toolBindings,availableIndices,recordElementSelector,resolveSelector,editRange} from './recording.js?v=180';
// Version 2 has its own state and no dependency on the Version 1 crafting engine.
const main = document.querySelector('main');
const viewport = createViewport(main);
const world = viewport.world;
const worldRect = element => viewport.rect(element);
const pointerPoint = event => viewport.eventPoint(event);
const mainCells = [...document.querySelectorAll('.array li')];
const cells = [...mainCells];
let nextCellId = 1,restoringRegistry = false;
for (const cell of cells) { cell.dataset.cellId = `cell:${nextCellId++}`;cell.dataset.rowId='main'; }
let mainSlots=mainCells.map(cell=>cell.dataset.cellId);
const layer = document.querySelector('#selection-layer');
const resetGuide = document.createElement('div');
resetGuide.className = 'section-reset-guide';
resetGuide.hidden = true;
resetGuide.setAttribute('aria-hidden','true');
main.append(resetGuide);
const pairedSpaceActions = document.createElement('div');
pairedSpaceActions.className = 'section-space-actions';
pairedSpaceActions.tabIndex = 0;
pairedSpaceActions.setAttribute('aria-label','병합 메뉴');
pairedSpaceActions.hidden = true;
main.append(pairedSpaceActions);
const spaceActionIcon = '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="3" width="18" height="18" rx="3" stroke-dasharray="3 3"/><path d="M12 8v8m-4-4h8"/></svg>';
function makeSpaceAction(mode,ids) {
  const button = document.createElement('button');
  button.className = 'section-space-create';
  button.dataset.createSpace = mode;
  button.dataset.sourceSections = ids.join(',');
  button.innerHTML = spaceActionIcon;
  button.title = mode === 'merge' ? '두 섹션을 위한 병합 공간 만들기' : '분할 공간 두 개 만들기';
  button.setAttribute('aria-label',button.title);
  return button;
}
function makeComparisonAction(ids) {
  const button = document.createElement('button');
  button.className = 'section-space-create';
  button.setAttribute('aria-label','비교 및 교환');
  button.title = '비교 및 교환';
  button.innerHTML = '<svg viewBox="0 0 24 24"><path d="M4 7h16m-4-4 4 4-4 4M20 17H4m4-4-4 4 4 4"/></svg>';
  button.addEventListener('click',()=>openSectionComparison(ids));
  return button;
}
function toggleSectionSelection(section) {
  if (!section) return;
  if (!selected.has(section.id) && selected.size >= 2) return;
  checkpoint();
  if (selected.has(section.id)) selected.delete(section.id);
  else {
    section.anchorOffset = anchorOffsetAtIndex(arrayOffset,spacing,section.indices[0]);
    selected.add(section.id);
  }
  render();
  logUser(selected.has(section.id)?'section.select':'section.deselect',{section_id:section.id});
}

const marquee = document.querySelector('#marquee');
const dragPreview = document.createElement('div');
dragPreview.className = 'selection-box is-selected drag-preview';
dragPreview.hidden = true;
world.append(dragPreview);
const colors = ['#f3bf25', '#7faaff', '#c5a3ff', '#65dfa9', '#ff91b0', '#68dcec'];
let sections = [];
let lockedIndices = new Set();
let extremaHighlight = null;
let nextDragSemantics = {};
const extremaSelections = new Map();
let selected = new Set();
let nextId = 1;
let colorIndex = 0;
let gesture = null;
let emptySpaces = null;
let activity = null;
function activityState() {
  return captureActivityState({cells,sections,lockedIndices,selected,spaces:emptySpaces?.capture()});
}
const collectedTools = [];
function logUser(type,params = {},result = {},options = {}) {
  const event = activity?.user(type,params,result,options);
  for (const tool of collectedTools.splice(0)) activity?.user('tool.create',{tool});
  return event;
}
function comparisonEvidence(owners,pair,operator,refs) {
  const values=cells.map(cell=>Number(cell.textContent));
  const targets=owners.map((owner,offset)=>({section_id:owner.id,element_id:cells[pair[offset]].dataset.cellId,
    available:availableIndices(owner.indices,lockedIndices),
    selector:recordElementSelector({...owner,indices:availableIndices(owner.indices,lockedIndices)},pair[offset],values,(Array.isArray(refs) ? refs[offset] : refs?.[pair[offset]]) ?? {sectionId:owner.id,kind:extremaSelections.get(owner.id)})}));
  const [left,right]=pair.map(index=>values[index]);
  return logUser('compare',{targets,operator},{left_value:left,right_value:right,relation:left<right?'less':left>right?'greater':'equal',matches:operator==='<'?left<right:operator==='>'?left>right:left===right});
}
let previousSectionRanges = new Map();
const rowLayouts = new Map();
let sceneTopology = null;
const past = [];
const future = [];
const toolbar = document.querySelector('.history-toolbar');
function rowIndices(rowId) {
  return cells.flatMap((cell,index)=>cell.dataset.rowId===rowId ? [index] : []);
}
function rebuildRegistry(elements = emptySpaces?.elements() ?? [],spaceModels = []) {
  const oldIds = cells.map(cell=>cell.dataset.cellId);
  const wholeRows = new Set(sections.filter(section=>section.spaceRoot && section.indices.join(',')===cells.flatMap((cell,index)=>Number(cell.dataset.spaceId)===section.spaceId ? [index]:[]).join(',')).map(section=>section.id));
  const ordered=[...elements].sort((a,b)=>Number(a.dataset.level)-Number(b.dataset.level) || parseFloat(a.style.left)-parseFloat(b.style.left));
  for (const run of arrayRuns(mainCells.map(cell=>cell.dataset.cellId),mainSlots)) {
    for (const cell of mainCells.filter(cell=>run.includes(cell.dataset.cellId))) cell.dataset.rowId=`main:${run[0]}`;
  }
  const all = [...mainCells,...ordered.flatMap(element=>[...element.querySelectorAll('.empty-space-value')])];
  const indices = new Map(all.map((cell,index)=>[cell.dataset.cellId,index]));
  const remap = positions=>positions.flatMap(index=>indices.has(oldIds[index]) ? [indices.get(oldIds[index])] : []);
  if (!restoringRegistry) {
    sections.forEach(section=>{section.indices=remap(section.indices);});
    lockedIndices = new Set(remap([...lockedIndices]));
  }
  cells.splice(0,cells.length,...all);
  for (const section of [...sections]) {
    const groups=new Map();
    for (const index of section.indices) {
      const rowId=cells[index]?.dataset.rowId;if(!rowId)continue;
      if(!groups.has(rowId))groups.set(rowId,[]);groups.get(rowId).push(index);
    }
    let first=true;
    for (const [rowId,scope] of groups) {
      const part=first ? section : {...section,id:nextId++,splitFromId:section.id};
      part.indices=scope;part.rowId=rowId;part.rowIndices=rowIndices(rowId);
      if(!first){part.parentId=null;part.origin=rememberOrigin(scope,null,lockedIndices,cells.length,part.rowIndices);part.placement={...part.origin};sections.push(part);}
      first=false;
    }
    if (!groups.size) section.rowIndices=rowIndices(section.rowId ?? 'main');
  }
  for(const section of sections) {
    const parent=sections.find(item=>item.id===section.parentId);
    if(parent && parent.rowId!==section.rowId) {
      section.parentId=sections.find(item=>item.splitFromId===parent.id && item.rowId===section.rowId)?.id ?? null;
      section.origin=rememberOrigin(section.indices,sections.find(item=>item.id===section.parentId),lockedIndices,cells.length,section.rowIndices);
      section.placement={...section.origin};
    }
  }
  for (const space of spaceModels) {
    const stored=cells.flatMap((cell,index)=>Number(cell.dataset.spaceId)===space.id ? [index]:[]);
    const rowId=cells[stored[0]]?.dataset.rowId ?? `floor:${space.level}:space:${space.id}`;
    const scope=stored.filter(index=>cells[index].dataset.rowId===rowId);
    const rowScope=rowIndices(rowId);
    let section=sections.find(section=>section.id===space.actualSectionId) ?? sections.find(section=>section.spaceId===space.id && section.rowId===rowId && section.spaceRoot);
    if(section)space.actualSectionId=section.id;
    if (!section && scope.length && !space.suppressRoot) {
      const color=space.color ?? space.relation?.colors?.[0] ?? colors[colorIndex++ % colors.length];
      section={id:nextId++,indices:[...scope],rowIndices:[...rowScope],rowId,spaceId:space.id,spaceRoot:true,
        color,parentId:null,origin:{root:true,edge:'left',offset:0},placement:{edge:'left',offset:0},anchorOffset:0,
        linkedMerge:space.relation?.type==='merge' && space.kind!=='section'};
      space.actualSectionId=section.id;
      section.origin=rememberOrigin(scope,null,lockedIndices,cells.length,rowScope);
      section.placement={...section.origin};
      sections.push(section);
    }
    if (section) {
      section.color=space.color ?? space.relation?.colors?.[0] ?? section.color;
      section.linkedMerge=space.relation?.type==='merge' && space.kind!=='section';
      if (wholeRows.has(section.id)) section.indices=[...scope];
      section.rowId=rowId;
      section.rowIndices=[...rowScope];
    }
    const element=elements.find(element=>Number(element.dataset.spaceId)===space.id);
    element?.classList.toggle('has-live-section',Boolean(section?.indices.length && !space.suppressRoot));
  }
  previousSectionRanges = new Map(sections.map(section=>[section.id,[...section.indices]]));
}
function syncArrayValues(values,ids = []) {
  const array=document.querySelector('.array');
  array.replaceChildren();
  mainCells.splice(0,mainCells.length,...values.map((value,index)=>{
    const cell=document.createElement('li');cell.tabIndex=0;cell.textContent=value;
    cell.dataset.cellId=ids[index] ?? `cell:${nextCellId++}`;cell.dataset.rowId='main';
    array.append(cell);return cell;
  }));
  if (restoringRegistry) cells.splice(0,cells.length,...mainCells);
  else rebuildRegistry();
}
function detachCells(tokens) {
  const removed=new Set(tokens);
  for (const cell of cells) if (removed.has(cell.dataset.cellId)) cell.remove();
  mainCells.splice(0,mainCells.length,...mainCells.filter(cell=>!removed.has(cell.dataset.cellId)));
  rebuildRegistry();
  extremaHighlight=null;extremaSelections.clear();
  spacing=Array(Math.max(0,mainCells.length-1)).fill(0);
}
function extractSectionValues(id) {
  const section=sections.find(section=>section.id===id);
  if (!section) return [];
  const indices=availableIndices(section.indices,lockedIndices);
  const values=indices.map(index=>Number(cells[index].textContent));
  detachCells(indices.map(index=>cells[index].dataset.cellId));
  return values;
}
function replaceSlotToken(slots, previous, next) {
  const index = slots.indexOf(previous);
  const vacant = slots.indexOf(next);
  if (vacant !== -1) slots[vacant] = null;
  slots[index] = next;
}
function moveToEmptySpace(index,spaceId,sourceSectionId = null,selector = null) {
  const owner=sections.find(section=>selected.has(section.id) && (sourceSectionId === null || section.id===sourceSectionId) && section.indices.includes(index));
  if (!owner || lockedIndices.has(index)) return;
  const source={sectionId:owner.id,color:owner.color};
  if (!emptySpaces.canAccept(spaceId,source)) return;
  checkpoint();
  const beforeScene=captureScene();
  const element=selector ?? {kind:'index',offset:availableIndices(owner.indices,lockedIndices).indexOf(index)};
  const sourceCell=cells[index];
  const token=sourceCell.dataset.cellId,value=Number(sourceCell.textContent);
  if (!emptySpaces.addValue(spaceId,value,source)) return;
  detachCells([token]);
  // Adopt the original identity only after removing its source slot.
  const space=emptySpaces.space(spaceId),temporaryId=space.cellIds.at(-1);
  const movedCell=cells.find(cell=>cell.dataset.cellId===temporaryId);
  movedCell.dataset.cellId=token;
  space.cellIds[space.cellIds.length-1]=token;
  if (space.slotIds) replaceSlotToken(space.slotIds,temporaryId,token);
  emptySpaces.finishDrop(spaceId);
  emptySpaces.refresh();
  const output=sections.find(section=>section.id===emptySpaces.space(spaceId)?.actualSectionId) ?? null;
  recorder.transfer(owner,spaceId,element,output,beforeScene);
  if (!selected.size && output) focusSection(output);
  render();
  logUser('transfer',{source_section_id:source.sectionId,destination_space_id:spaceId,target:{element_id:token,selector:element}},{output_section_id:output?.id ?? null});
  return output;
}
function retireEmptySections() {
  const retired=sections.filter(section=>!section.indices.length).map(section=>section.id);
  sections=sections.filter(section=>section.indices.length);
  for (const id of retired) {selected.delete(id);extremaSelections.delete(id);previousSectionRanges.delete(id);}
  for (const section of sections) if (retired.includes(section.parentId)) {
    section.parentId=null;section.origin=rememberOrigin(section.indices,null,lockedIndices,cells.length,section.rowIndices);section.placement={...section.origin};
  }
}
function captureScene() {
  return structuredClone({activityHead:activity?.head() ?? 0,sections,selected:[...selected],lockedIndices:[...lockedIndices],extremaHighlight,
    extremaSelections:[...extremaSelections],nextDragSemantics,nextId,colorIndex,nextCellId,mainValues:mainCells.map(cell=>cell.textContent),mainCellIds:mainCells.map(cell=>cell.dataset.cellId),mainSlots,spacing,arrayOffset,rowLayouts:[...rowLayouts],emptySpaces:emptySpaces?.capture(),values:cells.map(cell => cell.textContent)});
}
function restoreScene(state) {
  closeSwapComparison();
  clearDrag();
  rowLayouts.clear();
  for (const [id,row] of state.rowLayouts ?? []) rowLayouts.set(id,structuredClone(row));
  restoringRegistry = true;
  sections = structuredClone(state.sections);
  selected = new Set(state.selected);
  lockedIndices = new Set(state.lockedIndices);
  extremaHighlight = structuredClone(state.extremaHighlight);
  extremaSelections.clear();
  for (const [id,kind] of state.extremaSelections) extremaSelections.set(id,kind);
  nextDragSemantics = structuredClone(state.nextDragSemantics);
  nextId = Math.max(nextId,state.nextId);
  colorIndex = state.colorIndex;
  spacing = [...state.spacing];
  arrayOffset = state.arrayOffset;
  nextCellId=Math.max(nextCellId,state.nextCellId ?? nextCellId);
  mainSlots = [...(state.mainSlots ?? mainSlots)];
  syncArrayValues(state.mainValues ?? state.values,state.mainCellIds);
  emptySpaces?.restore(state.emptySpaces);
  restoringRegistry = false;
  previousSectionRanges = new Map(sections.map(section => [section.id,[...section.indices]]));
  render(false);
}
function snapshot() {
  return structuredClone({activityHead:activity?.head() ?? 0,sections, selected:[...selected], lockedIndices:[...lockedIndices], nextId, colorIndex, nextCellId,mainValues:mainCells.map(cell=>cell.textContent),mainCellIds:mainCells.map(cell=>cell.dataset.cellId),mainSlots,spacing, arrayOffset, recorderState:recorder.capture(),rowLayouts:[...rowLayouts],emptySpaces:emptySpaces?.capture(), values:cells.map(cell => cell.textContent)});
}
function refreshHistory() {
  toolbar.querySelector('[data-history="undo"]').disabled = !past.length;
  toolbar.querySelector('[data-history="redo"]').disabled = !future.length;
}
function checkpoint() {
  past.push(snapshot());
  if (past.length > 100) past.shift();
  future.length = 0;
  refreshHistory();
}
function restore(state) {
  clearDrag();
  rowLayouts.clear();
  for (const [id,row] of state.rowLayouts ?? []) rowLayouts.set(id,structuredClone(row));
  restoringRegistry = true;
  sections = structuredClone(state.sections);
  selected = new Set(state.selected);
  lockedIndices = new Set(state.lockedIndices ?? []);
  extremaHighlight = null;
  extremaSelections.clear();
  nextCellId=Math.max(nextCellId,state.nextCellId ?? nextCellId);
  mainSlots = [...(state.mainSlots ?? mainSlots)];
  syncArrayValues(state.mainValues ?? state.values,state.mainCellIds);
  emptySpaces?.restore(state.emptySpaces);
  restoringRegistry = false;
  nextId = Math.max(nextId,state.nextId);
  colorIndex = state.colorIndex;
  spacing = [...state.spacing];
  arrayOffset = state.arrayOffset;
  recorder.restore(state.recorderState);
  previousSectionRanges = new Map(sections.map(section => [section.id,[...section.indices]]));
  render(false);
  refreshHistory();
}
function undo() {
  if (!past.length) return;
  future.push(snapshot());
  const state=past.pop();
  restore(state);
  activity?.history('history.undo',state.activityHead ?? 0);
}
function redo() {
  if (!future.length) return;
  past.push(snapshot());
  const state=future.pop();
  restore(state);
  activity?.history('history.redo',state.activityHead ?? 0);
}
function deselect() {
  if (!selected.size) return;
  checkpoint();
  selected.clear();
  render();
  logUser('section.deselect');
}
toolbar.addEventListener('click', event => {
  const button = event.target.closest('[data-history]');
  if (!button || button.disabled) return;
  if (button.dataset.history === 'undo') undo();
  if (button.dataset.history === 'redo') redo();
  if (button.dataset.history === 'reset') {

    location.reload();
  }
});
document.addEventListener('keydown', event => {
  if (!(event.ctrlKey || event.metaKey) || event.altKey || event.target.closest('input,textarea,[contenteditable="true"]')) return;
  if (event.key.toLowerCase() === 'z') {
    event.preventDefault();
    event.shiftKey ? redo() : undo();
  } else if (event.ctrlKey && event.key.toLowerCase() === 'y') {
    event.preventDefault();
    redo();
  }
});
const array = document.querySelector('.array');
let spacing = Array(mainCells.length-1).fill(0);
let arrayOffset = 0;
function displayedIndices(section) {
  if (gesture?.projectedRanges?.[section.id]) return gesture.projectedRanges[section.id];
  if (gesture?.previewSections?.[section.id]) return gesture.previewSections[section.id];
  return ['resize','move-section'].includes(gesture?.mode) && gesture.sectionId === section.id ? gesture.previewIndices : section.indices;
}
function applySpacing() {
  const compact = innerWidth <= 600;
  const baseWidth = Math.min(744,Math.max(240,innerWidth-40));
  const gap = compact ? 6 : 10;
  const inset = compact ? 16 : 24;
  const cellWidth = (baseWidth-inset-gap*5)/6;
  const metrics=arrayRowMetrics(mainCells.length,cellWidth,gap,spacing);
  const tracks = [];
  mainCells.forEach((cell,index) => {
    tracks.push(`${cellWidth}px`);
    cell.style.gridColumn = String(index*2+1);
    if (index < spacing.length) tracks.push(`${gap+spacing[index]}px`);
  });
  array.style.gap = '0';
  array.style.gridTemplateColumns = tracks.join(' ');
  array.hidden = false;
  array.style.setProperty('--cell-size',`${cellWidth}px`);
  array.style.width = `${mainCells.length ? inset+metrics.width : baseWidth}px`;
  array.style.transform = `translateX(${arrayOffset}px)`;
}
function focusSection(section) {
  if (!selected.has(section.id) || selected.size !== 1) {
    section.anchorOffset = anchorOffsetAtIndex(arrayOffset,spacing,section.indices[0]);
  }
  selected = new Set([section.id]);
}
function placeRow(rowId,tokens,center) {
  const positions=new Map(tokens.map((token,index)=>[token,index]).filter(([token])=>token));
  const views=sections.filter(section=>section.rowId===rowId || section.rowId?.startsWith(rowId+':')).map(section=>({...section,indices:displayedIndices(section).flatMap(index=>{
    const local=positions.get(cells[index]?.dataset.cellId);
    return local===undefined ? [] : [local];
  })})).filter(section=>section.indices.length);
  const active=views.find(section=>selected.has(section.id));
  const compact=innerWidth<=600,gap=compact ? 6 : 10;
  const cellSize=(Math.min(744,Math.max(240,innerWidth-40))-(compact ? 16 : 24)-gap*5)/6;
  const result=layoutArrayRow({count:tokens.length,cellSize,gap,sections:views,center,tokens,
    previous:rowLayouts.get(rowId),anchorIndex:active?.indices[0] ?? -1});
  rowLayouts.set(rowId,result);
  return result;
}
function updateSpacing() {
  const row=placeRow('main',mainCells.map(cell=>cell.dataset.cellId),innerWidth/2+arrayOffset);
  spacing=row.gaps;
  arrayOffset=row.center-innerWidth/2;
  applySpacing();
}
function render(anchorSelection = true) {
  emptySpaces?.syncSources();
  followParentChanges(sections,lockedIndices,previousSectionRanges);
  previousSectionRanges = new Map(sections.map(section => [section.id,[...section.indices]]));
  const floorFrames = [...main.querySelectorAll('.array-floor-frame')];
  const floorRects = new Map(floorFrames.map(frame=>[frame.dataset.level,worldRect(frame)]));
  floorFrames.forEach(frame=>frame.getAnimations().forEach(animation=>animation.cancel()));
  const cellRects = cells.map(cell => worldRect(cell));
  const spaceElements = emptySpaces?.elements() ?? [];
  const spaceRects = new Map(spaceElements.map(element => [Number(element.dataset.spaceId),worldRect(element)]));
  spaceElements.forEach(element => element.getAnimations().filter(animation => animation.id === 'space-layout').forEach(animation => animation.cancel()));
  const previousGuideSection = resetGuide.dataset.sectionId;
  const previousGuide = resetGuide.hidden ? null : worldRect(resetGuide);
  resetGuide.getAnimations().forEach(animation => animation.cancel());
  const boxRects = new Map([...layer.children].map(box => [Number(box.dataset.sectionId),worldRect(box)]));
  // Capture the current visible frame, then drive cells and outlines with one clock.
  [...cells,...layer.children].forEach(element => element.getAnimations().forEach(animation => animation.cancel()));
  updateSpacing();
  emptySpaces?.layout();
  renderSections();
  recorder.refresh();
  const visibleSpaces=(emptySpaces?.elements() ?? []).filter(element=>!element.hidden);
  const topology=JSON.stringify([innerWidth,cells.map(cell=>[cell.dataset.rowId,cell.dataset.cellId]),visibleSpaces.map(element=>[element.dataset.spaceId,element.querySelectorAll('.empty-space-value').length])]);
  let sceneAnimation=null;
  if (topology!==sceneTopology) {
    sceneTopology=topology;
    sceneAnimation=viewport.centerScene([...main.querySelectorAll('.array-floor-frame')].map(worldRect));
  }
  if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
  const timing = {duration:180,easing:'cubic-bezier(.22,.7,.25,1)',fill:'none'};
  const animations = sceneAnimation ? [sceneAnimation] : [];
  if (gesture?.mode !== 'resize') {
    main.querySelectorAll('.array-floor-frame').forEach(frame=>{
      const from=floorRects.get(frame.dataset.level),to=worldRect(frame);
      if (!from || Math.abs(from.left-to.left)+Math.abs(from.top-to.top)+Math.abs(from.width-to.width)+Math.abs(from.height-to.height)<.1) return;
      animations.push(frame.animate([
        {left:`${from.left}px`,top:`${from.top}px`,width:`${from.width}px`,height:`${from.height}px`},
        {left:`${to.left}px`,top:`${to.top}px`,width:`${to.width}px`,height:`${to.height}px`}
      ],timing));
    });
  }
  cells.forEach((cell,index) => {
    const from = cellRects[index], to = worldRect(cell);
    let dx=from.left-to.left,dy=from.top-to.top;
    const space=cell.closest('.empty-space');
    if (space && gesture?.mode !== 'resize') {
      const before=spaceRects.get(Number(space.dataset.spaceId)),after=worldRect(space);
      if (before) { dx-=before.left-after.left;dy-=before.top-after.top; }
    }
    if (Math.abs(dx)+Math.abs(dy) < 0.1) return;
    animations.push(cell.animate([
      {transform:`translate(${dx}px,${dy}px)`},
      {transform:'translate(0,0)'}
    ],timing));
  });
  [...layer.children].forEach(box => {
    const id = Number(box.dataset.sectionId);
    if (gesture?.mode === 'resize') return;
    const from = boxRects.get(id);
    if (!from) return;
    const to = worldRect(box);
    if (Math.abs(from.left-to.left)+Math.abs(from.top-to.top)+Math.abs(from.width-to.width)+Math.abs(from.height-to.height)<0.1) return;
    animations.push(box.animate([
      {left:`${from.left}px`,top:`${from.top}px`,width:`${from.width}px`,height:`${from.height}px`},
      {left:`${to.left}px`,top:`${to.top}px`,width:`${to.width}px`,height:`${to.height}px`}
    ],timing));
  });
  if (previousGuide && !resetGuide.hidden && previousGuideSection === resetGuide.dataset.sectionId && gesture?.mode !== 'resize') {
    const to = worldRect(resetGuide);
    if (Math.abs(previousGuide.left-to.left)+Math.abs(previousGuide.top-to.top)+Math.abs(previousGuide.width-to.width)+Math.abs(previousGuide.height-to.height) > .1) {
      animations.push(resetGuide.animate([
        {left:`${previousGuide.left}px`,top:`${previousGuide.top}px`,width:`${previousGuide.width}px`,height:`${previousGuide.height}px`},
        {left:`${to.left}px`,top:`${to.top}px`,width:`${to.width}px`,height:`${to.height}px`}
      ],timing));
    }
  }
  if (gesture?.mode !== 'resize') {
    for (const element of emptySpaces?.elements() ?? []) {
      const from = spaceRects.get(Number(element.dataset.spaceId)),to = worldRect(element);
      if (!from || Math.abs(from.left-to.left)+Math.abs(from.top-to.top)+Math.abs(from.width-to.width)+Math.abs(from.height-to.height)<.1) continue;
      const animation = element.animate([
        {left:`${from.left}px`,top:`${from.top}px`,width:`${from.width}px`,height:`${from.height}px`},
        {left:`${to.left}px`,top:`${to.top}px`,width:`${to.width}px`,height:`${to.height}px`}
      ],timing);
      animation.id = 'space-layout';
      animations.push(animation);
    }
  }
  if (animations.length) {
    const start = document.timeline.currentTime;
    animations.forEach(animation => { animation.startTime = start; });
  }
}
function renderSections() {
  const visualSections = sections.filter(section => displayedIndices(section).length).map(section => ({...section,indices:[...displayedIndices(section)]}));
  const cellRects = cells.map(cell => worldRect(cell));
  const resize = gesture?.mode === 'resize' ? gesture : null;
  const resetSection = visualSections.find(section => selected.has(section.id) && section.origin);
  resetGuide.hidden = true;
  resetGuide.dataset.sectionId = resetSection ? String(resetSection.id) : '';
  if (resetSection) {
    const copies = structuredClone(visualSections);
    const target = copies.find(section => section.id === resetSection.id);
    if (resetOneSection(target,copies,lockedIndices,cells.length,{allowSiblingOverlap:true})) {
      const current = sectionVisualBounds(resetSection,visualSections,cellRects,resize);
      const coincides = target.indices.join(',') === resetSection.indices.join(',');
      const guide = coincides ? {...current} : sectionVisualBounds(target,copies,cellRects,resize,target.id);
      if (!coincides && resize) {
        const widthDelta = (current.right-current.left)-(current.baseRight-current.baseLeft);
        if (resetSection.origin.edge === 'right') guide.left -= widthDelta;
        else guide.right += widthDelta;
      }
      resetGuide.style.cssText = `--guide-color:${resetSection.color};left:${guide.left}px;top:${guide.top}px;width:${guide.right-guide.left}px;height:${guide.bottom-guide.top}px`;
      resetGuide.hidden = false;
    }
  }

  const highlightSection = sections.find(section => section.id === extremaHighlight?.sectionId && selected.has(section.id));
  const highlightIndices = highlightSection ? availableIndices(displayedIndices(highlightSection),lockedIndices) : [];
  const extreme = highlightIndices.length >= 1
    ? Math[extremaHighlight.kind](...highlightIndices.map(index => Number(cells[index].textContent))) : null;
  const indexedSection = sections.find(section => selected.has(section.id));
  const indexedPositions = indexedSection ? availableIndices(displayedIndices(indexedSection),lockedIndices) : [];
  cells.forEach((cell,index) => {
    cell.classList.toggle('has-section-index',indexedPositions.includes(index));
    const locked = lockedIndices.has(index);
    cell.classList.toggle('is-locked',locked);
    cell.classList.toggle('is-extreme',extreme !== null && highlightIndices.includes(index) && Number(cell.textContent) === extreme);
    cell.style.setProperty('--extreme-color',highlightSection?.color ?? '#f3bf25');
    cell.setAttribute('aria-label', `${cell.textContent}${locked ? ', 잠김' : ''}`);
  });
  const existingBoxes = new Map([...layer.children].map(box => [Number(box.dataset.sectionId), box]));
  const liveIds = new Set(visualSections.map(section => section.id));
  existingBoxes.forEach((box,id) => { if (!liveIds.has(id)) box.remove(); });
  sections.forEach((section, order) => {
    if (!displayedIndices(section).length) return;
    const visibleIndices = displayedIndices(section);
    const rects = visibleIndices.map(index => worldRect(cells[index]));
    const visual = visualSections.find(item => item.id === section.id);
    const bounds = sectionVisualBounds(visual,visualSections,cellRects,resize);
    const padding = bounds.padding;
    const left = bounds.left+padding;
    const right = bounds.right-padding;
    const box = existingBoxes.get(section.id) ?? document.createElement('div');
    box.dataset.sectionId = section.id;
    box.dataset.splitMode = String(Boolean(emptySpaces?.hasPendingSplit(section.id)));
    box.className = 'selection-box' + (selected.has(section.id) ? ' is-selected' : '') + (gesture?.mode === 'move-section' && gesture.sectionId === section.id ? ' is-moving' : '') + (section.linkedMerge ? ' is-linked-merge-root' : '');
    box.style.cssText = `--color:${section.color};left:${left-padding}px;top:${rects[0].top-padding}px;width:${right-left+padding*2}px;height:${rects[0].height+padding*2}px`;
    let depth = 0;
    for (let parent = sections.find(item=>item.id===section.parentId); parent; parent=sections.find(item=>item.id===parent.parentId)) depth++;
    box.style.zIndex = String(depth+1);
    if (!box.querySelector('.section-border-hit')) {
      const border = document.createElementNS('http://www.w3.org/2000/svg','svg');
      border.classList.add('section-border-hit');
      border.dataset.borderSection = section.id;
      border.setAttribute('role','button');
      border.setAttribute('tabindex','0');
      border.setAttribute('aria-label','섹션 테두리 선택');
      const outline = document.createElementNS('http://www.w3.org/2000/svg','rect');
      outline.setAttribute('width','100%');
      outline.setAttribute('height','100%');
      outline.setAttribute('rx','25');
      border.append(outline);
      box.prepend(border);
    }
    if (!selected.has(section.id)) [...box.children].forEach(child => { if (!child.classList.contains('section-border-hit')) child.remove(); });
    if (selected.has(section.id) && !box.querySelector('.section-handle')) {
      for (const edge of ['left','right']) {
        const handle = document.createElement('button');
        handle.className = `section-handle ${edge}`;
        handle.dataset.sectionId = section.id;
        handle.dataset.edge = edge;
        handle.setAttribute('aria-label', edge === 'move' ? '섹션 위치 이동' : edge === 'left' ? '섹션 왼쪽 길이 조절' : '섹션 오른쪽 길이 조절');
        box.append(handle);
      }
    }
    let controls = box.querySelector('.section-position-controls');
    if (selected.size === 1 && selected.has(section.id) && !emptySpaces?.hasPendingSplit(section.id)) {
      if (!controls) {
        controls = document.createElement('div');
        controls.className = 'section-position-controls';
        controls.tabIndex = 0;
        controls.setAttribute('aria-label','섹션 이동 메뉴');
        const paths = {
          left:'<path d="m12 19-7-7 7-7"/><path d="M19 12H5"/>',
          reset:'<path d="M3 10a9 9 0 1 1 2.5 8M3 4v6h6"/>',
          right:'<path d="M5 12h14"/><path d="m12 5 7 7-7 7"/>'
        };
        for (const action of ['left','reset','right']) {
          const button = document.createElement('button');
          button.dataset.positionAction = action;
          button.dataset.sectionId = section.id;
          const label = action === 'reset' ? '위치 초기화' : action === 'left' ? '왼쪽 한 칸 이동' : '오른쪽 한 칸 이동';
          button.setAttribute('aria-label',label);
          button.title = label;
          button.innerHTML = `<svg viewBox="0 0 24 24" aria-hidden="true">${paths[action]}</svg>`;
          controls.append(button);
        }
        box.append(controls);
      }
      for (const button of controls.children) {
        const action = button.dataset.positionAction;
        if (action === 'reset') {
          const copies = structuredClone(sections);
          button.disabled = !resetOneSection(copies.find(item => item.id === section.id),copies,lockedIndices,cells.length);
        } else {
          const indices = editRange(section.indices,{type:'move',delta:action === 'left' ? -1 : 1},cells.length);
          button.disabled = !indices || !validSectionRange(section,indices,sections);
        }
      }
    } else controls?.remove();
    if (selected.has(section.id) && !box.querySelector('.section-delete')) {
      const remove = document.createElement('button');
      remove.className = 'section-delete';
      remove.dataset.deleteSection = section.id;
      remove.textContent = '×';
      remove.setAttribute('aria-label','섹션 삭제');
      box.append(remove);
    }
    let indexLabels = box.querySelector('.section-indices');
    if (selected.has(section.id)) {
      if (!indexLabels) {
        indexLabels = document.createElement('div');
        indexLabels.className = 'section-indices';
        indexLabels.setAttribute('aria-hidden','true');
        box.append(indexLabels);
      }
      indexLabels.replaceChildren();
      availableIndices(visibleIndices,lockedIndices).forEach((index,logicalIndex) => {
        const rect = worldRect(cells[index]);
        const label = document.createElement('span');
        label.className = 'section-index-label';
        label.textContent = logicalIndex;
        label.style.left = `${(rect.left+rect.right)/2-(left-padding)-3}px`;
        label.style.top = `${rect.top-(rects[0].top-padding)-3+Math.max(4,Math.min(10,rect.height*.05))}px`;
        indexLabels.append(label);
      });
    } else indexLabels?.remove();
    let extrema = box.querySelector('.section-extrema');
    if (selected.size === 1 && selected.has(section.id) && visibleIndices.length >= 1 && !emptySpaces?.hasPendingSplit(section.id)) {
      if (!extrema) {
        extrema = document.createElement('div');
        extrema.className = 'section-extrema';
        extrema.tabIndex = 0;
        extrema.setAttribute('aria-label','섹션 기능 메뉴');
        box.append(extrema);
      }
      const split = extrema.querySelector('[data-create-space]');
      if (availableIndices(section.indices,lockedIndices).length >= 2 && !split) extrema.append(makeSpaceAction('split',[section.id]));
      if (availableIndices(section.indices,lockedIndices).length < 2) split?.remove();
      const compare = extrema.querySelector('[data-section-compare]');
      if (availableIndices(section.indices,lockedIndices).length > 0 && !compare) {
        const button = makeComparisonAction([section.id,section.id]);
        button.dataset.sectionCompare = 'true';
        extrema.append(button);
      } else if (availableIndices(section.indices,lockedIndices).length === 0) compare?.remove();
      if (!extrema.children.length) extrema.remove();
    } else extrema?.remove();
    if (box.parentElement !== layer) layer.append(box);
  });
  const pair = visualSections.filter(section => selected.has(section.id));
  pairedSpaceActions.hidden = pair.length !== 2;
  if (pair.length === 2) {
    const ordered = [...pair].sort((a,b) => a.indices[0]-b.indices[0]);
    const first = sectionVisualBounds(ordered[0],visualSections,cellRects,resize);
    const second = sectionVisualBounds(ordered[1],visualSections,cellRects,resize);
    pairedSpaceActions.style.left = `${(first.right+second.left)/2}px`;
    const bottom = Math.max(...pair.flatMap(section => section.indices.map(index => worldRect(cells[index]).bottom)));
    pairedSpaceActions.style.top = `${bottom+26}px`;
    pairedSpaceActions.style.setProperty('--color',pair[0].color);
    const signature = pair.map(section => section.id).join(',');
    if (pairedSpaceActions.dataset.sources !== signature) {
      pairedSpaceActions.replaceChildren(makeSpaceAction('merge',pair.map(section => section.id)),makeComparisonAction(ordered.map(section => section.id)));
      pairedSpaceActions.dataset.sources = signature;
    }
  }
}
function choose(indices,parent = null) {
  if (!indices.length) return;
  if (parent && (indices.length < 1 || indices.length >= parent.indices.length || indices.some(index => !parent.indices.includes(index)))) return;
  let section = sections.find(item => item.indices.length === indices.length && item.indices.every((index, i) => index === indices[i]));
  if (section && selected.has(section.id) && selected.size === 1) return;
  checkpoint();
  if (!section && !validSectionRange({id:nextId,rowId:cells[indices[0]].dataset.rowId,rowIndices:rowIndices(cells[indices[0]].dataset.rowId),parentId:parent?.id ?? null},indices,sections)) return;
  if (!section) {
    section = {id: nextId++, indices, color: colors[colorIndex++ % colors.length],rowId:cells[indices[0]].dataset.rowId,rowIndices:rowIndices(cells[indices[0]].dataset.rowId),parentId:parent?.id ?? null};
    section.origin=rememberOrigin(indices,parent,lockedIndices,cells.length,section.rowIndices);
    section.placement = {...section.origin};
    sections.push(section);
  }
  focusSection(section);
  render();
  logUser('section.choose',{section_id:section.id,parent_id:parent?.id ?? null,element_ids:indices.map(index=>cells[index].dataset.cellId)});
}
function dragIndices(current, x, y) {
  const left = Math.min(current.x,x), right = Math.max(current.x,x);
  const top = Math.min(current.y,y), bottom = Math.max(current.y,y);
  return cells.flatMap((cell,index) => {
    if (current.index >= 0 && cell.dataset.rowId !== cells[current.index]?.dataset.rowId) return [];
    const rect = worldRect(cell);
    return rect.right >= left && rect.left <= right && rect.bottom >= top && rect.top <= bottom ? [index] : [];
  });
}
function previewDrag(indices) {
  if (!indices.length) { dragPreview.hidden = true; return; }
  const first = worldRect(cells[indices[0]]);
  const last = worldRect(cells[indices.at(-1)]);
  const existing = sections.find(section => section.indices.length === indices.length && section.indices.every((index,i) => index === indices[i]));
  const wasHidden = dragPreview.hidden;
  dragPreview.style.setProperty('--color', existing?.color ?? colors[colorIndex % colors.length]);
  dragPreview.style.left = `${first.left-6}px`;
  dragPreview.style.top = `${first.top-6}px`;
  dragPreview.style.width = `${last.right-first.left+12}px`;
  dragPreview.style.height = `${first.height+12}px`;
  dragPreview.hidden = false;
  // Start at the first snapped cell instead of animating in from the page origin.
  if (wasHidden) {
    dragPreview.style.transition = 'none';
    worldRect(dragPreview);
    dragPreview.style.transition = '';
  }
}
let swapGhost = null;
let swapComparison = null;
let comparisonMarkers = [];
function closeSwapComparison() {
  swapComparison?.remove();
  swapComparison = null;
  comparisonMarkers.forEach(marker => marker.remove());
  comparisonMarkers = [];
  document.body.classList.remove('comparing-swaps');
  cells.forEach(cell => cell.classList.remove('comparison-operand'));
}
function positionComparisonMarkers() {
  comparisonMarkers.forEach(marker => {
    const rect = worldRect(cells[Number(marker.dataset.index)]);
    marker.style.left = `${(rect.left+rect.right)/2}px`;
    marker.style.top = `${rect.bottom+9}px`;
  });
}
function commitSwap(current,target,comparisonSeq = null) {
      if (current.index === target) return;
      const animateSwap = !matchMedia('(prefers-reduced-motion: reduce)').matches;
      const beforeRects = animateSwap ? [worldRect(cells[current.index]),worldRect(cells[target])] : null;
      const targets=[cells[current.index].dataset.cellId,cells[target].dataset.cellId];
      checkpoint();
      const value = cells[current.index].textContent;
      cells[current.index].textContent = cells[target].textContent;
      cells[target].textContent = value;
      const slotsOf = cell => cell.dataset.spaceId ? emptySpaces.space(Number(cell.dataset.spaceId)).slotIds : mainSlots;
      const sourceSlots = slotsOf(cells[current.index]);
      const targetSlots = slotsOf(cells[target]);
      const [sourceId,targetId] = targets;
      if (sourceSlots === targetSlots) {
        const sourceSlot = sourceSlots.indexOf(sourceId);
        const targetSlot = sourceSlots.indexOf(targetId);
        sourceSlots[sourceSlot] = targetId;
        targetSlots[targetSlot] = sourceId;
      } else {
        replaceSlotToken(sourceSlots,sourceId,targetId);
        replaceSlotToken(targetSlots,targetId,sourceId);
      }
      [cells[current.index].dataset.cellId,cells[target].dataset.cellId]=[targetId,sourceId];
      render();
      logUser('swap',{element_ids:targets},{},{causedBy:comparisonSeq});
      // Animate the committed swap only; hovering never moves other cells.
      if (animateSwap) {
        const pair = [cells[current.index],cells[target]];
        pair.forEach(cell => cell.getAnimations().forEach(animation => animation.cancel()));
        const afterRects = pair.map(worldRect);
        const dx = beforeRects[1].left-afterRects[0].left;
        const dy = beforeRects[1].top-afterRects[0].top;
        const distance = Math.min(28, Math.abs(dx)*0.12 + 10);
        const timing = {duration:260, easing:'cubic-bezier(.22,.7,.25,1)'};
        for (const [cell, x, y, arc] of [
          [cells[current.index], dx, dy, distance],
          [cells[target], beforeRects[0].left-afterRects[1].left, beforeRects[0].top-afterRects[1].top, -distance]
        ]) {
          cell.getAnimations().forEach(animation => animation.cancel());
          cell.style.zIndex = '10';
          const animation = cell.animate([
            {transform:`translate(${x}px,${y}px)`},
            {transform:`translate(${x/2}px,${y/2+arc}px)`, offset:0.5},
            {transform:'translate(0,0)'}
          ], timing);
          cell.swapAnimation = animation;
          animation.finished.catch(() => {}).finally(() => {
            if (cell.swapAnimation !== animation) return;
            cell.style.zIndex = '';
            delete cell.swapAnimation;
          });
        }
      }

}
function openSpaceTransfer(spaceId) {
  const owners=sections.filter(section=>selected.has(section.id) && availableIndices(section.indices,lockedIndices).length
    && emptySpaces.canAccept(spaceId,{sectionId:section.id,color:section.color}));
  if (!owners.length) return;
  closeSwapComparison();
  const panel=document.createElement('div');
  panel.className='swap-comparison space-transfer-picker';
  panel.setAttribute('role','dialog');panel.setAttribute('aria-label','공간으로 보낼 요소 선택');
  const close=document.createElement('button');close.className='comparison-close';close.textContent='×';close.setAttribute('aria-label','닫기');
  close.addEventListener('click',closeSwapComparison);panel.append(close);
  const labels={max:'M',min:'m',first:'L',last:'R'};
  for (const owner of owners) {
    const row=document.createElement('div');row.className='transfer-choices';row.style.setProperty('--operand-color',owner.color);
    for (const kind of ['max','min','first','last']) {
      const button=document.createElement('button');button.className='operand-trigger';
      button.innerHTML=`<span class="operand-corner-label">${labels[kind]}</span>`;
      button.setAttribute('aria-label',`${labels[kind]} 요소 보내기`);
      button.addEventListener('click',()=>{
        const index=resolveSelector(availableIndices(owner.indices,lockedIndices),{kind},cells.map(cell=>Number(cell.textContent)));
        closeSwapComparison();
        if (index!==null) moveToEmptySpace(index,spaceId,owner.id,{kind});
      });
      row.append(button);
    }
    panel.append(row);
  }
  const target=emptySpaces.elements().find(element=>Number(element.dataset.spaceId)===spaceId);
  const rect=worldRect(target);
  panel.style.left=`${(rect.left+rect.right)/2}px`;panel.style.top=`${rect.top-owners.length*58-35}px`;
  world.append(panel);swapComparison=panel;
}
function openSectionComparison(ids) {
  const owners = ids.map(id=>sections.find(section=>section.id===id));
  if (owners.some(owner=>!owner)) return;
  const same = ids[0] === ids[1];
  closeSwapComparison();
  const panel = document.createElement('div');
  panel.className = 'swap-comparison section-comparison';
  panel.setAttribute('role','dialog');
  panel.setAttribute('aria-label','섹션 비교 및 교환');
  const kinds = same ? ['first','last'] : ['min','min'];
  let operator = null;
  const labels = {max:'M',min:'m',first:'L',last:'R'};
  panel.innerHTML = `<button class="comparison-close" aria-label="닫기">×</button>
    <div class="section-operand" style="--operand-color:${owners[0].color}"></div>
    <div class="comparison-operator"><button class="operator-trigger" aria-label="비교 기호 선택" aria-expanded="false"></button><div class="operator-options">${['<','=','>'].map(op=>`<button data-operator="${op}">${op==='<'?'&lt;':op==='>'?'&gt;':'='}</button>`).join('')}</div></div>
    <div class="section-operand" style="--operand-color:${owners[1].color}"></div>
    <button class="section-swap-confirm" disabled>변경</button>`;
  const indexAt = offset => resolveSelector(availableIndices(owners[offset].indices,lockedIndices),{kind:kinds[offset]},cells.map(cell=>Number(cell.textContent)));
  function updateOperands() {
    cells.forEach(cell=>cell.classList.remove('comparison-operand'));
    panel.querySelectorAll('.section-operand').forEach((element,offset)=>{
      const index = indexAt(offset);
      if (index != null) cells[index].classList.add('comparison-operand');
      element.replaceChildren();
      const select = document.createElement('button');
      select.className = 'operand-trigger';
      select.innerHTML = `<span class="operand-corner-label">${labels[kinds[offset]]}</span>`;
      select.setAttribute('aria-label',({max:'최댓값',min:'최솟값',first:'가장 왼쪽값',last:'가장 오른쪽값'})[kinds[offset]]);
      element.append(select);
      {
        const options = document.createElement('div');
        options.className = 'operand-options';
        for (const kind of ['max','min','first','last']) {
          const button = document.createElement('button');
          button.innerHTML = `<span class="operand-corner-label">${labels[kind]}</span>`;
          button.title = ({max:'최댓값',min:'최솟값',first:'가장 왼쪽값',last:'가장 오른쪽값'})[kind];
          button.addEventListener('click',()=>{kinds[offset]=kind;updateOperands();});
          options.append(button);
        }
        element.append(options);
        // Operand choices are revealed on hover.
      }
    });
    panel.querySelector('.section-swap-confirm').disabled = !operator || [0,1].some(offset=>indexAt(offset)==null);
  }
  const rects = owners.flatMap(owner=>owner.indices.map(index=>worldRect(cells[index])));
  panel.style.left = `${(Math.min(...rects.map(rect=>rect.left))+Math.max(...rects.map(rect=>rect.right)))/2}px`;
  panel.style.top = `${Math.min(...rects.map(rect=>rect.top))-190}px`;
  world.append(panel);
  swapComparison = panel;
  document.body.classList.add('comparing-swaps');
  panel.querySelector('.comparison-close').addEventListener('click',closeSwapComparison);
  panel.querySelector('.operator-trigger').addEventListener('click',event=>{
    const control=event.currentTarget.parentElement;
    control.classList.toggle('is-open');
    event.currentTarget.setAttribute('aria-expanded',String(control.classList.contains('is-open')));
  });
  panel.querySelectorAll('[data-operator]').forEach(button=>button.addEventListener('click',()=>{
    operator=button.dataset.operator;
    panel.querySelector('.operator-trigger').textContent=operator;
    panel.querySelector('.comparison-operator').classList.remove('is-open');
    updateOperands();
  }));
  panel.querySelector('.section-swap-confirm').addEventListener('click',()=>{
    const pair=[indexAt(0),indexAt(1)];
    if (!operator || pair.some(index=>index==null)) return;
    const refs=owners.map((owner,offset)=>({sectionId:owner.id,kind:kinds[offset]}));
    recorder.compare(owners,pair,operator,refs);
    const comparison=comparisonEvidence(owners,pair,operator,refs);
    const [left,right]=pair.map(index=>Number(cells[index].textContent));
    const matches=operator==='<' ? left<right : operator==='>' ? left>right : left===right;
    closeSwapComparison();
    if (matches && pair[0]!==pair[1]) commitSwap({index:pair[0],rects:cells.map(cell=>worldRect(cell))},pair[1],comparison?.seq ?? null);
  });
  updateOperands();
}
function openSwapComparison(current,target,preview = null) {
  closeSwapComparison();
  const pair = [current.index,target].sort((a,b) => worldRect(cells[a]).left-worldRect(cells[b]).left);
  const owner = index => sections.find(section => section.id === current.sourceSectionId && section.indices.includes(index))
    ?? sections.filter(section => section.indices.includes(index)).sort((a,b) => a.indices.length-b.indices.length)[0];
  const owners = preview ? pair.map(index => index === current.index ? preview.source : preview.target) : pair.map(owner);
  const selectors = pair.map((index,offset) => {
    if (preview) return preview.selectors?.[index === current.index ? 0 : 1];
    const section = owners[offset];
    const semantic = current.semanticRefs?.[index]?.sectionId === section.id
      ? current.semanticRefs[index] : {sectionId:section.id,kind:extremaSelections.get(section.id)};
    return recordElementSelector({...section,indices:availableIndices(section.indices,lockedIndices)},index,cells.map(cell => Number(cell.textContent)),semantic);
  });
  const badge = offset => selectors[offset]?.kind === 'min' ? '<small class="operand-extreme-tag">m</small>' : selectors[offset]?.kind === 'max' ? '<small class="operand-extreme-tag">M</small>' : `<small class="operand-index-tag">${selectors[offset]?.kind === 'first' ? '←' : selectors[offset]?.kind === 'last' ? '→' : selectors[offset]?.offset ?? availableIndices(owners[offset].indices,lockedIndices).indexOf(pair[offset])}</small>`;
  const same = owners[0]?.id === owners[1]?.id;
  const shape = triangle => triangle
    ? '<svg viewBox="0 0 40 40" aria-hidden="true"><path d="M20 5L37 35H3Z"/></svg>'
    : '<svg viewBox="0 0 40 40" aria-hidden="true"><circle cx="20" cy="20" r="15"/></svg>';
  const panel = document.createElement('div');
  panel.className = 'swap-comparison';
  panel.setAttribute('role','dialog');
  panel.setAttribute('aria-label','두 요소 비교');
  const rects = pair.map(index => worldRect(cells[index]));
  panel.style.left = `${Math.max(132,Math.min(innerWidth-132,(rects[0].left+rects[1].right)/2))}px`;
  panel.style.top = `${Math.max(90,Math.min(...rects.map(rect => rect.top))-138)}px`;
  panel.innerHTML = `<button class="comparison-close" aria-label="닫기">×</button><span class="comparison-shape" style="color:${owners[0]?.color ?? '#f4f6fa'}">${shape(false)}${badge(0)}</span><div class="comparison-operator"><button class="operator-trigger" aria-label="비교 기호 선택" aria-expanded="false"></button><div class="operator-options">${['<','=','>'].map(op => `<button data-operator="${op}" aria-label="${op === '<' ? '작다' : op === '>' ? '크다' : '같다'}">${op === '<' ? '&lt;' : op === '>' ? '&gt;' : '='}</button>`).join('')}</div></div><span class="comparison-shape" style="color:${owners[1]?.color ?? '#f4f6fa'}">${shape(same)}${badge(1)}</span>`;
  world.append(panel);
  swapComparison = panel;
  document.body.classList.add('comparing-swaps');
  pair.forEach((index,offset) => {
    cells[index].classList.add('comparison-operand');
    const marker = document.createElement('span');
    marker.className = 'comparison-element-marker';
    marker.dataset.index = index;
    marker.style.color = owners[offset]?.color ?? '#f4f6fa';
    marker.innerHTML = shape(same && offset === 1)+badge(offset);
    marker.setAttribute('aria-hidden','true');
    world.append(marker);
    comparisonMarkers.push(marker);
  });
  positionComparisonMarkers();
  if (preview) {
    const operator = pair[0] !== current.index ? ({'<':'>','>':'<','=':'='}[preview.operator]) : preview.operator;
    const trigger = panel.querySelector('.operator-trigger');
    trigger.textContent = operator;
    trigger.classList.add(preview.matches ? 'condition-true' : 'condition-false');
    trigger.title = preview.matches ? '조건 충족 · 교환' : '조건 불충족 · 교환 생략';
    trigger.disabled = true;
    panel.classList.add('is-playback');
    panel.querySelector('.operator-options').remove();
    panel.querySelector('.comparison-close').remove();
    return;
  }
  panel.querySelector('.comparison-close').addEventListener('click',closeSwapComparison);
  panel.querySelector('.operator-trigger').addEventListener('click',event => {
    const control = event.currentTarget.parentElement;
    control.classList.toggle('is-open');
    event.currentTarget.setAttribute('aria-expanded',String(control.classList.contains('is-open')));
  });
  panel.querySelectorAll('[data-operator]').forEach(button => button.addEventListener('click',() => {
    const op = button.dataset.operator;
    const [left,right] = pair.map(index => Number(cells[index].textContent));
    const matches = op === '<' ? left < right : op === '>' ? left > right : left === right;
    recorder.compare(owners,pair,op,current.semanticRefs);
    const comparison=comparisonEvidence(owners,pair,op,current.semanticRefs);
    owners.forEach(owner => extremaSelections.delete(owner.id));
    closeSwapComparison();
    if (matches && !lockedIndices.has(current.index) && !lockedIndices.has(target)) commitSwap(current,target,comparison?.seq ?? null);
  }));
}
document.addEventListener('pointerdown',event => {
  if (!swapComparison || event.target.closest('.swap-comparison, .recording-dock, .tool-space-toggle, .recording-run-panel, .recording-live-panel, .section-delete-modal')) return;
  closeSwapComparison();
  event.stopImmediatePropagation();
}, {capture:true});
document.addEventListener('keydown',event => {
  if (event.key === 'Escape') closeSwapComparison();
});
function swappableIndices(sourceSection) {
  return cells.flatMap((cell,index) => {
    const owner = sourceSection.indices.includes(index) ? sourceSection
      : sections.filter(section => section.indices.includes(index)).sort((a,b) => a.indices.length-b.indices.length)[0];
    return owner && !lockedIndices.has(index) ? [index] : [];
  });
}
function swapTarget(current, x, y) {
  return current.allowed.find(index => {
    const rect = current.rects[index];
    return x >= rect.left && x <= rect.right && y >= rect.top && y <= rect.bottom;
  }) ?? -1;
}
function previewSwap(current, x, y) {
  const source = cells[current.index];
  const rect = current.rects[current.index];
  if (!swapGhost) {
    swapGhost = source.cloneNode(true);
    swapGhost.className = 'swap-ghost';
    swapGhost.removeAttribute('tabindex');
    swapGhost.setAttribute('aria-hidden','true');
    swapGhost.style.cssText = `left:${rect.left}px;top:${rect.top}px;width:${rect.width}px;height:${rect.height}px`;
    world.append(swapGhost);
    source.classList.add('swap-source');
  }
  current.target = -1;
  swapGhost.style.transform = `translate(${x-current.x}px,${y-current.y}px)`;
  cells.forEach((cell,index) => {
    cell.classList.toggle('swap-target', index === current.target && index !== current.index);
  });
}
function clearDrag() {
  emptySpaces?.highlight(null);
  const resizing = ['resize','move-section'].includes(gesture?.mode);
  swapGhost?.remove();
  swapGhost = null;
  cells.forEach(cell => { cell.classList.remove('swap-source', 'swap-target'); cell.style.transform = ''; });
  gesture = null;
  marquee.hidden = true;
  dragPreview.hidden = true;
  if (resizing) render();
}
function clearExtremaHighlight() {
  if (!extremaHighlight) return;
  extremaHighlight = null;
  renderSections();
}
document.addEventListener('pointerdown', event => {
  if (!event.target.closest('[data-extreme]')) {
    nextDragSemantics = {};
    if (event.target.closest('.array li,.empty-space-value')) {
      for (const [sectionId,kind] of extremaSelections) {
        const section = sections.find(item => item.id === sectionId);
        if (!section) continue;
        const candidates = availableIndices(section.indices,lockedIndices);
        const value = Math[kind](...candidates.map(index => Number(cells[index].textContent)));
        candidates.forEach(index => {
          if (Number(cells[index].textContent) === value) nextDragSemantics[index] = {sectionId,kind};
        });
      }
    }
    clearExtremaHighlight();
  }
}, {capture:true});
document.addEventListener('keydown', event => {
  if (!['Control','Meta','Shift','Alt'].includes(event.key) && !event.target.closest('[data-extreme]')) clearExtremaHighlight();
}, {capture:true});
main.addEventListener('click', async event => {
  const button = event.target.closest('[data-delete-section]');
  if (!button) return;
  const id = Number(button.dataset.deleteSection);
  if (!(await recorder.confirmSectionDeletion(id))) return;
  if (!sections.some(section => section.id === id)) return;
  checkpoint();
  recorder.removeSectionTools(id);
  const removed=sections.find(section=>section.id===id);
  sections = sections.filter(section => section.id !== id);
  for (const child of sections.filter(section=>section.parentId===id)) {
    child.parentId=removed.parentId ?? null;
    const parent=sections.find(section=>section.id===child.parentId);
    child.origin=rememberOrigin(child.indices,parent,lockedIndices,cells.length,child.rowIndices);
    child.placement={...child.origin};
  }
  selected.delete(id);
  previousSectionRanges.delete(id);
  closeSwapComparison();
  emptySpaces?.removeSection(id);
  extremaSelections.delete(id);
  if (extremaHighlight?.sectionId === id) extremaHighlight = null;
  render();
  logUser('section.delete',{section_id:id});
});
main.addEventListener('click',event => {
  const button = event.target.closest('[data-create-space]');
  if (!button) return;
  const ids = button.dataset.sourceSections.split(',').map(Number);
  const sources = ids.map(id => sections.find(section => section.id === id)).filter(Boolean);
  const mode = button.dataset.createSpace;
  if (!sources.every(section => selected.has(section.id)) || sources.some(section => !section.indices.length)) return;
  if (mode === 'merge' && (sources.length !== 2 || selected.size !== 2)) return;
  if (mode === 'split' && (sources.length !== 1 || selected.size !== 1 || availableIndices(sources[0].indices,lockedIndices).length < 2)) return;
  const rects = sources.flatMap(section => section.indices.map(index => worldRect(cells[index])));
  const center = (Math.min(...rects.map(rect => rect.left))+Math.max(...rects.map(rect => rect.right)))/2;
  const y = Math.max(...rects.map(rect => rect.bottom))+88;
  const width = (cells[0] ? worldRect(cells[0]).width : 112)+24;
  const positions = mode === 'merge' ? [{x:center-width/2,y}] : [{x:center-width-12,y},{x:center+12,y}];
  emptySpaces.createRelated(mode,sources,positions);
  clearExtremaHighlight();
  renderSections();
});
main.addEventListener('click',event => {
  const button = event.target.closest('[data-position-action]');
  if (!button || button.disabled) return;
  const section = sections.find(item => item.id === Number(button.dataset.sectionId));
  if (!section) return;
  const action = button.dataset.positionAction;
  clearDrag();
  if (action === 'reset') {
    checkpoint();
    const beforeScene = captureScene();
    if (!resetOneSection(section,sections,lockedIndices,cells.length)) return;
    previousSectionRanges.delete(section.id);
    recorder.resetPosition(section,sections.find(parent => parent.id === section.parentId),beforeScene);
  } else {
    const before = [...section.indices];
    const indices = editRange(before,{type:'move',delta:action === 'left' ? -1 : 1},cells.length);
    if (!indices || !validSectionRange(section,indices,sections)) return;
    checkpoint();
    recorder.range(section,before,indices,'move');
    section.indices = indices;
  }
  render();
  logUser(action==='reset'?'section.reset':'section.move',{section_id:section.id,...(action==='reset'?{}:{delta:action==='left'?-1:1})});
});
main.addEventListener('click', event => {
  const button = event.target.closest('[data-extreme]');
  if (!button) return;
  const sectionId = Number(button.dataset.sectionId);
  const kind = button.dataset.extreme;
  const beforeScene = captureScene();
  extremaHighlight = {sectionId,kind};
  extremaSelections.set(sectionId,kind);
  recorder.highlight(sections.find(section => section.id === sectionId),kind,beforeScene);
  renderSections();
  logUser('select.element',{section_id:sectionId,selector:{kind}},{element_id:cells[resolveSelector(availableIndices(sections.find(section=>section.id===sectionId).indices,lockedIndices),{kind},cells.map(cell=>Number(cell.textContent)))]?.dataset.cellId ?? null});
});
main.addEventListener('contextmenu', event => {
  const cell = event.target.closest('.array li,.empty-space-value');
  const index = cells.indexOf(cell);
  if (index < 0) return;
  const section = sections.find(item => selected.has(item.id) && item.indices.includes(index));
  event.preventDefault();
  if (!section) return;
  clearDrag();
  checkpoint();
  if (section) focusSection(section);
  const beforeScene = captureScene();
  const locking = !lockedIndices.has(index);
  const candidates = section ? section.indices.filter(position => locking ? !lockedIndices.has(position) : lockedIndices.has(position)) : [];
  const logicalOffset = candidates.indexOf(index);
  if (!locking) lockedIndices.delete(index);
  else lockedIndices.add(index);
  recorder.lock(section,index,locking,logicalOffset,beforeScene);
  render();
  logUser('lock',{section_id:section.id,target:{element_id:cell.dataset.cellId,selector:{kind:'index',offset:logicalOffset}},locked:locking});
});
document.addEventListener('pointerdown', event => {
  if (event.button !== 0 || !event.isPrimary) return;
  if (event.target.closest('.array, .section-border-hit, .section-position-controls, .section-space-actions, .section-handle, .section-extrema, .section-delete, .swap-comparison, .recording-dock, .tool-space-toggle, .recording-run-panel, .recording-live-panel, .empty-spaces, .split-choices, .position-reset, .section-delete-modal, .sorting-completion,.warehouse-confirm,.history-toolbar, .version-nav')) return;
  clearDrag();
  deselect();
}, {capture:true});
main.addEventListener('pointerdown', event => {
  if (event.button !== 0 || !event.isPrimary) return;
  const border = event.target.closest('.section-border-hit');
  if (border) {
    const id = Number(border.dataset.borderSection);
    if (event.ctrlKey || event.metaKey) toggleSectionSelection(sections.find(section => section.id === id));
    else if (!selected.has(id) || selected.size !== 1) { checkpoint(); focusSection(sections.find(section => section.id === id)); render(); logUser('section.select',{section_id:id}); }
    event.preventDefault();
    return;
  }
  if (event.target.closest('.section-extrema, .section-delete, .section-position-controls, .section-space-actions, .split-choices, .space-transfer-button, .swap-comparison')) return;
  const handle = event.target.closest('.section-handle');
  if (handle) {
    const section = sections.find(item => item.id === Number(handle.dataset.sectionId));
    if (!section) return;
    gesture = {id:event.pointerId, mode:handle.dataset.edge === 'move' ? 'move-section' : 'resize', sectionId:section.id, edge:handle.dataset.edge,
      x:pointerPoint(event).x, y:pointerPoint(event).y, dragging:false,
      originalIndices:[...section.indices], previewIndices:[...section.indices],
      rects:cells.map(item => worldRect(item))};
    if (gesture.mode === 'resize') {
      const edgeIndex = handle.dataset.edge === 'left' ? section.indices[0]-1 : section.indices.at(-1)+1;
      const neighbor = [...sections].reverse().find(item => item.id !== section.id &&
        (item.parentId ?? null) === (section.parentId ?? null) && (item.rowId ?? 'main') === (section.rowId ?? 'main') && (handle.dataset.edge === 'left' ? item.indices.at(-1) === edgeIndex : item.indices[0] === edgeIndex));
      if (neighbor) gesture.neighbor = {id:neighbor.id,indices:[...neighbor.indices]};
      gesture.bounds = {};
      for (const box of layer.children) {
        const id = Number(box.dataset.sectionId);
        if (id === section.id || id === neighbor?.id) {
          const rect = worldRect(box);
          gesture.bounds[id] = {left:rect.left,right:rect.right};
        }
      }
      gesture.resizeDelta = 0;
    }
    main.setPointerCapture(event.pointerId);
    event.preventDefault();
    return;
  }
  const cell = event.target.closest('.array li,.empty-space-value');
  if (!cell) deselect();
  const index = cells.indexOf(cell);
  if ((event.ctrlKey || event.metaKey) && index >= 0) {
    const section = sections.filter(item => item.indices.includes(index)).sort((a,b) => a.indices.length-b.indices.length)[0];
    if (section) { toggleSectionSelection(section); event.preventDefault(); return; }
  }
  const containingRange = sections.filter(section => section.indices.length > 1 && section.indices.includes(index)).sort((a,b) => a.indices.length-b.indices.length).at(0);
  const active = sections.find(section => selected.has(section.id) && section.indices.includes(index));
  gesture = {id:event.pointerId, x:pointerPoint(event).x, y:pointerPoint(event).y, index, dragging:false,
    mode:containingRange ? 'select-inner' : 'select', sourceSectionId:active?.id, semanticRefs:structuredClone(nextDragSemantics), containingRange, allowed:active ? swappableIndices(active) : [],
    rects:cells.map(item => worldRect(item)), target:-1};
  main.setPointerCapture(event.pointerId);
  event.preventDefault();
});
main.addEventListener('pointermove', event => {
  if (!gesture || event.pointerId !== gesture.id) return;
  if (Math.hypot(pointerPoint(event).x-gesture.x,pointerPoint(event).y-gesture.y) > 5) gesture.dragging = true;
  if (!gesture.dragging) return;
  if (gesture.mode === 'swap' && gesture.index >= 0 && !lockedIndices.has(gesture.index)) {
    const spaceId = emptySpaces?.atPoint(pointerPoint(event).x,pointerPoint(event).y);
    const owner = sections.find(section=>selected.has(section.id) && section.indices.includes(gesture.index));
    const accepts = spaceId != null && emptySpaces.canAccept(spaceId,owner ? {sectionId:owner.id,color:owner.color} : null);
    emptySpaces?.highlight(accepts ? spaceId : null);
    if (accepts) {
      gesture.transferring = true;
      previewSwap(gesture,pointerPoint(event).x,pointerPoint(event).y);
      marquee.hidden = true;
      dragPreview.hidden = true;
      return;
    }
    if (gesture.transferring) {
      swapGhost?.remove();swapGhost=null;
      cells.forEach(cell=>cell.classList.remove('swap-source','swap-target'));
      gesture.transferring = false;
    }
  }
  if (gesture.mode === 'resize' || gesture.mode === 'move-section') {
    const start = gesture.originalIndices[0];
    const end = gesture.originalIndices.at(-1);
    const anchor = gesture.rects[gesture.edge === 'right' ? end : start];
    const editedSection = sections.find(section => section.id === gesture.sectionId);
    const domain = sectionDomain(editedSection,sections,cells.length,gesture.neighbor ? [gesture.neighbor.id] : []);
    let delta = pointerPoint(event).x-gesture.x;
    if (gesture.mode === 'resize') {
      const minimum = gesture.edge === 'left' ? Math.max(domain.left,gesture.neighbor ? gesture.neighbor.indices[0]+1 : domain.left) : start;
      const maximum = gesture.edge === 'right' ? Math.min(domain.right,gesture.neighbor ? gesture.neighbor.indices.at(-1)-1 : domain.right) : end;
      const center = rect => (rect.left+rect.right)/2;
      delta = Math.max(center(gesture.rects[minimum])-center(anchor),Math.min(delta,center(gesture.rects[maximum])-center(anchor)));
      gesture.resizeDelta = delta;
    }
    const x = (anchor.left+anchor.right)/2 + delta;
    let nearest = domain.left;
    gesture.rects.forEach((rect,index) => {
      if (index<domain.left || index>domain.right) return;
      const previous = gesture.rects[nearest];
      if (Math.abs((rect.left+rect.right)/2-x) < Math.abs((previous.left+previous.right)/2-x)) nearest = index;
    });
    const moving = gesture.mode === 'move-section';
    let left = moving ? Math.max(domain.left,Math.min(nearest,domain.right-gesture.originalIndices.length+1)) : gesture.edge === 'left' ? Math.min(nearest,end) : start;
    let right = moving ? left+gesture.originalIndices.length-1 : gesture.edge === 'right' ? Math.max(nearest,start) : end;
    gesture.previewSections = {};
    if (gesture.neighbor) {
      const neighbor = gesture.neighbor;
      if (gesture.edge === 'left') {
        left = Math.max(neighbor.indices[0]+1,left);
        gesture.previewSections[neighbor.id] = Array.from({length:left-neighbor.indices[0]}, (_,index) => neighbor.indices[0]+index);
      } else {
        right = Math.min(neighbor.indices.at(-1)-1,right);
        gesture.previewSections[neighbor.id] = Array.from({length:neighbor.indices.at(-1)-right}, (_,index) => right+1+index);
      }
    }
    const movingSection = sections.find(section => section.id === gesture.sectionId);
    const parent = sections.find(section => section.id === movingSection?.parentId);
    if (parent) {
      const width = gesture.originalIndices.length;
      if (moving) {
        left = Math.max(parent.indices[0],Math.min(left,parent.indices.at(-1)-width+1));
        right = left+width-1;
      } else {
        left = Math.max(left,parent.indices[0]);
        right = Math.min(right,parent.indices.at(-1));
        if (right-left+1 >= parent.indices.length) {
          if (gesture.edge === 'left') left = parent.indices[0]+1;
          else right = parent.indices.at(-1)-1;
        }
      }
    }
    if (sections.some(section => section.parentId === movingSection?.id) && right-left+1 < 2) {
      if (gesture.edge === 'left') left = right-1;
      else right = left+1;
    }
    gesture.previewIndices = Array.from({length:right-left+1}, (_,index) => left+index);
    if (gesture.neighbor) {
      const neighbor = gesture.neighbor;
      gesture.previewSections[neighbor.id] = gesture.edge === 'left'
        ? Array.from({length:left-neighbor.indices[0]},(_,index) => neighbor.indices[0]+index)
        : Array.from({length:neighbor.indices.at(-1)-right},(_,index) => right+1+index);
    }
    gesture.projectedRanges = projectSectionRanges(sections,{...gesture.previewSections,[gesture.sectionId]:gesture.previewIndices},lockedIndices);
    render();
    return;
  }
  if (gesture.mode === 'swap') {
    previewSwap(gesture, pointerPoint(event).x, pointerPoint(event).y);
    return;
  }
  let indices = dragIndices(gesture, pointerPoint(event).x, pointerPoint(event).y);
  if (gesture.mode === 'select-inner') {
    indices = indices.filter(index => gesture.containingRange.indices.includes(index));
    if (indices.length >= gesture.containingRange.indices.length) indices = [];
  }
  previewDrag(indices);
  marquee.hidden = indices.length > 0;
  marquee.style.cssText = `left:${Math.min(gesture.x,pointerPoint(event).x)}px;top:${Math.min(gesture.y,pointerPoint(event).y)}px;width:${Math.abs(pointerPoint(event).x-gesture.x)}px;height:${Math.abs(pointerPoint(event).y-gesture.y)}px`;
});
main.addEventListener('pointerup', event => {
  if (!gesture || event.pointerId !== gesture.id) return;
  const current = gesture;
  const spaceId = current.mode === 'swap' && current.dragging && current.index >= 0 ? emptySpaces?.atPoint(pointerPoint(event).x,pointerPoint(event).y) : null;
  if (spaceId != null) {
    clearDrag();
    if (main.hasPointerCapture(event.pointerId)) main.releasePointerCapture(event.pointerId);
    moveToEmptySpace(current.index,spaceId);
    return;
  }
  const target = current.mode === 'swap' && current.dragging ? swapTarget(current, pointerPoint(event).x, pointerPoint(event).y) : -1;
  clearDrag();
  if (main.hasPointerCapture(event.pointerId)) main.releasePointerCapture(event.pointerId);
  if (current.mode === 'resize' || current.mode === 'move-section') {
    const section = sections.find(item => item.id === current.sectionId);
    if (section && section.indices.join(',') !== current.previewIndices.join(',')) {
      checkpoint();
      recorder.range(section,current.originalIndices,current.previewIndices,current.mode === 'move-section' ? 'move' : current.edge,
        current.neighbor ? sections.find(item => item.id === current.neighbor.id) : null);
      section.indices = [...current.previewIndices];
      Object.entries(current.previewSections ?? {}).forEach(([id,indices]) => {
        const neighbor = sections.find(item => item.id === Number(id));
        if (neighbor) neighbor.indices = [...indices];
      });
    }
    render();
    if (section && current.originalIndices.join(',')!==section.indices.join(',')) logUser(current.mode==='move-section'?'section.move':'section.resize',{section_id:section.id,edge:current.edge ?? null,before_indices:current.originalIndices,after_indices:[...section.indices]});
    return;
  }
  if (current.mode === 'swap') {
    // Element dragging is reserved for transferring into empty spaces.
    return;
  }
  if (!current.dragging) {
    if (current.index >= 0) {
      const innermost = sections.filter(section=>section.indices.includes(current.index)).sort((a,b)=>a.indices.length-b.indices.length)[0];
      choose(innermost?.indices ?? [current.index]);
    }
    else deselect();
    return;
  }
  let indices = dragIndices(current, pointerPoint(event).x, pointerPoint(event).y);
  if (current.mode === 'select-inner') indices = indices.filter(index => current.containingRange.indices.includes(index));
  if (indices.length) choose(indices,current.mode === 'select-inner' ? current.containingRange : null);
});
main.addEventListener('pointercancel', clearDrag);
main.addEventListener('lostpointercapture', clearDrag);
main.addEventListener('keydown', event => {
  const border = event.target.closest('.section-border-hit');
  if (border && (event.key === 'Enter' || event.key === ' ')) {
    event.preventDefault();
    const id = Number(border.dataset.borderSection);
    if (event.ctrlKey || event.metaKey) toggleSectionSelection(sections.find(section => section.id === id));
    else if (!selected.has(id) || selected.size !== 1) { checkpoint(); focusSection(sections.find(section => section.id === id)); render(); logUser('section.select',{section_id:id}); }
    return;
  }
  const index = cells.indexOf(event.target);
  if (index >= 0 && (event.key === 'Enter' || event.key === ' ')) { event.preventDefault(); const containing=sections.filter(section=>section.indices.includes(index)).sort((a,b)=>a.indices.length-b.indices.length)[0]; choose(containing?.indices ?? [index]); }
  if (event.key === 'Escape') deselect();
});
window.addEventListener('resize', render);
window.addEventListener('scroll', render);
window.addEventListener('resize', positionComparisonMarkers);
window.addEventListener('scroll', positionComparisonMarkers);

function clearActionPreview() {
  cells.forEach(cell => {
    cell.classList.remove('is-action-preview');
    cell.style.removeProperty('--preview-color');
  });
  layer.querySelectorAll('.is-action-preview').forEach(box => box.classList.remove('is-action-preview'));
}
function previewRecordedAction(action,roles) {
  clearActionPreview();
  const bindings=toolBindings({roles,steps:[action]},id=>sections.find(section=>section.id===id),sections.filter(section=>selected.has(section.id)),section=>availableIndices(section.indices,lockedIndices));
  const section=bindings?.get(action.role);
  if (!section || (action.type==='split' && availableIndices(section.indices,lockedIndices).length<2)) return;
  const values = cells.map(cell => Number(cell.textContent));
  const mark = (indices,owner) => {
    for (const index of indices) {
      if (index == null || !cells[index]) continue;
      cells[index].classList.add('is-action-preview');
      cells[index].style.setProperty('--preview-color',owner.color);
    }
  };
  const markSection = owner => {
    const box = [...layer.children].find(item => Number(item.dataset.sectionId) === owner.id);
    box?.classList.add('is-action-preview');
  };
  if (action.type === 'split' || action.type === 'merge' || action.type === 'transfer') {
    for (const role of action.sourceRoles ?? [action.role]) {const owner=bindings.get(role);if(owner){mark(owner.indices,owner);markSection(owner);}}
  } else if (action.type === 'highlight') {
    const indices = availableIndices(section.indices,lockedIndices);
    if (!indices.length) return;
    const value = Math[action.kind](...indices.map(index => values[index]));
    mark(indices.filter(index => values[index] === value),section);
  } else if (action.type === 'compare') {
    const other = sections.find(item => item.id === roles[action.otherRole]?.sectionId);
    if (!other) return;
    const left = resolveSelector(availableIndices(section.indices,lockedIndices),action.left,values);
    const right = resolveSelector(availableIndices(other.indices,lockedIndices),action.right,values);
    mark([left],section);
    mark([right],other);
  } else if (action.type === 'lock') {
    const indices = action.locked ? availableIndices(section.indices,lockedIndices) : section.indices.filter(index => lockedIndices.has(index));
    mark([resolveSelector(indices,action.element,values)],section);
  } else if (action.type === 'reset-position') {
    const copies = structuredClone(sections);
    const copy = copies.find(item => item.id === section.id);
    if (resetOneSection(copy,copies,lockedIndices,cells.length)) {
      mark(copy.indices,section);
      markSection(section);
    }
  } else if (action.type === 'move' || action.type === 'resize') {
    const indices = editRange(section.indices,action,cells.length);
    const neighbor = action.neighborRole === undefined ? null : sections.find(item => item.id === roles[action.neighborRole]?.sectionId);
    if (!indices || !validSectionRange(section,indices,sections,neighbor ? [neighbor.id] : [])) return;
    if (neighbor) {
      const adjacent = action.edge === 'left' ? neighbor.indices.at(-1) === section.indices[0]-1 : neighbor.indices[0] === section.indices.at(-1)+1;
      if (!adjacent) return;
      const start = action.edge === 'left' ? neighbor.indices[0] : indices.at(-1)+1;
      const end = action.edge === 'left' ? indices[0]-1 : neighbor.indices.at(-1);
      if (end < start) return;
      const otherIndices = Array.from({length:end-start+1},(_,index) => start+index);
      if (!validSectionRange(neighbor,otherIndices,sections,[section.id])) return;
      mark(otherIndices,neighbor);
      markSection(neighbor);
    }
    mark(indices,section);
    markSection(section);
  }
}
const recorder = createRecorder({
  automaticTools:true,
  toolSpaceRoot:world,
  toolSpaceBounds:()=>worldRect(array),
  activity:{
    start:(tool,bindings,context)=>activity?.startTool(tool,bindings,context),
    queueStart:(queue,tools,repeat,context)=>activity?.startQueue(queue,tools,repeat,context),
    queueEnd:(status,result)=>activity?.endQueue(status,result),
    step:(action,bindings,result,status)=>activity?.record('tool.step',{action,bindings},result,{status}),
    end:status=>activity?.endTool(status),
    created:tool=>logUser('tool.create',{tool}),
    collected:tool=>collectedTools.push(structuredClone(tool)),
    removed:targetSeq=>{if(Number.isInteger(targetSeq))activity?.history('history.undo',targetSeq);logUser('recording.remove_step');}
  },
  surface:main,
  previewAction:previewRecordedAction,
  clearActionPreview,
  captureScene,
  restoreScene,
  checkpoint,
  stateKey:() => JSON.stringify({values:cells.map(cell => cell.textContent),sections:sections.map(section => [section.id,section.indices]),locked:[...lockedIndices]}),
  selected:() => sections.find(section => selected.has(section.id)),
  selectedAll:()=>sections.filter(section=>selected.has(section.id) && section.indices.length),
  split:section=>emptySpaces.split(section),
  merge:sources=>{
    const rects=sources.flatMap(source=>source.indices.map(index=>worldRect(cells[index])));
    const center=(Math.min(...rects.map(rect=>rect.left))+Math.max(...rects.map(rect=>rect.right)))/2;
    const width=worldRect(cells[sources[0].indices[0]]).width+24;
    return emptySpaces.createRelated('merge',sources,[{x:center-width/2,y:Math.max(...rects.map(rect=>rect.bottom))+88}])[0].id;
  },
  transfer:(section,spaceId,selector)=>{
    if (spaceId===undefined || !emptySpaces.space(spaceId)) return null;
    const index=resolveSelector(availableIndices(section.indices,lockedIndices),selector,cells.map(cell=>Number(cell.textContent)));
    return index===null ? null : moveToEmptySpace(index,spaceId,section.id,selector);
  },
  elementId:index=>cells[index]?.dataset.cellId ?? null,
  values:() => cells.map(cell => Number(cell.textContent)),
  locked:index => lockedIndices.has(index),
  available:section => availableIndices(section.indices,lockedIndices),
  validateRange:(section,indices,ignoreIds = []) => validSectionRange(section,indices,sections,ignoreIds),
  resetPosition:section => {
    if (!resetOneSection(section,sections,lockedIndices,cells.length)) return false;
    previousSectionRanges.delete(section.id);
    render();
    return true;
  },
  setLocked:(index,locked) => locked ? lockedIndices.add(index) : lockedIndices.delete(index),
  focus:section => { focusSection(section); render(); },
  clearHighlight:clearExtremaHighlight,
  showComparison:(source,target,left,right,operator,matches,selectors) => openSwapComparison({index:left,sourceSectionId:source.id},right,{source,target,operator,matches,selectors}),
  hideComparison:closeSwapComparison,
  highlight:(section,kind) => { extremaHighlight = {sectionId:section.id,kind}; renderSections(); },
  render,
  beforeRun:() => { closeSwapComparison(); clearDrag(); clearExtremaHighlight(); checkpoint(); },
  afterRun:refreshHistory,
  swap:(left,right) => commitSwap({index:left,rects:cells.map(cell => worldRect(cell))},right),
  byId:id => sections.find(section => section.id === id),
  atPoint:(x,y) => {
    ({x,y}=viewport.point(x,y));
    const index = cells.findIndex(cell => {const rect=worldRect(cell);return x>=rect.left && x<=rect.right && y>=rect.top && y<=rect.bottom;});
    return sections.find(section => selected.has(section.id) && section.indices.includes(index))
      ?? sections.filter(section => section.indices.includes(index)).sort((a,b) => a.indices.length-b.indices.length)[0];
  }
});
emptySpaces = createEmptySpaces({
  root:world,
  surface:main,
  captureScene,
  section:id=>sections.find(section=>section.id===id),
  retireEmptySections,
  onSplit:(source,outputs,beforeScene)=>{
    recorder.split(source,outputs,beforeScene);
    const first=outputs.find(Boolean);
    if (first) focusSection(first);
    recorder.refresh();
    logUser('split',{source_section_id:source.id,output_section_ids:outputs.map(section=>section?.id ?? null)});
  },
  onSpaceChange:(type,params)=>logUser(type,params),
  onMerge:(sources,spaceId,beforeScene)=>{recorder.merge(sources,spaceId,beforeScene);logUser('merge.prepare',{source_section_ids:sources.map(section=>section.id),space_id:spaceId});},
  settleLayout:()=>{
    [...cells,...layer.children,...main.querySelectorAll('.empty-space,.array-floor-frame')]
      .forEach(element=>element.getAnimations().forEach(animation=>animation.cancel()));
  },
  rowGap:()=>innerWidth<=600 ? 6 : 10,
  layoutRow:(level,tokens,center,spaceId)=>placeRow(`floor:${level}:space:${spaceId}`,tokens,center),
  canTransferTo:id=>sections.some(section=>selected.has(section.id) && availableIndices(section.indices,lockedIndices).length
    && emptySpaces?.canAccept(id,{sectionId:section.id,color:section.color})),
  requestTransfer:openSpaceTransfer,
  floorSections:tokens=>{
    const positions=new Map(tokens.filter(Boolean).map((token)=>[token,tokens.indexOf(token)]));
    return sections.map(section=>({indices:displayedIndices(section).flatMap(index=>{
      const position=positions.get(cells[index]?.dataset.cellId);
      return position === undefined ? [] : [position];
    })})).filter(section=>section.indices.length);
  },
  mainRows:()=>[...new Set(mainCells.map(cell=>cell.dataset.rowId))],
  spaceRows:id=>[...new Set(cells.filter(cell=>Number(cell.dataset.spaceId)===id).map(cell=>cell.dataset.rowId))],
  sectionCellBounds:id=>{
    const section=sections.find(section=>section.id===id);
    return section ? availableIndices(section.indices,lockedIndices).map(index=>worldRect(cells[index])) : [];
  },
  floorBounds:()=>worldRect(document.querySelector('.array')),
  rowBounds:rowId=>{
    const indices=rowIndices(rowId);
    if (!indices.length) return null;
    const rects=cells.map(cell=>worldRect(cell));
    const views=sections.filter(section=>section.rowId===rowId && displayedIndices(section).length).map(section=>({...section,indices:displayedIndices(section)}));
    const bounds=[...indices.map(index=>rects[index]),...views.map(section=>sectionVisualBounds(section,views,rects,gesture?.mode==='resize'?gesture:null))];
    return {left:Math.min(...bounds.map(rect=>rect.left))-8,right:Math.max(...bounds.map(rect=>rect.right))+8,
      top:Math.min(...bounds.map(rect=>rect.top))-8,bottom:Math.max(...bounds.map(rect=>rect.bottom))+8};
  },
  sectionLevel:id=>{
    const section=sections.find(section=>section.id===id);
    return section?.rowId?.startsWith('floor:') ? Number(section.rowId.split(':')[1]) : 0;
  },
  allocateCellId:()=>`cell:${nextCellId++}`,
  readSpace:id=>{
    const element=emptySpaces?.elements().find(element=>Number(element.dataset.spaceId)===id);
    if (!element) return null;
    const values=[...element.querySelectorAll('.empty-space-value')];
    return {values:values.map(cell=>Number(cell.textContent)),cellIds:values.map(cell=>cell.dataset.cellId)};
  },
  registerSpaces:(spaces,elements)=>rebuildRegistry(elements,spaces),
  render,
  extractSection:extractSectionValues,
  sectionCellIds:id=>{const section=sections.find(section=>section.id===id);return section ? availableIndices(section.indices,lockedIndices).map(index=>cells[index].dataset.cellId) : [];},
  sectionValues:id=>{
    const section=sections.find(section=>section.id===id);
    return section ? availableIndices(section.indices,lockedIndices).map(index=>Number(cells[index].textContent)) : [];
  },
  sourceBounds:id=>{
    const views = sections.filter(section=>displayedIndices(section).length).map(section=>({...section,indices:[...displayedIndices(section)]}));
    const section = views.find(section=>section.id===id);
    return section ? sectionVisualBounds(section,views,cells.map(cell=>worldRect(cell)),gesture?.mode==='resize'?gesture:null) : null;
  },
  sectionExists:id=>sections.some(section=>section.id===id && section.indices.length),
  nextColor:excluded=>{
    for (let i=0;i<colors.length;i++) {
      const color=colors[colorIndex++ % colors.length];
      if (!excluded.includes(color) && !sections.some(section=>section.color===color)) return color;
    }
    return `hsl(${(colorIndex++*137.508)%360} 74% 74%)`;
  },
  point:(x,y)=>viewport.point(x,y),
  rect:worldRect,
  checkpoint,
  cellSize:() => {const compact=innerWidth<=600;return (Math.min(744,Math.max(240,innerWidth-40))-(compact ? 16 : 24)-(compact ? 6 : 10)*5)/6;}
});
viewport.setBackgroundClick(() => { clearDrag(); emptySpaces.cancelPendingSplits(); clearExtremaHighlight(); deselect(); });
render();

activity = createWorkbenchActivity(activityState);
bindWarehouse(activity,recorder);
