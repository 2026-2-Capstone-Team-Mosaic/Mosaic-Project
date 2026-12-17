export function rememberOrigin(indices,parent,locked = new Set(),count = 6,rowScope = null) {
  if (!parent) {
    const scope=rowScope ?? Array.from({length:count},(_,index)=>index);
    const available = scope.filter(index => !locked.has(index));
    return {edge:indices[0] === scope[0] ? 'left' : indices.at(-1) === scope.at(-1) ? 'right' : null,offset:Math.max(0,available.indexOf(indices[0])),root:true};
  }
  const available = parent.indices.filter(index => !locked.has(index));
  return {
    edge:indices[0] === parent.indices[0] ? 'left' : indices.at(-1) === parent.indices.at(-1) ? 'right' : null,
    offset:Math.max(0,available.indexOf(indices[0]))
  };
}
export function positionInParent(section,parent,locked,placement = section.origin) {
  if (!section.indices.length || !parent || parent.indices.length < 2) return null;
  const width = Math.min(section.indices.length,parent.indices.length-1);
  const first = parent.indices[0],last = parent.indices.at(-1);
  const available = parent.indices.filter(index => !locked.has(index));
  if (!available.length) return null;
  let start;
  if (placement.edge === 'left') {
    start = available.find(index => index+width-1 <= last);
  } else if (placement.edge === 'right') {
    const end = [...available].reverse().find(index => index-width+1 >= first);
    if (end !== undefined) start = end-width+1;
  } else {
    const desired = available[Math.min(placement.offset,available.length-1)];
    start = Math.max(first,Math.min(desired,last-width+1));
  }
  return start === undefined ? null : Array.from({length:width},(_,index) => start+index);
}
export function validSectionRange(section,indices,sections,ignoreIds = []) {
  if (!indices.length || (section.rowIndices && indices.some(index=>!section.rowIndices.includes(index)))) return false;
  const parent = sections.find(item => item.id === section.parentId);
  if (parent && (indices.length >= parent.indices.length || indices[0] < parent.indices[0] || indices.at(-1) > parent.indices.at(-1))) return false;
  const overlapsSibling = sections.some(item => item.id !== section.id && !ignoreIds.includes(item.id)
    && (item.parentId ?? null) === (section.parentId ?? null) && (item.rowId ?? 'main') === (section.rowId ?? 'main')
    && indices[0] <= item.indices.at(-1) && indices.at(-1) >= item.indices[0]);
  if (overlapsSibling) return false;
  return !sections.some(item => item.parentId === section.id) || indices.length >= 2;
}
export function sectionDomain(section,sections,count,ignoreIds = []) {
  const parent = sections.find(item => item.id === section.parentId);
  let left = parent?.indices[0] ?? section.rowIndices?.[0] ?? 0, right = parent?.indices.at(-1) ?? section.rowIndices?.at(-1) ?? count-1;
  for (const sibling of sections) {
    if (sibling.id === section.id || ignoreIds.includes(sibling.id) || (sibling.parentId ?? null) !== (section.parentId ?? null) || (sibling.rowId ?? 'main') !== (section.rowId ?? 'main')) continue;
    if (sibling.indices.at(-1) < section.indices[0]) left = Math.max(left,sibling.indices.at(-1)+1);
    if (sibling.indices[0] > section.indices.at(-1)) right = Math.min(right,sibling.indices[0]-1);
  }
  return {left,right};
}
export function resetDescendantPositions(sections,locked,rootId = null) {
  const changed = [];
  const visited = new Set();
  function reset(section) {
    if (visited.has(section.id)) return;
    visited.add(section.id);
    const parent = sections.find(item => item.id === section.parentId);
    if (!parent || !section.origin) return;
    reset(parent);
    const indices = positionInParent(section,parent,locked,section.origin);
    if (indices) {
      section.indices = indices;
      section.placement = {...section.origin};
      changed.push(section);
    }
  }
  for (const section of sections) if (rootId === null || section.id === rootId) reset(section);
  return changed;
}
export function followParentChanges(sections,locked,previous) {
  const visited = new Set();
  function follow(section) {
    if (visited.has(section.id)) return;
    visited.add(section.id);
    const parent = sections.find(item => item.id === section.parentId);
    if (!parent || !section.indices.length || !parent.indices.length) return;
    follow(parent);
    const before = previous.get(section.id);
    const beforeParent = previous.get(parent.id);
    if (!before || !beforeParent) return;
    if (before.join(',') !== section.indices.join(',')) {
      const available = parent.indices.filter(index => !locked.has(index));
      const offset = Math.max(0,available.indexOf(section.indices[0]));
      section.placement = {edge:null,offset};
    } else if (beforeParent.join(',') !== parent.indices.join(',')) {
      const indices = positionInParent(section,parent,locked,section.placement ?? section.origin);
      if (indices) section.indices = indices;
    }
  }
  sections.forEach(follow);
}

export function resetOneSection(section,sections,locked,count,{allowSiblingOverlap = false} = {}) {
  if (!section?.origin || !section.indices.length) return false;
  const parent = sections.find(item => item.id === section.parentId);
  let indices;
  if (parent) indices = positionInParent(section,parent,locked,section.origin);
  else {
    const scope=section.rowIndices ?? Array.from({length:count},(_,index)=>index);
    const available = scope.filter(index => !locked.has(index));
    const first=scope[0],last=scope.at(-1);
    const width = section.indices.length;
    let start;
    if (section.origin.edge === 'left') start = available.find(index => index+width-1 <= last);
    else if (section.origin.edge === 'right') {
      const end = [...available].reverse().find(index => index-width+1 >= first);
      if (end !== undefined) start = end-width+1;
    } else {
      const desired = available[Math.min(section.origin.offset,available.length-1)];
      if (desired !== undefined) start = available.filter(index => index+width-1 <= last).reduce((best,index) => best === undefined || Math.abs(index-desired) < Math.abs(best-desired) ? index : best,undefined);
    }
    if (start !== undefined) indices = Array.from({length:width},(_,index) => start+index);
  }
  const ignored = allowSiblingOverlap ? sections.filter(item => item.id !== section.id && (item.parentId ?? null) === (section.parentId ?? null)).map(item => item.id) : [];
  if (!indices || !validSectionRange(section,indices,sections,ignored)) return false;
  section.indices = indices;
  section.placement = {...section.origin};
  return true;
}

export function projectSectionRanges(sections,updates,locked) {
  const copies = structuredClone(sections);
  const previous = new Map(sections.map(section => [section.id,[...section.indices]]));
  for (const section of copies) if (updates[section.id]) section.indices = [...updates[section.id]];
  followParentChanges(copies,locked,previous);
  return Object.fromEntries(copies.map(section => [section.id,section.indices]));
}
