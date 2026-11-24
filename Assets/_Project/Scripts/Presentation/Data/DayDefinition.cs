using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// Day 하나 = 에셋 하나. 운영 시간, 입고·주문 계획, 해금 설비를 인스펙터에서 편집한다.
    /// 만들기: Project 창 우클릭 → Create → Mosaic → Day Definition. 만든 뒤 GameDatabase의 Days 목록에 넣을 것.
    /// </summary>
    /// <remarks>
    /// BalanceConfig와 같은 구조: 내용(DaySettings)은 Core, 에셋 껍데기는 여기.
    /// Day 번호는 파일 이름이 아니라 settings.Day 값으로 정해진다(목록 순서도 상관없음).
    /// </remarks>
    [CreateAssetMenu(menuName = "Mosaic/Day Definition", fileName = "Day_")]
    public sealed class DayDefinition : ScriptableObject
    {
        [SerializeField] private DaySettings settings = new DaySettings();

        [Tooltip("그날 시작할 때 보여 줄 힌트 문구 (예: \"큐 창고가 열렸어요\")")]
        [SerializeField, TextArea] private string introCard; // 시작 카드 힌트 문구

        public DaySettings Settings => settings;
        /// <summary>시작 카드 문구. 지금은 표시하는 UI가 없다(추가 예정).</summary>
        public string IntroCard => introCard;
    }
}
