using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    /// <summary>유니티 씬 없이 하루를 통째로 돌려 보는 통합 테스트.</summary>
    // 실행: Unity 메뉴 Window → General → Test Runner → EditMode 탭 → Run All.
    // EditMode 테스트 = 플레이 버튼 없이 에디터에서 바로 도는 테스트. Core가 일반 C# 클래스라 가능하다.
    // [Test]가 붙은 메서드 하나 = 테스트 하나. Assert.AreEqual(기대값, 실제값)이 틀리면 실패로 표시된다.

    /// <summary>
    /// 게임 한 판 전체(GameSession)를 유니티 없이 돌려 보는 통합 테스트. TestWorld의 작은 맵을 쓴다.
    ///  - Day 1을 큐 라인으로 돌리면 주문이 완료되는가
    ///  - "그날 운영 다시"를 하면 같은 결과가 나오는가(재현성)
    ///  - 당일 철거는 전액 환불되는가
    ///  - 운영 중엔 설치가 막히는가
    /// </summary>
    public class SessionTests
    {
        [Test]
        public void Day1_QueueLine_CompletesOrders()
        {
            var s = TestWorld.CreateSession();
            s.StartNewGame();
            Assert.AreEqual(GamePhaseId.Build, s.Flow.CurrentId);

            TestWorld.BuildLine(s, "queue");
            Assert.IsTrue(s.StartRun());
            TestWorld.RunUntilPhaseChanges(s);

            Assert.AreEqual(GamePhaseId.Result, s.Flow.CurrentId);
            Assert.Greater(s.Stats.OrdersCompleted, 0);
            Assert.AreEqual(0, s.Stats.Violations); // 큐 + 선입선출 → 위반 없음
        }

        [Test]
        public void RetryRun_ReproducesSameDay()
        {
            var s = TestWorld.CreateSession();
            s.StartNewGame();
            TestWorld.BuildLine(s, "basic");
            s.StartRun();
            TestWorld.RunUntilPhaseChanges(s);
            var first = (s.Stats.OrdersCompleted, s.Stats.OrdersFailed, s.Stats.ScanSeconds, s.Economy.Money);

            Assert.IsTrue(s.RetryRun());
            TestWorld.RunUntilPhaseChanges(s);
            var second = (s.Stats.OrdersCompleted, s.Stats.OrdersFailed, s.Stats.ScanSeconds, s.Economy.Money);

            Assert.AreEqual(first, second);
            Assert.Greater(s.Stats.ScanSeconds, 0f); // 기본 창고는 하나씩 뒤진다
        }

        [Test]
        public void Demolish_RefundsFully_OnSameDay()
        {
            var s = TestWorld.CreateSession();
            s.StartNewGame();
            float before = s.Economy.Money;
            s.Placement.TryBuild(s.FindSpec("queue"), new GridPos(3, 1), Direction.Right, out _);
            s.Placement.TryDemolish(new GridPos(3, 1), out float refund);
            Assert.AreEqual(30f, refund, 0.001f);
            Assert.AreEqual(before, s.Economy.Money, 0.001f);
        }

        [Test]
        public void CannotBuild_DuringRun()
        {
            var s = TestWorld.CreateSession();
            s.StartNewGame();
            s.StartRun();
            var check = s.Placement.CanBuild(s.FindSpec("belt"), new GridPos(1, 1));
            Assert.AreEqual(BuildCheck.NotBuildPhase, check);
        }
    }
}
