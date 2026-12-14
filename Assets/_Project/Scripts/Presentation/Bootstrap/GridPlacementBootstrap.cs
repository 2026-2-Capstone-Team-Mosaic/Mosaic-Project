using System;
using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>배치 데모 씬의 조립 지점. 서비스 수명과 화면·입력의 구독 수명을 연결한다.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GridPlacementBootstrap : MonoBehaviour
    {
        [SerializeField] private GridPlacementView _view;
        [SerializeField] private GridPlacementInputController _input;
        [SerializeField] private Camera _worldCamera;
        [SerializeField] private GridTileToolbarView _toolbar;
        [SerializeField] private ConveyorPlacementHintView _placementHint;

        private GameEvents _events;

        public GridPlacementMap Map { get; private set; }
        public GridPlacementService Service { get; private set; }
        public GridPlacementView View => _view;
        public GridPlacementInputController Input => _input;
        public Camera WorldCamera => _worldCamera;
        public GridTileSelectionModel TileSelection { get; private set; }
        public GridTileToolbarView Toolbar => _toolbar;

        private void Awake()
        {
            if (_view == null || _view.Config == null || _input == null || _worldCamera == null)
                throw new InvalidOperationException("배치 데모의 씬 참조가 누락되었습니다.");
            _events = new GameEvents();
            Map = new GridPlacementMap(_view.Config.Width, _view.Config.Height);
            if (_view.Config.TileDefinitions.Count > 0)
            {
                TileSelection = new GridTileSelectionModel(_view.Config.TileDefinitions);
                var ids = new string[TileSelection.Definitions.Count];
                for (int index = 0; index < ids.Length; index++) ids[index] = TileSelection.Definitions[index].Id;
                Service = new GridPlacementService(Map, _events, ids, allowConveyorMerge: true);
            }
            else
                Service = new GridPlacementService(Map, _events);
        }

        private void OnEnable()
        {
            if (Service == null) return;
            _view.Bind(Map, _events, Service.Conveyors);
            Service.IsBuildAllowed = true;
            _input.Bind(Service, _view, _worldCamera, TileSelection, _events);
            if (_toolbar != null) _toolbar.Bind(TileSelection);
            if (_placementHint != null) _placementHint.Bind(_input);
        }

        private void OnDisable()
        {
            if (Service != null) Service.IsBuildAllowed = false;
            if (_input != null) _input.Unbind();
            if (_toolbar != null) _toolbar.Unbind();
            if (_placementHint != null) _placementHint.Unbind();
            if (_view != null) _view.Unbind();
        }
    }
}
