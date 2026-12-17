using System;
using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>UI 색 역할. 색 값이 아니라 "무슨 용도인지"로 고른다 → 테마 색을 바꾸면 전부 같이 바뀜.</summary>
    public enum UiColorRole
    {
        /// <summary>카드·패널 배경.</summary>
        Panel,
        /// <summary>버튼 등 패널 위의 한 단계 밝은 칸.</summary>
        Panel2,
        /// <summary>기본 글자.</summary>
        Ink,
        /// <summary>보조 글자(이름표·설명).</summary>
        Muted,
        /// <summary>테두리·구분선.</summary>
        Rule,
        /// <summary>주요 버튼·강조(노랑).</summary>
        Hazard,
        /// <summary>노란 버튼 위 글자.</summary>
        HazardInk,
        /// <summary>물건 A / 출고구 A.</summary>
        TypeA,
        /// <summary>물건 B / 출고구 B.</summary>
        TypeB,
        /// <summary>경고·실패.</summary>
        Urgent,
        /// <summary>좋음·성공.</summary>
        Good,
        /// <summary>창 뒤를 어둡게 덮는 판.</summary>
        Overlay,
    }

    /// <summary>
    /// UI 색 모음(웹 프로토타입 다크 테마). 모든 UI가 이 에셋 하나를 본다.
    /// 만들기: Create → Mosaic → UI Theme. 값을 바꾸면 ThemedGraphic·ThemedButton이 붙은 UI가 바로 다시 칠해진다.
    /// </summary>
    [CreateAssetMenu(menuName = "Mosaic/UI Theme", fileName = "UiTheme")]
    public sealed class UiTheme : ScriptableObject
    {
        [Header("판")]
        public Color panel = Hex("15181C");
        public Color panel2 = Hex("1C2026");
        public Color rule = Hex("2D333A");
        public Color overlay = new Color(0f, 0f, 0f, 0.6f);

        [Header("글자")]
        public Color ink = Hex("E7E9EC");
        public Color muted = Hex("98A1AB");

        [Header("강조")]
        public Color hazard = Hex("F3BF25");
        public Color hazardInk = Hex("0F1215");
        public Color typeA = Hex("5A90FF");
        public Color typeB = Hex("36C08A");
        public Color urgent = Hex("FF5A43");
        public Color good = Hex("36C08A");

        [Header("물건 종류별 색 (순서 = 물건 번호: 도서, 장난감, 통조림, 우유, 계란, 생수)")]
        [Tooltip("3D 상자 색(ItemVisualStyle)과 같은 계열로 맞출 것")]
        public Color[] itemColors =
        {
            Hex("5A90FF"), Hex("E0922A"), Hex("D9544D"), Hex("EDEDED"), Hex("F2D36B"), Hex("2FB5A8"),
        };

        [Header("모양")]
        [Tooltip("판·버튼 테두리 두께(px)")]
        public float borderWidth = 1.5f;
        [Tooltip("고른 버튼 테두리 두께(px)")]
        public float selectedBorderWidth = 3f;

        /// <summary>테마 값이 바뀌면(인스펙터 수정) 발생. 테마를 쓰는 UI가 다시 칠한다.</summary>
        public static event Action Changed;

        public Color Get(UiColorRole role)
        {
            switch (role)
            {
                case UiColorRole.Panel: return panel;
                case UiColorRole.Panel2: return panel2;
                case UiColorRole.Ink: return ink;
                case UiColorRole.Muted: return muted;
                case UiColorRole.Rule: return rule;
                case UiColorRole.Hazard: return hazard;
                case UiColorRole.HazardInk: return hazardInk;
                case UiColorRole.TypeA: return typeA;
                case UiColorRole.TypeB: return typeB;
                case UiColorRole.Urgent: return urgent;
                case UiColorRole.Good: return good;
                case UiColorRole.Overlay: return overlay;
                default: return Color.magenta;
            }
        }

        /// <summary>물건 종류 색. 목록에 없으면 기본 글자색.</summary>
        public Color ItemColor(ItemType type)
        {
            int i = (int)type;
            return itemColors != null && i >= 0 && i < itemColors.Length ? itemColors[i] : ink;
        }

        /// <summary>TMP 서식 태그용 물건 색 "#RRGGBB".</summary>
        public string ItemHex(ItemType type) => "#" + ColorUtility.ToHtmlStringRGB(ItemColor(type));

        /// <summary>TMP 서식 태그용 "#RRGGBB".</summary>
        public string HexOf(UiColorRole role) => "#" + ColorUtility.ToHtmlStringRGB(Get(role));

        private void OnValidate() => Changed?.Invoke();

        private static Color Hex(string rgb)
            => ColorUtility.TryParseHtmlString("#" + rgb, out var c) ? c : Color.magenta;
    }
}
