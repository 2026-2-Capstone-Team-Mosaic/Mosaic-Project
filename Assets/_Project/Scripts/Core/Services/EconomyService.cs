using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 돈. 수입·지출은 전부 이 클래스를 거친다.
    /// 돈이 바뀔 때마다 MoneyChanged 이벤트에 "이유" 문자열을 같이 보낸다 → 돈이 어디서 새는지 로그로 추적 가능.
    /// </summary>
    /// <remarks>
    /// 수입: 주문 완료(자동, 이벤트 구독), 철거 환불·지원금(PlacementService·GameSession이 Earn 호출)
    /// 지출: 설치(TrySpend), 하루 유지비(ChargeDailyUpkeep)
    /// </remarks>
    public sealed class EconomyService
    {
        private readonly GameEvents _events;
        private readonly BalanceSettings _settings;

        public EconomyService(GameEvents events, BalanceSettings settings)
        {
            _events = events;
            _settings = settings;

            // 주문을 끝까지 채우면 수량 × 물건당 보상. (부분 완료는 돈 없음)
            // GameSession과 수명이 같아서 구독을 해제하지 않는다 → 람다로 바로 붙임
            events.OrderCompleted += (outbound, order) =>
                Earn(order.Quantity * _settings.RewardPerItem, "주문 완료");
        }

        /// <summary>현재 돈. 바꾸는 건 이 클래스 메서드로만(private set).</summary>
        public float Money { get; private set; }

        public bool CanAfford(float amount) => Money >= amount;

        /// <summary>돈 벌기. 0 이하는 무시.</summary>
        /// <param name="reason">로그·UI 표시용 이유 ("주문 완료", "철거 환불: 벨트" …).</param>
        public void Earn(float amount, string reason)
        {
            if (amount <= 0f) return;
            Money += amount;
            _events.RaiseMoneyChanged(Money, amount, reason);
        }

        /// <summary>돈 쓰기. 모자라면 아무것도 안 하고 false.</summary>
        public bool TrySpend(float amount, string reason)
        {
            if (amount <= 0f) return true;
            if (!CanAfford(amount)) return false;
            Money -= amount;
            _events.RaiseMoneyChanged(Money, -amount, reason);   // delta는 음수
            return true;
        }

        /// <summary>
        /// 하루 유지비(설비마다 Spec.DailyUpkeep 합). 결산 단계(GameSession.SettleDay)에서 호출.
        /// 모자라면 있는 만큼만 내서 0원이 되고, 모자란 금액은 UpkeepDebt 이벤트로 알린다 → 만족도 감점.
        /// 돈을 음수로 안 만드는 이유: 빚 개념까지 넣으면 UI·밸런스가 복잡해져서, 만족도로 대신 벌을 준다.
        /// </summary>
        /// <returns>청구된 총액(낸 돈 + 못 낸 돈).</returns>
        public float ChargeDailyUpkeep(IEnumerable<Facility> facilities)
        {
            float total = 0f;
            foreach (var f in facilities) total += f.Spec.DailyUpkeep;
            if (total <= 0f) return 0f;

            float paid = Math.Min(Money, total);
            Money -= paid;
            _events.RaiseMoneyChanged(Money, -paid, "창고 유지비");

            float debt = total - paid;
            if (debt > 0f) _events.RaiseUpkeepDebt(debt);
            return total;
        }

        /// <summary>새 게임·스냅샷 복원용. 검사 없이 값을 덮어쓴다. internal = Core 안에서만.</summary>
        internal void SetMoney(float money)
        {
            float delta = money - Money;
            Money = money;
            _events.RaiseMoneyChanged(Money, delta, "초기화");
        }
    }
}
