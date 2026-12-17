using System.Collections.Generic;
using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 물건 그림 재사용 풀. 벨트 위 물건은 계속 생기고 사라져서 Instantiate/Destroy를 반복하면 GC 부담이 크다.
    /// (Unity 2021+의 UnityEngine.Pool.ObjectPool로 바꿔도 된다)
    /// </summary>
    /// <remarks>
    /// 동작: 시작할 때 prewarm개를 미리 만들어 꺼 둔다 → Get이면 하나 꺼내 켜고, Release면 꺼서 다시 넣는다.
    /// 모자라면 그때 새로 만든다(줄이지는 않음). GridView의 자식 오브젝트로 두어야 한다(GetComponentInParent).
    /// </remarks>
    public sealed class ItemViewPool : MonoBehaviour
    {
        [Tooltip("물건 모델 프리팹. ItemView 컴포넌트가 붙어 있어야 함")]
        [SerializeField] private ItemView prefab;
        [Tooltip("시작할 때 미리 만들어 둘 개수. 벨트 위 물건 최대치 정도로")]
        [SerializeField] private int prewarm = 32;

        // 쉬고 있는 모델들. Stack인 이유: 방금 넣은 걸 바로 다시 쓰면 캐시에 유리하고, 순서는 상관없어서.

        private readonly Stack<ItemView> _free = new Stack<ItemView>();
        private GridView _grid;

        private void Awake()
        {
            _grid = GetComponentInParent<GridView>();
            for (int i = 0; i < prewarm; i++) _free.Push(Create());
        }

        /// <summary>물건 하나를 그릴 모델을 빌려준다. 다 쓰면 반드시 Release로 돌려줄 것.</summary>
        public ItemView Get(Item item, ItemVisualStyle style)
        {
            var view = _free.Count > 0 ? _free.Pop() : Create();
            // 모양 배지·유통기한 색 표시 여부는 오늘 설정에서 읽는다(모양은 해시가 열리는 날부터, 유통기한은 있는 날만).
            var day = _grid != null ? _grid.Context?.Session.CurrentDaySettings : null;
            bool showShape = day != null && day.ShowShapes;
            bool showLifetime = day == null || day.ItemExpires(item.Type, _grid.Context.Session.Settings.Items);
            view.Show(item, style, showShape, showLifetime);
            return view;
        }

        /// <summary>모델 반납.</summary>
        public void Release(ItemView view)
        {
            if (view == null) return;
            view.Hide();
            _free.Push(view);
        }

        private ItemView Create()
        {
            var view = Instantiate(prefab, transform);
            view.gameObject.SetActive(false);
            return view;
        }
    }
}
