using System;
using System.Collections.Generic;
using UnityEngine; // [Tooltip] 같은 인스펙터 표시용 속성만 쓴다

namespace Mosaic.Core
{
    /// <summary>
    /// 물건 한 종류의 설정: 이름, 이 물건 주문이 항상 따르는 방식, 유통기한 종류.
    /// </summary>
    [Serializable]
    public class ItemSpec
    {
        [Tooltip("물건 종류(숫자 = 물건 번호)")]
        public ItemType Type = ItemType.A;

        [Tooltip("화면에 보일 이름")]
        public string DisplayName = "";

        [Tooltip("이 물건 주문이 항상 따르는 방식")]
        public OrderKind OrderKind = OrderKind.Any;

        /// <summary>유통기한 종류(초). 비어 있으면 상하지 않는 물건.</summary>
        [Tooltip("유통기한 종류(초). 비우면 상하지 않는 물건")]
        public List<float> Lifetimes = new List<float>();

        /// <summary>해시 분류기가 쓰는 물건 번호.</summary>
        public int Number => (int)Type;
        public bool IsPerishable => Lifetimes != null && Lifetimes.Count > 0;
    }

    /// <summary>
    /// 물건 목록. 물건마다 주문 방식을 하나로 고정해서, 주문 규칙이 "물건의 성질"에서 나오게 한다
    /// (도서 = 최신 입고 우선, 우유 = 임박순 …). 값은 BalanceConfig 에셋에서 고친다.
    /// </summary>
    [Serializable]
    public class ItemCatalog
    {
        [Tooltip("물건 종류별 설정. 종류마다 한 줄")]
        public List<ItemSpec> Items = new List<ItemSpec>
        {
            new ItemSpec { Type = ItemType.A, DisplayName = "도서", OrderKind = OrderKind.Lifo },
            new ItemSpec { Type = ItemType.B, DisplayName = "장난감", OrderKind = OrderKind.Any },
            new ItemSpec { Type = ItemType.C, DisplayName = "통조림", OrderKind = OrderKind.Fifo },
            new ItemSpec { Type = ItemType.D, DisplayName = "우유", OrderKind = OrderKind.Expiry, Lifetimes = new List<float> { 40f, 75f, 120f } },
            new ItemSpec { Type = ItemType.E, DisplayName = "계란", OrderKind = OrderKind.Expiry, Lifetimes = new List<float> { 40f, 75f, 120f } },
            new ItemSpec { Type = ItemType.F, DisplayName = "생수", OrderKind = OrderKind.Fifo },
        };

        /// <summary>이 종류의 설정. 목록에 없으면 null.</summary>
        public ItemSpec Find(ItemType type)
        {
            if (Items == null) return null;
            foreach (var spec in Items)
                if (spec != null && spec.Type == type) return spec;
            return null;
        }

        /// <summary>화면용 이름. 목록에 없거나 이름이 비었으면 종류 글자(A, B…).</summary>
        public string NameOf(ItemType type)
        {
            var spec = Find(type);
            return spec != null && !string.IsNullOrEmpty(spec.DisplayName) ? spec.DisplayName : type.ToString();
        }
    }
}
