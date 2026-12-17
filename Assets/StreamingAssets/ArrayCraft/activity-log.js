// Stored facts only. Model interpretations belong in a separate result document.
export const ACTIVITY_SCHEMA_VERSION = 1;
const clone = value => structuredClone(value);
const equal = (a,b) => JSON.stringify(a) === JSON.stringify(b);
export function applyActivityPatch(state, patch) {
  const result = clone(state);
  for (const key of patch.remove) delete result[key];
  for (const [key,value] of Object.entries(patch.set)) result[key] = clone(value);
  return result;
}
export function replayActivity(session, through = session.events.length) {
  if (session.schema_version !== ACTIVITY_SCHEMA_VERSION) throw new Error('Unsupported activity schema');
  if (!Number.isInteger(through) || through < 0 || through > session.events.length) throw new RangeError('Invalid activity sequence');
  let state = clone(session.initial_state);
  for (let index = 0; index < through; index++) {
    const event = session.events[index];
    if (event.seq !== index+1 || event.state_before !== index || event.state_after !== index+1) throw new Error('Broken activity sequence');
    state = applyActivityPatch(state,event.patch);
  }
  return state;
}
export function activeActivityEvents(session) {
  const events = [], seen = new Set();
  let seq = session.active_head;
  while (seq) {
    if (seen.has(seq)) throw new Error('Cyclic activity history');
    seen.add(seq);
    const event = session.events[seq-1];
    if (!event || event.seq !== seq) throw new Error('Missing activity parent');
    events.push(clone(event));
    seq = event.parent_seq;
  }
  return events.reverse();
}
export function createActivityLog({initialState, sessionId = globalThis.crypto.randomUUID(), appVersion, now = () => new Date().toISOString(), onChange = () => {}}) {
  let current = clone(initialState), head = 0;
  const session = {schema_version:ACTIVITY_SCHEMA_VERSION, session_id:sessionId, app_version:appVersion, started_at:now(), initial_state:clone(initialState), events:[], active_head:0};
  function append(type, state, {source = 'user', params = {}, result = {}, status = 'success', causedBy = null, invocationId = null, targetSeq} = {}) {
    if (!['user','tool','system'].includes(source) || !['success','blocked','error','cancelled'].includes(status)) throw new Error('Invalid activity outcome');
    if (typeof type !== 'string' || !type.length) throw new Error('Missing activity type');
    if (['history.undo','history.redo'].includes(type)) {
      if (!Number.isInteger(targetSeq) || targetSeq < 0 || targetSeq > session.events.length) throw new RangeError('Invalid history target');
    } else if (targetSeq !== undefined) throw new Error('History target only allowed for undo/redo');
    if (causedBy !== null && (!Number.isInteger(causedBy) || causedBy < 1 || causedBy > session.events.length)) throw new RangeError('Invalid activity cause');
    const next = clone(state), patch = {set:{},remove:[]};
    for (const key of Object.keys(current)) if (!Object.hasOwn(next,key)) patch.remove.push(key);
    for (const [key,value] of Object.entries(next)) if (!Object.hasOwn(current,key) || !equal(current[key],value)) patch.set[key] = value;
    const seq = session.events.length+1;
    const event = clone({seq, at:now(), type, source, status, parent_seq:head, state_before:seq-1, state_after:seq, caused_by:causedBy, invocation_id:invocationId, params:{...params,...(targetSeq === undefined ? {} : {target_seq:targetSeq})}, result, patch});
    session.events.push(event);
    current = next;
    head = targetSeq ?? seq;
    session.active_head = head;
    onChange();
    return clone(event);
  }
  return {append, head:() => head, export:() => clone(session), state:() => clone(current)};
}
