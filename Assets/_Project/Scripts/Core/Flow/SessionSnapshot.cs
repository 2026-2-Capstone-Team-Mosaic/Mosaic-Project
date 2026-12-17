using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 그 순간의 배치·돈·만족도 "사진". 재도전에 쓴다.
    ///  - 정비 시작 때 찍은 사진 → "그날 정비부터 다시"(RetryBuild)
    ///  - 운영 시작 때 찍은 사진 → "그날 운영 다시, 배치 그대로"(RetryRun)
    /// </summary>
    /// <remarks>
    /// 설비 객체를 통째로 복사하지 않고 "다시 지을 수 있는 정보"(Spec Id, 위치, 방향, 설정값)만 저장한다.
    /// 복원은 전부 철거 → 기록대로 다시 설치. 이렇게 하면 설비 내부 상태(벨트 위 물건 등)가 섞여 들어올 일이 없다.
    /// 물건·주문은 저장 안 한다: 재도전하면 DayContext를 새로 만들어 난수가 처음부터 다시 돌기 때문에
    /// 같은 물건·주문이 저절로 똑같이 다시 나온다.
    /// 나중에 세이브/로드를 만들면 이걸 JSON으로 저장하면 된다(필드가 전부 단순 값).
    /// </remarks>
    public sealed class SessionSnapshot
    {
        /// <summary>설비 하나를 다시 짓는 데 필요한 정보.</summary>
        public sealed class FacilityRecord
        {
            /// <summary>어떤 설비(FacilitySpec.Id).</summary>
            public string SpecId;
            public GridPos Position;
            public Direction Facing;
            public ConveyorFlow? BeltFlow;
            public ConveyorFlow? CrossingFlow;
            public ConveyorConnections BeltConnections;
            public bool ExplicitBeltPlacement;
            /// <summary>지은 날. 철거 환불율(당일 100% / 이후 50%) 계산에 필요해서 같이 저장.</summary>
            public int BuiltOnDay;
            /// <summary>출고구 이름 등.</summary>
            public string Tag;
            /// <summary>분류기 출구 방향 같은 플레이어 설정값. 설정이 없는 설비면 null.</summary>
            public Dictionary<string, float> Settings;
        }

        private GridPos[] _regions = System.Array.Empty<GridPos>();
        private int _nextItemNumber;
        public float Money;
        public float Satisfaction;
        public readonly List<FacilityRecord> Facilities = new List<FacilityRecord>();

        /// <summary>지금 상태를 찍는다.</summary>
        public static SessionSnapshot Capture(GameSession session)
        {
            var snap = new SessionSnapshot
            {
                _regions = session.Expansion.Capture(),
                _nextItemNumber = session.Context.Items.NextNumber,
                Money = session.Economy.Money,
                Satisfaction = session.Satisfaction.Value,
            };

            foreach (var f in session.Grid.Facilities)
            {
                var record = new FacilityRecord
                {
                    SpecId = f.Spec.Id,
                    Position = f.Position,
                    Facing = f.Facing,
                    BuiltOnDay = f.BuiltOnDay,
                    Tag = f.Tag,
                };
                if (f is BeltFacility belt)
                {
                    record.BeltFlow = belt.Flow;
                    record.CrossingFlow = belt.CrossingFlow;
                    record.BeltConnections = belt.Connections;
                    record.ExplicitBeltPlacement = belt.ExplicitPlacement;
                }
                // 설정이 있는 설비(분류기 등)만 설정값을 딕셔너리로 받아 둔다.
                if (f is IConfigurableFacility configurable)
                {
                    record.Settings = new Dictionary<string, float>();
                    configurable.WriteSettings(record.Settings);
                }
                snap.Facilities.Add(record);
            }
            return snap;
        }

        /// <summary>찍어 둔 상태로 되돌린다: 전부 철거 → 기록대로 재설치 → 돈·만족도 복원.</summary>
        public void Restore(GameSession session)
        {
            session.Placement.ClearAll();
            session.Context.Items.NextNumber = _nextItemNumber;
            session.Expansion.Restore(_regions);
            foreach (var r in Facilities)
            {
                var spec = session.FindSpec(r.SpecId);
                if (spec == null) continue;   // 그사이 카탈로그에서 빠진 설비면 건너뜀
                // PlaceRestored = 돈 안 빼고, 해금·정비단계 검사 없이 그대로 놓는 설치
                var facility = session.Placement.PlaceRestored(spec, r.Position, r.Facing, r.BuiltOnDay, r.Tag,
                    r.BeltFlow, r.BeltConnections, r.ExplicitBeltPlacement, r.CrossingFlow);
                if (facility is IConfigurableFacility configurable && r.Settings != null)
                    configurable.ReadSettings(r.Settings);
            }
            // 돈·만족도는 설치가 끝난 뒤 덮어쓴다(설치 과정에서 생긴 변화가 남지 않게).
            session.Economy.SetMoney(Money);
            session.Satisfaction.SetValue(Satisfaction);
        }
    }
}
