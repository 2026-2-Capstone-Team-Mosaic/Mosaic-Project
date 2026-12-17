using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>뒤쪽 스캐너에서 진입해 앞쪽 롤러 칸에서 품목 번호의 나머지로 분기한다.</summary>
    public sealed class HashSorterFacility : TransportFacility, IConfigurableFacility
    {
        public const int OutputCount = 3;
        public const float TurnProgress = 0.75f; // 입구에서 분기점까지 1.5칸, 이후 0.5칸
        public int Divisor { get; private set; } = OutputCount;
        public GridPos Junction => base.EdgeCell(Facing);
        public GridPos Entrance => base.EdgeCell(Facing.Opposite());
        public override GridPos EdgeCell(Direction side) => side == Facing.Opposite() ? Entrance : Junction;
        protected override float SecondsPerTile => 2f * base.SecondsPerTile;

        public HashSorterFacility(FacilitySpec spec) : base(spec) { }

        public bool SetDivisor(int value)
        {
            if (value < 1 || value > OutputCount || Transits.Count != 0) return false;
            if (Divisor == value) return true;
            Divisor = value;
            Ctx?.Events.RaiseFacilityChanged(this);
            return true;
        }

        public int OutputIndex(int number) => number % Divisor;
        public Direction OutputSide(int index) => index switch
        {
            0 => Facing.RotateCCW(),
            1 => Facing,
            2 => Facing.RotateCW(),
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };

        public bool HasOutlet(GridPos cell, Direction side)
            => cell == Junction && side != Facing.Opposite();

        protected override bool CanAcceptFrom(Direction fromSide)
            => fromSide == Facing.Opposite() && Transits.Count == 0;

        protected override Direction ChooseExit(Item item, Direction enteredFrom)
            => OutputSide(OutputIndex(item.Number));

        // 물품은 운반 중 하나만 허용한다. 기록에는 물품 참조 대신 완료된 계산만 남긴다.
        public readonly struct Passage
        {
            public readonly ItemType Type;
            public readonly int Divisor;
            public int Number => (int)Type;
            public int Output => Number % Divisor;
            public Passage(ItemType type, int divisor) { Type = type; Divisor = divisor; }
        }

        private readonly int[] _counts = new int[OutputCount];
        private readonly List<Passage> _recent = new List<Passage>(4);
        public IReadOnlyList<Passage> Recent => _recent;
        public IReadOnlyList<int> Counts => _counts;
        public int Total { get; private set; }
        public bool Blocked => Transits.Count > 0 && Transits[0].Progress >= 1f;

        public override void OnDayStart()
        {
            Array.Clear(_counts, 0, _counts.Length);
            _recent.Clear();
            Total = 0;
        }

        public override void Tick(float dt)
        {
            if (Transits.Count == 0) return;
            var passage = new Passage(Transits[0].Item.Type, Divisor);
            base.Tick(dt);
            if (Transits.Count != 0) return; // 막힌 출구는 다른 방향으로 우회하거나 중복 집계하지 않는다.
            _counts[passage.Output]++;
            Total++;
            if (_recent.Count == 4) _recent.RemoveAt(3);
            _recent.Insert(0, passage);
        }

        public void WriteSettings(Dictionary<string, float> into) => into["divisor"] = Divisor;
        public void ReadSettings(IReadOnlyDictionary<string, float> from)
        {
            if (from.TryGetValue("divisor", out var value)) SetDivisor((int)value);
        }
    }
}
