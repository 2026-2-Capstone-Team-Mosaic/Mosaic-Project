// Completion requires the complete original data in one monotonic output row.
export function isSortingComplete(initial,current) {
  const original=initial?.elements,output=current?.elements;
  if(!Array.isArray(original) || !original.length || !Array.isArray(output) || output.length!==original.length)return false;
  if(current.spaces?.some(space=>space.pending_split))return false;
  const values=new Map(original.map(element=>[element.id,element.value])),seen=new Set();
  if(values.size!==original.length || typeof output[0]?.row_id!=='string')return false;
  let ascending=true,descending=true;
  const intact=output.every((element,index)=>{
    if(seen.has(element.id) || !values.has(element.id) || !Number.isFinite(element.value) || values.get(element.id)!==element.value || element.row_id!==output[0].row_id)return false;
    seen.add(element.id);
    if(index>0){ascending &&= output[index-1].value<=element.value;descending &&= output[index-1].value>=element.value;}
    return true;
  });
  return intact && (ascending || descending);
}
