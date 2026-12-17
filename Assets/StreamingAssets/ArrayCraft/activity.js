import {createActivityLog, activeActivityEvents} from './activity-log.js?v=121';
// Keep layout, DOM coordinates and inferred intent out of algorithm evidence.
export function captureActivityState({cells, sections, lockedIndices, selected, spaces}) {
  const ids = indices => indices.map(index => cells[index]?.dataset.cellId).filter(Boolean);
  return {
    elements:cells.map(cell => ({id:cell.dataset.cellId,value:Number(cell.textContent),row_id:cell.dataset.rowId})),
    sections:sections.map(section => ({id:section.id,parent_id:section.parentId ?? null,element_ids:ids(section.indices),origin:section.origin ?? null,placement:section.placement ?? null})),
    locked_element_ids:ids([...lockedIndices]),
    selected_section_ids:[...selected],
    spaces:(spaces?.spaces ?? []).map(space => ({id:space.id,element_ids:space.cellIds ?? [],relation:space.relation ? {type:space.relation.type,section_ids:space.relation.sectionIds,part:space.relation.part} : null,pending_split:(spaces.splitGroups ?? []).some(group=>!group.done && [group.leftId,group.rightId].includes(space.id))}))
  };
}
// 플레이그라운드 세션 안에서만 비교 단계와 undo 분기를 보관한다.
export function createWorkbenchActivity(readState) {
  const subscribers=new Set();
  let invocation=null, queueRun=null;
  const log=createActivityLog({initialState:readState(),appVersion:'v2',sessionId:'playground'});
  function record(type, params = {}, result = {}, options = {}) {
    const event=log.append(type,readState(),{source:invocation ? 'tool' : 'user',invocationId:invocation,...options,params,result});
    for(const listener of subscribers){try{listener(structuredClone(event));}catch{console.error('Activity subscriber failed');}}
    return event;
  }
  return {
    head:log.head,
    state:()=>structuredClone(readState()),
    subscribe(listener){subscribers.add(listener);return ()=>subscribers.delete(listener);},
    record,
    user(type,params,result,options) { if (!invocation) return record(type,params,result,options); },
    startQueue(queue,tools,repeat,context = {}) {
      const event = record('queue.start',{queue,tools,repeat,...context},{},{source:'user'});
      queueRun = `queue:${event.seq}`;
    },
    endQueue(status,result = {}) {
      try { record('queue.end',{queue_run_id:queueRun},result,{source:'system',status}); } finally { queueRun = null; }
    },
    startTool(tool,bindings,context = {}) {
      const event = record('tool.start',{tool,bindings,...(queueRun ? {queue_run_id:queueRun,queue_node_id:context.queue_node_id} : {})},{},{source:'user'});
      invocation = `call:${event.seq}`;
      return invocation;
    },
    endTool(status) {
      try { record('tool.end',{}, {},{status}); } finally { invocation = null; }
    },
    history(type,targetSeq) { return record(type,{}, {},{targetSeq}); },
    export:log.export,
    activeEvents:() => activeActivityEvents(log.export()),
    complete() { return record('session.complete'); }
  };
}
