using System.Collections.Generic;
using System.Linq;
using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 게임 데이터 목차. 씬에는 이 에셋 하나만 연결하면 된다(GameBootstrap.database).
    /// 설비 목록, Day 목록, 밸런스, 맵을 한 곳에서 찾게 해 준다.
    /// 만들기: Project 창 우클릭 → Create → Mosaic → Game Database
    /// </summary>
    /// <remarks>
    /// 에셋 연결 구조:
    ///  GameDatabase ─┬─ balance         → BalanceConfig 에셋 1개
    ///                ├─ facilities      → FacilityDefinition 에셋 여러 개
    ///                ├─ days            → DayDefinition 에셋 여러 개 (Day 1~6)
    ///                ├─ randomDayTemplate → DayDefinition 1개 (7일차부터 이걸 복사해 무작위로)
    ///                └─ map, playgroundMap → 모드별 크기, 입고·출고구 위치, 벽
    /// </remarks>
    [CreateAssetMenu(menuName = "Mosaic/Game Database", fileName = "GameDatabase")]
    public sealed class GameDatabase : ScriptableObject
    {
        [Tooltip("밸런스 숫자 에셋. 비우면 코드 기본값")]
        [SerializeField] private BalanceConfig balance;
        [Tooltip("게임에 나오는 모든 설비(입고구·출고구 포함)")]
        [SerializeField] private List<FacilityDefinition> facilities = new List<FacilityDefinition>();
        [Tooltip("기획된 Day들. 순서 상관없음(각 에셋의 Day 번호로 찾음)")]
        [SerializeField] private List<DayDefinition> days = new List<DayDefinition>();
        [Tooltip("Day 목록 이후(7일차+)에 쓸 무작위 Day의 틀. 비우면 목록이 끝나면 더 진행 불가")]
        [SerializeField] private DayDefinition randomDayTemplate;
        [Tooltip("Day 모드 맵과 시작 배치")]
        [SerializeField] private MapLayout map = new MapLayout();
        [Tooltip("플레이그라운드 전용 맵과 고정 입출고구")]
        [SerializeField] private MapLayout playgroundMap = new MapLayout();

        // Id → 설비 에셋 캐시. 처음 찾을 때 만들고, 인스펙터에서 목록을 바꾸면(OnValidate) 버린다.
        private Dictionary<string, FacilityDefinition> _byId;

        /// <summary>밸런스 숫자. 에셋을 안 넣었으면 코드 기본값으로 새로 만든다.</summary>
        public BalanceSettings Balance => balance != null ? balance.Settings : new BalanceSettings();
        public IReadOnlyList<FacilityDefinition> Facilities => facilities;
        public IReadOnlyList<DayDefinition> Days => days;
        public MapLayout Map => map;
        public MapLayout PlaygroundMap => playgroundMap;

        /// <summary>
        /// 설비 Id → 에셋. Core의 Facility(Spec.Id)로부터 프리팹·아이콘을 찾을 때 쓴다(GridView 등).
        /// 같은 Id가 두 개면 ToDictionary가 예외를 낸다 → 에셋 Id 중복을 바로 알 수 있음.
        /// </summary>
        public FacilityDefinition FindFacility(string id)
        {
            if (_byId == null) _byId = facilities.Where(f => f != null).ToDictionary(f => f.Spec.Id);
            return id != null && _byId.TryGetValue(id, out var def) ? def : null;
        }

        /// <summary>Day 번호로 에셋 찾기(시작 카드 문구 등 화면용 정보가 필요할 때). 지금은 쓰는 곳 없음.</summary>
        public DayDefinition FindDay(int day) => days.FirstOrDefault(d => d != null && d.Settings.Day == day);

        /// <summary>
        /// Core가 쓸 Day 공급자를 조립한다: 기획 Day 목록(Scripted) → 없는 날은 무작위(Random).
        /// </summary>
        public IDayProvider CreateDayProvider()
        {
            IDayProvider fallback = randomDayTemplate != null
                ? new RandomDayProvider(randomDayTemplate.Settings, Balance.BaseSeed)
                : null;
            return new ScriptedDayProvider(days.Where(d => d != null).Select(d => d.Settings), fallback);
        }

        // 인스펙터에서 값이 바뀌면 캐시 무효화.
        private void OnValidate() => _byId = null;
    }
}
