using System.Linq;
using Mosaic.Core;
using Mosaic.Presentation;
using NUnit.Framework;
using UnityEditor;

namespace Mosaic.Tests
{
    /// <summary>
    /// Day 밸런스 확인(6-4). 실제 에셋으로 Day를 열고, 사람이 놓을 법한 정답 배치(해시 분류기만 사용)를 깐 뒤
    /// 하루를 끝까지 돌린다. 결과 숫자는 로그로 보고, 정답 배치로 주문 대부분을 처리할 수 있는지만 확인한다.
    ///
    /// 지도(시작 배치): 입고 (4,7) → 벨트 (6..16,7) → 스택 (17,7). 출고구 A (18,9), B (18,5).
    /// 위·아래 구역을 잇는 로봇 통로는 (17,8)·(18,7~8)뿐이라 그 칸은 비워 둔다.
    /// 해시 분류기(오른쪽을 봄, 2칸): 나머지 0 → 위, 1 → 직진, 2 → 아래. 물건 번호 = 도서 0 … 생수 5.
    /// </summary>
    public class DayBalanceSimTests
    {
        private const string DatabasePath = "Assets/_Project/Data/GameDatabase.asset";
        private const float MinCompletion = 0.8f;

        private GameSession _s;
        private float _topUp;

        // ── 짓기 도우미 ─────────────────────────────

        private void Start(int day)
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            Assert.IsNotNull(db);
            _s = new GameSession(new GameSessionSetup
            {
                Balance = db.Balance,
                Days = db.CreateDayProvider(),
                Catalog = db.Facilities.Where(f => f != null).Select(f => f.Spec).ToList(),
                Map = db.Map,
            });
            _s.StartNewGame(day);
            _topUp = 0;
            Assert.AreEqual(day, _s.CurrentDaySettings.Day);
        }

        private T Build<T>(string id, int x, int y, Direction facing = Direction.Right) where T : Facility
        {
            var spec = _s.FindSpec(id);
            Assert.IsNotNull(spec, id);
            var size = spec.SizeFor(facing);
            for (int dx = 0; dx < size.X; dx++)
            for (int dy = 0; dy < size.Y; dy++)
            {
                var cell = new GridPos(x + dx, y + dy);
                if (_s.Grid.Get(cell) is Facility existing && existing.Spec.Id == "belt")
                    Assert.AreEqual(BuildCheck.Ok, _s.Placement.TryDemolish(cell, out _), $"철거 {cell}");
            }
            if (!_s.Economy.CanAfford(spec.BuildCost))
            {
                float need = spec.BuildCost - _s.Economy.Money;
                _topUp += need;
                _s.Economy.Earn(need, "sim");
            }
            Assert.AreEqual(BuildCheck.Ok, _s.Placement.TryBuild(spec, new GridPos(x, y), facing, out var f), $"{id} ({x},{y})");
            return (T)f;
        }

        private HashSorterFacility Hash(int x, int y, int divisor, Direction facing = Direction.Right)
        {
            var hash = Build<HashSorterFacility>("hash", x, y, facing);
            Assert.IsTrue(hash.SetDivisor(divisor));
            return hash;
        }

        private void Run(int day, string layout)
        {
            Assert.IsTrue(_s.StartRun(), "운영 시작");
            int unreachable = _s.Grid.Facilities.OfType<StorageFacility>()
                .Count(st => !_s.Simulation.Robots.Any(r => r.CanReach(st)));
            TestWorld.RunUntilPhaseChanges(_s);
            var st = _s.Stats;
            int total = _s.CurrentDaySettings.Orders.Sum(o => o.OrderCount);
            int inbound = _s.CurrentDaySettings.Inbound.Sum(p => p.Count);
            UnityEngine.Debug.Log($"[Day {day} {layout}] 주문 {st.OrdersCompleted}/{total} ({Completion():P0}) 실패 {st.OrdersFailed} 돌아감 {st.OrdersDropped}"
                + $" | 입고 {st.ItemsIn}/{inbound} 거부 {st.Rejected} 상함 {st.Discarded}"
                + $" | 돈 {_s.Economy.Money:0} 보충 {_topUp:0} 만족도 {_s.Satisfaction.Value:0}");
            Assert.AreEqual(0, unreachable, "로봇이 못 가는 창고가 있음(배치 오류)");
        }

        private float Completion()
            => (float)_s.Stats.OrdersCompleted / _s.CurrentDaySettings.Orders.Sum(o => o.OrderCount);

