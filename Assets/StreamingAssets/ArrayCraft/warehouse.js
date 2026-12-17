import {isSortingComplete} from './sorting-completion.js';

// One byte per operand. Fixed positions are 0..5. A min/max operand
// searches only the indicated unlocked positions, including on new inputs.
const hex = n => n.toString(16).padStart(2,'0');
function operand(target, ids) {
  const kind=target.selector?.kind;
  if (kind==='min' || kind==='max') {
    const mask=target.available.reduce((bits,i)=>bits|(1<<i),0);
    return hex((kind==='min'?64:128)|mask);
  }
  return hex(ids.indexOf(target.element_id));
}

// A pair specifies where the lesser and greater values go. Only use the
// active branch, resolving cell IDs before each swap, never raw screen positions.
export function recipe(initial, current, events) {
  if (!isSortingComplete(initial,current) || initial.elements.length!==6) return null;
  const descending=current.elements[0].value>current.elements.at(-1).value;
  let code=descending?'D':'A';
  let ids=initial.elements.map(e=>e.id);
  for (const event of events) {
    const {type,params,result,status,patch}=event;
    const tool=type==='tool.step';
    const action=tool?params.action.type:type;
    const after=patch.set.elements?.map(e=>e.id) ?? ids;
    if (status==='success' && action==='compare') {
      const targets=tool?result.targets:params.targets;
      const op=tool?params.action.operator:params.operator;
      const [a,b]=(targets??[]).map(t=>operand(t,ids));
      if (a && b && a!==b && (op==='>' || op==='<'))
        code+=op==='>'?a+b:b+a;
    }
    if (status==='success' && action==='transfer') {
      // A transfer across k slots is represented by k adjacent comparisons.
      const order=ids.slice();
      for(let i=0;i<after.length;i++) {
        const index=order.indexOf(after[i]);
        for(let j=index;j>i;j--) {
          code+=descending?hex(j)+hex(j-1):hex(j-1)+hex(j);
          [order[j-1],order[j]]=[order[j],order[j-1]];
        }
      }
    }
    ids=after;
  }
  return code.length>1 && code.length<=4097 ? code : null;
}

export function bindWarehouse(activity,recorder) {
  const initial=activity.export().initial_state;
  const controls=document.createElement('div');
  controls.className='sorting-completion';
  controls.innerHTML='<button class="sorting-complete-button" disabled>완료</button><div class="craft-hint" role="status"></div>';
  const done=controls.firstChild, hint=controls.lastChild;
  const modal=document.createElement('dialog');
  modal.className='warehouse-confirm';
  modal.innerHTML='<h2>배열 창고에 적용</h2><strong></strong><p>품목 번호를 기준으로 여섯 칸씩 시연한 비교를 실행해요. 이동은 이웃 비교로 바꾸고, 남은 역순은 이웃 교환으로 정리해요.</p><div><button>계속 편집</button><button class="sorting-complete-button">창고에 적용</button></div>';
  document.body.append(controls,modal);
  const refresh=()=>{
    done.disabled=!isSortingComplete(initial,activity.state());
    hint.textContent=!done.disabled?'정렬이 끝났어요. 완료를 누르세요.':activity.state().selected_section_ids.length?'구간 아래 점에 마우스를 올려 비교 및 교환을 선택하세요.':'숫자들을 드래그해 비교할 구간을 선택하세요.';
  };
  activity.subscribe(refresh);
  refresh();
  let pending;
  done.onclick=()=>{
    recorder.stop();
    pending=recipe(initial,activity.state(),activity.activeEvents());
    if(!pending){hint.textContent='비교·이동을 1~1,024단계로 만들어 주세요.';return;}
    modal.querySelector('strong').textContent=(pending[0]==='A'?'오름차순':'내림차순')+'  ·  비교 '+(pending.length-1)/4+'개';
    modal.showModal();
  };
  const [back,apply]=modal.querySelectorAll('button');
  back.onclick=()=>modal.close();
  apply.onclick=()=>{
    if(!pending || pending!==recipe(initial,activity.state(),activity.activeEvents())) {
      modal.close();refresh();return;
    }
    activity.complete();
    parent.postMessage({type:'mosaic.array.apply',recipe:pending},location.origin);
  };
  parent.postMessage({type:'mosaic.array.ready'},location.origin);
}
