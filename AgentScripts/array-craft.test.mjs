import test from 'node:test';
import assert from 'node:assert/strict';
import {recipe} from '../Assets/StreamingAssets/ArrayCraft/warehouse.js';
import {createWorkbenchActivity} from '../Assets/StreamingAssets/ArrayCraft/activity.js';

const elements=[38,27,43,3,9,82].map((value,id)=>({value,id,row_id:'main'}));
const initial={elements};
const ascending={elements:elements.toSorted((a,b)=>a.value-b.value)};
const descending={elements:ascending.elements.toReversed()};
const target=(id,kind,available)=>({element_id:id,selector:{kind},available});

test('unfinished or altered stock is rejected',()=>{
  const state=createWorkbenchActivity(()=>initial);
  state.user('compare',{operator:'>',targets:[target(0,'first'),target(3,'index')]});
  assert.equal(recipe(initial,initial,state.activeEvents()),null);
  assert.equal(recipe(initial,{elements:ascending.elements.slice(1)},state.activeEvents()),null);
});

test('manual selection preserves min masks and ID order across swaps and undo',()=>{
  let current=structuredClone(initial);
  const state=createWorkbenchActivity(()=>current);
  state.user('compare',{operator:'>',targets:[target(0,'first'),target(3,'min',[0,1,2,3,4,5])]});
  const items=current.elements;
  [items[0],items[3]]=[items[3],items[0]];
  state.user('swap');
  const saved=state.head();
  state.user('compare',{operator:'<',targets:[target(1,'first'),target(4,'last')]});
  state.history('history.undo',saved);
  state.user('compare',{operator:'>',targets:[target(1,'first'),target(4,'min',[1,2,3,4,5])]});
  [items[1],items[4]]=[items[4],items[1]];
  state.user('swap');
  state.user('compare',{operator:'>',targets:[target(2,'first'),target(1,'min',[2,3,4,5])]});
  current=ascending;
  state.user('swap');
  assert.equal(recipe(initial,current,state.activeEvents()),'A007f017e027c');
});

test('executed tools preserve comparison direction and skip cancelled steps',()=>{
  const state=createWorkbenchActivity(()=>initial);
  const args=[{action:{type:'compare',operator:'<'}},{targets:[target(0,'first'),target(5,'max',[0,1,2,3,4,5])]}];
  state.record('tool.step',...args,{status:'cancelled'});
  state.record('tool.step',...args);
  assert.equal(recipe(initial,descending,state.activeEvents()),'Dbf00');
});

test('transfer moves become conditional neighboring exchanges',()=>{
  let current=initial;
  const state=createWorkbenchActivity(()=>current);
  current=ascending;
  state.user('transfer');
  assert.equal(recipe(initial,ascending,state.activeEvents()),'A0203010200010304020301020203');
});
