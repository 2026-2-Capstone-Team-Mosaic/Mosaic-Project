// ───────────────────────────────────────────────────────────────
// [1단계 버전] 밸런스와 Day 목록만 있다.
//  2단계: 설비 정의 목록·맵 배치 추가(완성본)
// ───────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.Linq;
using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{   
    /// <summary>
    /// 게임 데이터 목차. 씬에는 이 에셋 하나만 연결하면 된다(GameBootstrap.database).
    /// 만들기: Project 창 우클릭 → Create → Mosaic → Game Database
    /// </summary>
    /// <remarks>
    /// 에셋 연결 구조:
    ///  GameDatabase ─┬─ balance           → BalanceConfig 에셋 1개
    ///                ├─ days              → DayDefinition 에셋 여러 개 (Day 1~6)
    ///                └─ randomDayTemplate → DayDefinition 1개 (7일차부터 이걸 복사해 무작위로)
    ///  (2단계: facilities(설비 에셋 목록)와 map(맵 배치) 추가)
    /// </remarks>
    [CreateAssetMenu(menuName = "Mosaic/Game Database", fileName = "GameDatabase")]
    public sealed class GameDatabase : ScriptableObject
    {
        [Tooltip("밸런스 숫자 에셋. 비우면 코드 기본값")]
        [SerializeField] private BalanceConfig balance;
        [Tooltip("기획된 Day들. 순서 상관없음(각 에셋의 Day 번호로 찾음)")]
        [SerializeField] private List<DayDefinition> days = new List<DayDefinition>();
        [Tooltip("Day 목록 이후(7일차+)에 쓸 무작위 Day의 틀. 비우면 목록이 끝나면 더 진행 불가")]
        [SerializeField] private DayDefinition randomDayTemplate;

        /// <summary>밸런스 숫자. 에셋을 안 넣었으면 코드 기본값으로 새로 만든다.</summary>
        public BalanceSettings Balance => balance != null ? balance.Settings : new BalanceSettings();
        public IReadOnlyList<DayDefinition> Days => days;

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
    }
}
