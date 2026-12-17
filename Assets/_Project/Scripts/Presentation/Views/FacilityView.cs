using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 설비 3D 모델에 붙는 컴포넌트의 부모. Core의 Facility를 "읽기만" 하고 그린다(로직을 바꾸지 않음).
    /// 설비 종류별로 보여 줄 게 다르면 상속해서 Render만 채운다.
    /// 그림만 다른 설비(교차로, 분배기…)는 이 클래스를 그대로 쓰면 된다(프리팹 모양만 다르게).
    /// </summary>
    /// <remarks>
    /// 상속 구조:
    ///  FacilityView
    ///   ├─ TransportFacilityView (벨트 위 물건 그리기)
    ///   ├─ StorageFacilityView   (채움 기둥, 12/30)
    ///   ├─ InboundFacilityView   (대기 2/3)
    ///   └─ OutboundFacilityView  (이름, 주문 수, 꺼내는 중 표시)
    /// 이 클래스는 ISessionView가 아니다: GameBootstrap이 아니라 GridView가 설비마다 Bind(model, grid)를 불러 준다.
    /// </remarks>
    public class FacilityView : MonoBehaviour
    {
        [Tooltip("방향에 따라 회전할 부분(모델). 비우면 전체가 회전한다. 글자(TextMeshPro)는 이 밖에 두면 안 돌아간다.")]
        [SerializeField] private Transform rotatingPart;

        /// <summary>이 모델이 그리는 Core 설비.</summary>
        public Facility Model { get; private set; }
        /// <summary>좌표 변환·물건 풀 접근용.</summary>
        protected GridView Grid { get; private set; }
        protected Transform RotatingPart => rotatingPart;
        public virtual Transform PlacementModel => null;

        /// <summary>GridView.Spawn이 생성 직후 부른다. 위치·방향 맞추고 OnBind.</summary>
        public void Bind(Facility model, GridView grid)
        {
            Model = model;
            Grid = grid;
            ApplyFacing();
            OnBind();
        }

        /// <summary>회전 등 설비 상태가 바뀌었을 때(FacilityChanged 이벤트 → GridView가 부름).</summary>
        public virtual void OnModelChanged() => ApplyFacing();

        /// <summary>철거 직전. 빌려 쓴 물건 모델 등을 돌려줄 때 override.</summary>
        public virtual void OnUnbind() { }

        /// <summary>Bind 끝에 1번. 이름표처럼 안 바뀌는 글자를 여기서 세팅.</summary>
        protected virtual void OnBind() { }

        /// <summary>
        /// 매 프레임 그리기. 로직은 고정 스텝으로 돌고, 그림은 그 결과를 따라간다.
        /// 여기서 Core 값을 바꾸면 안 된다(읽기만).
        /// </summary>
        protected virtual void Render() { }

        // Update가 아니라 LateUpdate인 이유: SimulationRunner.Update에서 시뮬이 먼저 돈 "다음에" 그리려고.
        private void LateUpdate()
        {
            if (Model != null) Render();
        }

        private void ApplyFacing()
        {
            if (Model == null) return;
            transform.position = Grid.AreaCenter(Model.Position, Model.Size);
            if (!Model.Spec.Rotatable) return;   // 회전 불가 설비는 프리팹 방향 그대로
            (rotatingPart != null ? rotatingPart : transform).rotation = GridView.FacingToRotation(Model.Facing);
        }
    }
}
