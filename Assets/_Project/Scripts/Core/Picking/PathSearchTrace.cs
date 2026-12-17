using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    // FIFO라서 발견 순번이 곧 Dequeue 순번이다. ParentIndex가 i인 칸은
    // i번째 칸을 꺼내 확장할 때 순서대로 큐에 들어갔다. 시작점만 -1이다.
    public readonly struct SearchCell
    {
        public readonly GridPos Position;
        public readonly int ParentIndex;
        public readonly Direction? FromParent;

        internal SearchCell(GridPos position, int parentIndex, Direction? fromParent)
        {
            Position = position;
            ParentIndex = parentIndex;
            FromParent = fromParent;
        }
    }

    public sealed class PathSearchTrace
    {
        public string Algorithm { get; }
        public long SearchId { get; }
        public int Revision { get; }
        public IReadOnlyList<SearchCell> Cells { get; }
        public GridPos Start => Cells[0].Position;
        public IReadOnlyList<GridPos> Steps { get; }
        public int DockIndex { get; }
        public GridPos? Dock => DockIndex < 0 ? (GridPos?)null : Cells[DockIndex].Position;

        internal PathSearchTrace(string algorithm, long id, int revision, IReadOnlyList<SearchCell> cells,
                                 int dockIndex, Stack<GridPos> steps)
        {
            Algorithm = algorithm;
            SearchId = id;
            Revision = revision;
            Cells = cells;
            DockIndex = dockIndex;
            Steps = Array.AsReadOnly(steps.ToArray());
        }
    }
}
