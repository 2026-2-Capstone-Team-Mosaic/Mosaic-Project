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

        [Header("Day 시작 카드 (DayIntroView)")]
        [Tooltip("시작 카드 제목 (예: \"오래된 재고부터 내보내야 해요\")")]
        [SerializeField] private string introTitle;

        [Tooltip("시작 카드 설명 문구")]
        [SerializeField, TextArea(3, 8)] private string introCard;

        public DaySettings Settings => settings;
        /// <summary>시작 카드 제목. 비어 있으면 DayIntroView의 기본 문구.</summary>
        public string IntroTitle => introTitle;
        /// <summary>시작 카드 설명 문구.</summary>
        public string IntroCard => introCard;
    }
}
