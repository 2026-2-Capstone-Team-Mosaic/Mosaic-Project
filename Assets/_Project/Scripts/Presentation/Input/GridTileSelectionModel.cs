using System;
using System.Collections.Generic;

namespace Mosaic.Presentation
{
    /// <summary>툴바와 입력이 공유하는 세션별 선택 상태. 타일 정의 에셋은 읽기만 한다.</summary>
    public sealed class GridTileSelectionModel
    {
        private readonly Dictionary<string, GridTileDefinition> _byId;

        public GridTileSelectionModel(IReadOnlyList<GridTileDefinition> definitions)
        {
            if (definitions == null || definitions.Count == 0)
                throw new ArgumentException("타일 정의가 하나 이상 필요합니다.", nameof(definitions));
            _byId = new Dictionary<string, GridTileDefinition>(definitions.Count, StringComparer.Ordinal);
            var copy = new GridTileDefinition[definitions.Count];
            for (int index = 0; index < copy.Length; index++)
            {
                GridTileDefinition definition = definitions[index];
                if (definition == null || string.IsNullOrWhiteSpace(definition.Id) || definition.Prefab == null)
                    throw new ArgumentException("타일 ID와 모델 프리팹을 연결해 주세요.", nameof(definitions));
                if (_byId.ContainsKey(definition.Id)) throw new ArgumentException("중복 타일 ID: " + definition.Id, nameof(definitions));
                copy[index] = definition;
                _byId.Add(definition.Id, definition);
            }
            Definitions = Array.AsReadOnly(copy);
            Selected = copy[0];
        }

        public IReadOnlyList<GridTileDefinition> Definitions { get; }
        public GridTileDefinition Selected { get; private set; }
        public string SelectedTileId => Selected.Id;
        public event Action<GridTileDefinition> OnSelectionChanged;

        public bool TrySelect(string tileId)
        {
            if (tileId == null || !_byId.TryGetValue(tileId, out GridTileDefinition definition) || Selected == definition) return false;
            Selected = definition;
            OnSelectionChanged?.Invoke(definition);
            return true;
        }

        public bool TryGet(string tileId, out GridTileDefinition definition)
        {
            definition = null;
            return tileId != null && _byId.TryGetValue(tileId, out definition);
        }
    }
}