        // ── Day별 정답 배치 ─────────────────────────

        [Test]
        public void Day1_StartingLayout()
        {
            Start(1);
            Run(1, "시작 배치");
            Assert.GreaterOrEqual(Completion(), MinCompletion);
        }

        [Test]
        public void Day2_OneHash()
        {
            // 해시 N=3: 위 도서 → 스택, 직진 장난감 → 시작 스택.
            Start(2);
            Hash(15, 7, 3);
            Build<StorageFacility>("stack", 16, 8);
            Run(2, "해시 1");
            Assert.GreaterOrEqual(Completion(), MinCompletion);
        }

        [Test]
        public void Day3_OneHashThreeKinds()
        {
            // 해시 N=3: 위 도서 → 스택, 직진 장난감 → 시작 스택, 아래 통조림 → 큐.
            Start(3);
            Hash(15, 7, 3);
            Build<StorageFacility>("stack", 16, 8);
            Build<StorageFacility>("queue", 16, 6);
            Run(3, "해시 1");
            Assert.GreaterOrEqual(Completion(), MinCompletion);
        }

        private void RehashLeft()
        {
            // 해시 N=3 (13~14,7). 위로 나온 도서(0)·우유(3) 충돌 → 위를 보는 해시 N=2 (14,8~9)로 다시 나눔:
            // 도서 0 % 2 = 0 → 왼쪽 스택 (13,9), 우유 3 % 2 = 1 → 직진 힙 (14~15,10). 아래 통조림 → 큐 (14~15,6).
            Hash(13, 7, 3);
            Hash(14, 8, 2, Direction.Up);
            Build<StorageFacility>("stack", 13, 9);
            Build<StorageFacility>("heap", 14, 10);
        }

        [Test]
        public void Day4_RehashCollision()
        {
            Start(4);
            RehashLeft();
            Build<StorageFacility>("queue", 14, 6);
            Run(4, "해시 + 재해싱");
            Assert.GreaterOrEqual(Completion(), MinCompletion);
        }

        [Test]
        public void Day5_RehashCollision()
        {
            Start(5);
            RehashLeft();
            Build<StorageFacility>("queue", 14, 6);
            Run(5, "해시 + 재해싱");
            Assert.GreaterOrEqual(Completion(), MinCompletion);
        }

        [Test]
        public void Day6_ToysAndEggsShareHeap()
        {
            // 계란 4 % 3 = 1 → 장난감과 같은 직진. 장난감은 아무 창고나 되니 둘 다 힙 (15~16,7).
            Start(6);
            RehashLeft();
            Build<StorageFacility>("queue", 14, 6);
            Build<StorageFacility>("heap", 15, 7);
            Run(6, "해시 + 재해싱, 직진 힙");
        }

        [Test]
        public void Day7_CansAndWaterShareQueue()
        {
            // 생수 5 % 3 = 2 → 통조림과 같은 아래. 둘 다 선입선출이라 한 큐에.
            Start(7);
            RehashLeft();
            Build<StorageFacility>("queue", 14, 6);
            Build<StorageFacility>("heap", 15, 7);
            Run(7, "해시 + 재해싱, 직진 힙, 아래 큐 공유");
        }

        private void SplitStraight()
        {
            // 직진 장난감(1)·계란(4) → 오른쪽 보는 해시 N=2 (15~16,7): 계란 4 % 2 = 0 → 위 힙 (16,8~9), 장난감 1 → 직진 시작 스택.
            Hash(15, 7, 2);
            Build<StorageFacility>("heap", 16, 8, Direction.Up);
        }

        [Test]
        public void Day6_SplitByRehash()
        {
            Start(6);
            RehashLeft();
            Build<StorageFacility>("queue", 14, 6);
            SplitStraight();
            Run(6, "재해싱 2번");
            Assert.GreaterOrEqual(Completion(), MinCompletion);
        }

        [Test]
        public void Day7_SplitByRehash()
        {
            // 아래 통조림(2)·생수(5) → 아래 보는 해시 N=2 (14,6~5): 통조림 0 → 오른쪽 큐 (15~16,5), 생수 1 → 직진 큐 (14~15,4).
            Start(7);
            RehashLeft();
            SplitStraight();
            Hash(14, 5, 2, Direction.Down);
            Build<StorageFacility>("queue", 15, 5);
            Build<StorageFacility>("queue", 14, 4);
            Run(7, "재해싱 3번");
            Assert.GreaterOrEqual(Completion(), MinCompletion);
        }
    }
}
