using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 물건을 실어 나르는 설비(벨트·교차로·분류기·분배기)의 공통 부모.
    /// 이동·간격 유지·막힘(앞이 막히면 뒤도 멈춤) 처리는 전부 여기 있다.
    /// </summary>
    /// <remarks>
    /// 템플릿 메서드 패턴: 큰 흐름(Tick, TryAccept)은 부모가 정하고, 달라지는 부분만 자식이 채운다.
    ///  자식이 정하는 것은 딱 둘:
    ///   - CanAcceptFrom : 어느 쪽에서 들어오는 걸 받나
    ///   - ChooseExit    : 들어온 물건을 어느 쪽으로 내보내나
    ///  → 새 분류기(예: 모양 분류기)는 ChooseExit 하나만 쓰면 된다.
    ///
    /// 칸 안의 위치 표현: Progress 0 = 들어온 가장자리, 1 = 나가는 가장자리.
    /// 물건 사이 최소 간격 = 1 / MaxItems (한 칸에 2개면 0.5).
    /// 화면(TransportFacilityView)은 Progress를 보고 물건 모델 위치를 보간한다.
    /// </remarks>
    public abstract class TransportFacility : Facility, IItemReceiver
    {
        /// <summary>이 칸 위를 지나가는 물건 하나의 상태.</summary>
        public sealed class Transit
        {
            public Item Item;
            /// <summary>들어온 쪽(이 설비 기준).</summary>
            public Direction EnteredFrom;
            /// <summary>나갈 쪽. 들어오는 순간 정해서 바뀌지 않는다(중간에 분류기 설정을 바꿔도 이미 탄 물건은 그대로).</summary>
            public Direction ExitTo;
            /// <summary>0 = 들어온 가장자리, 1 = 나가는 가장자리.</summary>
            public float Progress;
        }

        // [0] = 가장 앞(먼저 들어온 것, 출구에 가장 가까움). 뒤로 갈수록 나중에 들어온 것.
        private readonly List<Transit> _transits = new List<Transit>();

        protected virtual bool IndependentAxes => false;
        private int Lane(Direction side) => IndependentAxes && (side == Direction.Left || side == Direction.Right) ? 1 : 0;

        protected TransportFacility(FacilitySpec spec) : base(spec) { }

        /// <summary>지금 이 칸 위의 물건들(읽기용). 화면이 위치를 그릴 때 쓴다.</summary>
        public IReadOnlyList<Transit> Transits => _transits;

        /// <summary>한 칸에 동시에 있을 수 있는 물건 수. 에셋 Capacity → 없으면 BalanceSettings.Belt.ItemsPerTile.</summary>
        protected int MaxItems => Spec.Capacity > 0 ? Spec.Capacity : Math.Max(1, Ctx.Settings.Belt.ItemsPerTile);

        /// <summary>물건 사이 최소 간격(Progress 단위).</summary>
        protected float Spacing => 1f / MaxItems;

        /// <summary>한 칸 지나가는 데 걸리는 시간(초). 빠른 벨트를 만들려면 자식에서 override.</summary>
        protected virtual float SecondsPerTile => Ctx.Settings.Belt.SecondsPerTile;

        /// <summary>이 쪽에서 들어오는 물건을 받을 수 있는가. 기본: 앞쪽(출구)만 빼고 다 받음.</summary>
        protected virtual bool CanAcceptFrom(Direction fromSide) => fromSide != Facing;

        /// <summary>
        /// 이 물건을 이 쪽에서 받을 수 있는가. 기본은 방향만 본다(CanAcceptFrom).
        /// 물건에 따라 받을지 말지 달라지는 설비(분류기: 갈 곳 없는 물건은 안 받음)만 override.
        /// </summary>
        protected virtual bool CanAccept(Item item, Direction fromSide) => CanAcceptFrom(fromSide);

        /// <summary>들어온 물건을 어느 쪽으로 내보낼지. 들어오는 순간 한 번 정한다.</summary>
        protected abstract Direction ChooseExit(Item item, Direction enteredFrom);

        /// <summary>
        /// 이웃이 물건을 밀어 넣을 때. 거절 조건: 그 방향·그 물건은 안 받음 / 꽉 참 / 맨 뒤 물건이 아직 입구에 너무 가까움.
        /// 거절당한 쪽은 물건을 들고 있다가 다음 스텝에 다시 민다(= 막힘이 뒤로 전파됨).
        /// </summary>
        public bool TryAccept(Item item, Direction fromSide)
        {
            if (!CanAccept(item, fromSide)) return false;   // 방향 + (분류기면) 물건까지 확인
            // 같은 차선(교차 벨트면 가로/세로 따로)의 물건만 세서 개수·간격 확인
            int count = 0;
            foreach (var transit in _transits)
            {
                if (Lane(transit.EnteredFrom) != Lane(fromSide)) continue;
                if (++count >= MaxItems || transit.Progress < Spacing) return false;
            }

            _transits.Add(new Transit
            {
                Item = item,
                EnteredFrom = fromSide,
                ExitTo = ChooseExit(item, fromSide),
                Progress = 0f,
            });
            return true;
        }

        /// <summary>매 스텝: 물건들을 앞으로 밀고, 끝에 닿은 맨 앞 물건을 다음 칸에 넘겨 본다.</summary>
        public override void Tick(float dt)
        {
            if (_transits.Count == 0) return;
            AdvanceLane(0, dt);
            if (IndependentAxes) AdvanceLane(1, dt);
        }

        private void AdvanceLane(int lane, float dt)
        {
            float limit = 1f;
            int first = -1;
            float step = dt / SecondsPerTile;   // 이번 스텝에 갈 수 있는 거리(Progress 단위)
            for (int i = 0; i < _transits.Count; i++)
            {
                var t = _transits[i];
                if (Lane(t.EnteredFrom) != lane) continue;
                if (first < 0) first = i;
                t.Progress = Math.Max(t.Progress, Math.Min(t.Progress + step, limit));
                limit = t.Progress - Spacing;
            }

            // 끝에 닿은 맨 앞 물건부터 다음 칸으로 넘긴다. 못 넘기면 그대로 막힘(뒤 물건들도 위 루프에서 멈춤).
            if (first < 0) return;
            var head = _transits[first];
            if (head.Progress >= 1f && TryPush(head.ExitTo, head.Item)) _transits.RemoveAt(first);
        }

        /// <summary>하루 끝: 위에 있던 물건 전부 반송.</summary>
        public override void OnDayEnd(List<Item> leftovers)
        {
            foreach (var t in _transits) leftovers?.Add(t.Item);
            _transits.Clear();
        }
    }
}
