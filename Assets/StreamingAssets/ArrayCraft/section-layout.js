export function arrayRuns(tokens,slots = tokens) {
  const positions=new Map(slots.map((token,index)=>[token,index]));
  const runs=[];
  for (const token of tokens) {
    const last=runs.at(-1);
    if (!last || positions.get(token)!==positions.get(last.at(-1))+1) runs.push([token]);
    else last.push(token);
  }
  return runs;
}
export function layoutArrayRow({count,cellSize,gap,sections,center,previous,anchorIndex,tokens = []}) {
  const sectionGaps=boundaryGaps(sections,count);
  // Pending space outlines include 12px of padding on each side.
  for (let index=0;index<count-1;index++) {
    if (tokens.length===count && (tokens[index]===null || tokens[index+1]===null)) sectionGaps[index]=Math.max(sectionGaps[index],36-gap);
  }
  const sameTokens=previous?.tokens?.length===tokens.length && tokens.every((token,index)=>token===previous.tokens[index]);
  let retainedGaps=sameTokens ? [...(previous.retainedGaps ?? [])] : [];
  const gaps=sectionGaps.map((value,index)=>value+(retainedGaps[index] ?? 0));
  const metrics=arrayRowMetrics(count,cellSize,gap,gaps);
  const oldPositions=new Map((previous?.tokens ?? []).flatMap((token,index)=>token ? [[token,previous.left+previous.offsets[index]]] : []));
  if (count>0 && count<(previous?.offsets.length ?? 0) && tokens.length===count && tokens.every(token=>token && oldPositions.has(token))) {
    const positions=tokens.map(token=>oldPositions.get(token));
    const left=positions[0],offsets=positions.map(position=>position-left);
    const actualGaps=offsets.slice(1).map((offset,index)=>offset-offsets[index]-cellSize-gap);
    retainedGaps=actualGaps.map((value,index)=>Math.max(0,value-sectionGaps[index]));
    const width=offsets.at(-1)+cellSize;
    return {offsets,width,gaps:actualGaps,retainedGaps,anchorIndex,tokens:[...tokens],left,center:left+width/2};
  }
  let left=center-metrics.width/2;
  const survivor=tokens.findIndex(token=>token && oldPositions.has(token));
  if (!sameTokens && count>(previous?.offsets.length ?? Infinity) && survivor>=0) {
    left=oldPositions.get(tokens[survivor])-metrics.offsets[survivor];
  }
  if ((sameTokens || !tokens.length) && previous?.offsets.length === count && anchorIndex >= 0 && anchorIndex < count
      && (previous.anchorIndex === undefined || previous.anchorIndex === anchorIndex)) {
    left=previous.left+previous.offsets[anchorIndex]-metrics.offsets[anchorIndex];
  }
  return {...metrics,gaps,retainedGaps,anchorIndex,tokens:[...tokens],left,center:left+metrics.width/2};
}
// All array rows use the same cell size, base gap and section-boundary spacing.
export function arrayRowMetrics(count,cellSize,gap,gaps = []) {
  const offsets=[];
  let width=0;
  for (let index=0;index<count;index++) {
    offsets.push(width);
    width+=cellSize;
    if (index<count-1) width+=gap+(gaps[index] ?? 0);
  }
  return {offsets,width};
}
// Layout depends on existing section boundaries, never selection focus.
export function boundaryGaps(sections,count) {
  const gaps = Array(Math.max(0,count-1)).fill(0);
  for (const section of sections) {
    const left = section.indices[0],right = section.indices.at(-1);
    if (left > 0) gaps[left-1] += 12;
    if (right < count-1) gaps[right] += 12;
  }
  return gaps;
}
export function sectionVisualBounds(section,sections,rects,resize = null,skipDirectId = null,cache = new Map()) {
  if (cache.has(section.id)) return cache.get(section.id);
  const order = sections.findIndex(item => item.id === section.id);
  const depth = sections.slice(order+1).filter(item => item.indices.some(index => section.indices.includes(index))).length;
  const padding = 6+depth*6;
  const first = rects[section.indices[0]],last = rects[section.indices.at(-1)];
  const bounds = {left:first.left-padding,right:last.right+padding,top:first.top-padding,bottom:first.bottom+padding,padding};
  bounds.baseLeft = bounds.left;
  bounds.baseRight = bounds.right;
  cache.set(section.id,bounds);
  const direct = section.id !== skipDirectId ? resize?.bounds?.[section.id] : null;
  if (direct) {
    bounds.left = direct.left;
    bounds.right = direct.right;
    const own = section.id === resize.sectionId;
    const movingLeft = own ? resize.edge === 'left' : resize.edge === 'right';
    if (movingLeft) bounds.left += resize.resizeDelta ?? 0;
    else bounds.right += resize.resizeDelta ?? 0;
  } else {
    const parent = sections.find(item => item.id === section.parentId);
    if (parent) {
      const parentBounds = sectionVisualBounds(parent,sections,rects,resize,skipDirectId,cache);
      const placement = section.placement ?? section.origin;
      const atRight = placement?.edge === 'right' || (!placement?.edge && section.indices.at(-1) === parent.indices.at(-1));
      const delta = atRight ? parentBounds.right-parentBounds.baseRight : parentBounds.left-parentBounds.baseLeft;
      bounds.left += delta;
      bounds.right += delta;
    }
  }
  return bounds;
}

// Logical layout offsets exclude transient transforms from in-flight animation.
export function anchorOffsetAtIndex(offset,gaps,index) {
  return offset-gaps.reduce((sum,value) => sum+value,0)/2+gaps.slice(0,index).reduce((sum,value) => sum+value,0);
}
export function offsetForAnchor(anchor,gaps,index) {
  return anchor+gaps.reduce((sum,value) => sum+value,0)/2-gaps.slice(0,index).reduce((sum,value) => sum+value,0);
}
