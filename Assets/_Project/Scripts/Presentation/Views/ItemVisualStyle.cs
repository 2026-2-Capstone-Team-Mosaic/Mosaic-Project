using System;
using System.Collections.Generic;
using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 물건 그림 규칙(종류별 색, 유통기한 테두리, 모양 아이콘). 그래픽 교체 때 이 에셋만 바꾸면 된다.
    /// 만들기: Project 창 우클릭 → Create → Mosaic → Item Visual Style. 만든 뒤 GridView의 itemStyle에 연결.
    /// </summary>
    /// <remarks>
    /// Dictionary 대신 List&lt;struct&gt;인 이유: Unity 인스펙터가 Dictionary를 못 보여 줘서.
    /// 항목이 몇 개 안 되니 매번 순회해서 찾아도 비용은 무시할 만하다.
    /// </remarks>
    [CreateAssetMenu(menuName = "Mosaic/Item Visual Style", fileName = "ItemVisualStyle")]
    public sealed class ItemVisualStyle : ScriptableObject
    {
        [Serializable]
        public struct TypeColor
        {
            public ItemType Type;
            public Color Color;
        }

        [Serializable]
        public struct ShapeSprite
        {
            public ItemShape Shape;
            public Sprite Sprite;
        }

        [Tooltip("물건 종류별 몸통 색. 없는 종류는 흰색")]
        [SerializeField] private List<TypeColor> typeColors = new List<TypeColor>();
        [Tooltip("모양별 배지 스프라이트. 없는 모양은 배지 안 보임")]
        [SerializeField] private List<ShapeSprite> shapeSprites = new List<ShapeSprite>();

        [Header("유통기한 테두리: 짧을수록 진한 빨강, 길수록 연한 분홍")]
        [SerializeField] private Gradient lifetimeOutline = new Gradient();
        [Tooltip("이 값 이하 유통기한 = 그라디언트 왼쪽 끝 색")]
        [SerializeField] private float shortestLifetime = 30f;
        [Tooltip("이 값 이상 유통기한 = 그라디언트 오른쪽 끝 색")]
        [SerializeField] private float longestLifetime = 130f;

        public Color GetBodyColor(ItemType type)
        {
            foreach (var tc in typeColors)
                if (tc.Type == type) return tc.Color;
            return Color.white;
        }

        public Sprite GetShapeSprite(ItemShape shape)
        {
            foreach (var s in shapeSprites)
                if (s.Shape == shape) return s.Sprite;
            return null;
        }

        /// <summary>유통기한 길이 → 테두리 색. shortest~longest를 0~1로 바꿔 그라디언트에서 색을 집는다.</summary>
        public Color GetOutlineColor(float lifetime)
        {
            float t = Mathf.InverseLerp(shortestLifetime, longestLifetime, lifetime);
            return lifetimeOutline.Evaluate(t);
        }
    }
}
