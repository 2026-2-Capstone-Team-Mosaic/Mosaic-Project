using System.Collections.Generic;
using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 벨트·교차로·분류기·분배기 위의 물건을 그린다.
    /// Core의 Transit.Progress(0~1)를 보고: 들어온 가장자리 → 칸 가운데 → 나가는 가장자리로 움직인다.
    /// (가운데를 거치게 해서 분류기에서 꺾이는 게 자연스럽게 보임)
    /// </summary>
    /// <remarks>
    /// Core는 물건 모델의 존재를 모른다. 그래서 매 프레임 "지금 이 칸 위에 있는 물건 목록"과
    /// "내가 그리고 있는 모델 목록"을 비교해서, 새로 온 건 풀에서 꺼내고, 떠난 건 풀에 돌려준다.
    /// 물건이 다음 칸으로 넘어가면: 이 칸에선 Release, 다음 칸에선 Get → 풀 덕분에 생성·파괴 비용이 거의 없다.
    /// </remarks>
    public sealed class TransportFacilityView : FacilityView
    {
        [SerializeField] private GameObject[] defaultBeltVisuals;
        [SerializeField] private float itemHeightOffset;
        [SerializeField] private bool useModelPreview;
        public override Transform PlacementModel => useModelPreview ? RotatingPart : null;
        private Renderer[] _parts;
        internal float HitDistance(Ray ray)
        {
            float nearest = float.PositiveInfinity;
            if (_parts != null)
                foreach (var part in _parts)
                    if (part.enabled && part.gameObject.activeInHierarchy && part.bounds.IntersectRay(ray, out float hit))
                        nearest = Mathf.Min(nearest, hit);
            return nearest;
        }

        private ConveyorTileView _conveyorVisual;
        // Core 물건 → 화면 모델.
        private readonly Dictionary<Item, ItemView> _items = new Dictionary<Item, ItemView>();
        // 이번 프레임에 이 칸 위에 있는 물건들. 재사용.
        private readonly HashSet<Item> _alive = new HashSet<Item>();
        // 이번 프레임에 떠난 물건들. Dictionary를 돌면서 바로 지우면 예외가 나서 따로 모았다 지운다.
        private readonly List<Item> _dead = new List<Item>();

        protected override void OnBind()
        {
            if (PlacementModel != null) _parts = PlacementModel.GetComponentsInChildren<Renderer>();
            if (!(Model is BeltFacility belt)) return;
            var definition = Grid.Context.Database.FindFacility(Model.Spec.Id);
            if (definition == null || definition.ConveyorVisual == null) return;

            _conveyorVisual = definition.CreateConveyorVisual(transform, Grid.CellSize);
            if (defaultBeltVisuals != null)
                foreach (var visual in defaultBeltVisuals)
                    if (visual != null) visual.SetActive(false);
            ApplyBeltVisual(belt);
        }

        public override void OnModelChanged()
        {
            base.OnModelChanged();
            if (_conveyorVisual != null && Model is BeltFacility belt) ApplyBeltVisual(belt);
        }

        private bool _showDirection;

        internal void ShowDragDirection(bool visible)
        {
            _showDirection = visible;
            if (_conveyorVisual != null && Model is BeltFacility belt) ApplyBeltVisual(belt);
        }

        private void ApplyBeltVisual(BeltFacility belt)
        {
            var connections = Grid.Context.Session.Placement.Conveyors.GetVisualConnections(belt);
            _conveyorVisual.ApplyConnections(connections, belt.Flow, belt.CrossingFlow, _showDirection);
        }

        protected override void Render()
        {
            if (!(Model is TransportFacility transport)) return;

            // 1) 지금 있는 물건: 모델이 없으면 풀에서 꺼내고, 위치 갱신
            _alive.Clear();
            foreach (var t in transport.Transits)
            {
                _alive.Add(t.Item);
                if (!_items.TryGetValue(t.Item, out var view))
                {
                    view = Grid.ItemPool.Get(t.Item, Grid.ItemStyle);
                    _items[t.Item] = view;
                }
                // 시뮬레이션 위치를 그대로 쓰면 1배속에서 3프레임에 한 번만 움직여 끊겨 보인다 → 보간해서 그림.
                view.transform.position = Grid.SmoothItemPosition(t.Item, PositionOf(t));
            }

            // 2) 떠난 물건: 모델을 풀에 반납
            _dead.Clear();
            foreach (var item in _items.Keys)
                if (!_alive.Contains(item)) _dead.Add(item);
            foreach (var item in _dead)
            {
                Grid.ItemPool.Release(_items[item]);
                _items.Remove(item);
            }
        }

        // Progress 0~0.5: 들어온 가장자리 → 가운데, 0.5~1: 가운데 → 나가는 가장자리.
        private Vector3 PositionOf(TransportFacility.Transit t)
        {
            float h = Grid.ItemHeight + itemHeightOffset;
            if (Model is HashSorterFacility hash)
            {
                var turn = Grid.ToWorld(hash.Junction, h);
                const float split = HashSorterFacility.TurnProgress;
                return t.Progress < split
                    ? Vector3.Lerp(Grid.EdgePoint(hash.Entrance, t.EnteredFrom, h), turn, t.Progress / split)
                    : Vector3.Lerp(turn, Grid.EdgePoint(hash.Junction, t.ExitTo, h), (t.Progress - split) / (1f - split));
            }
            var center = Grid.ToWorld(Model.Position, h);
            if (t.Progress < 0.5f)
                return Vector3.Lerp(Grid.EdgePoint(Model.Position, t.EnteredFrom, h), center, t.Progress * 2f);
            return Vector3.Lerp(center, Grid.EdgePoint(Model.Position, t.ExitTo, h), (t.Progress - 0.5f) * 2f);
        }

        // 철거될 때 들고 있던 물건 모델 전부 반납.
        public override void OnUnbind()
        {
            foreach (var view in _items.Values) Grid.ItemPool.Release(view);
            _items.Clear();
        }
    }
}
