using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 주문 종류 → 규칙 객체 조회표. SimContext.Rules로 접근한다.
    /// 규칙은 상태가 없어서 종류마다 하나씩만 만들어 공유한다.
    /// </summary>
    public sealed class OrderRuleRegistry
    {
        private readonly Dictionary<OrderKind, IOrderRule> _rules = new Dictionary<OrderKind, IOrderRule>();

        /// <summary>규칙 등록. 같은 Kind면 덮어쓴다(테스트에서 규칙 교체할 때 유용).</summary>
        public void Register(IOrderRule rule) => _rules[rule.Kind] = rule;

        /// <summary>규칙 찾기. 없으면 예외 — 새 OrderKind를 추가하고 등록을 깜빡한 경우를 바로 알 수 있게.</summary>
        public IOrderRule Get(OrderKind kind)
        {
            if (_rules.TryGetValue(kind, out var rule)) return rule;
            throw new InvalidOperationException($"등록되지 않은 주문 종류: {kind}");
        }

        /// <summary>기본 5종 등록된 표. GameSession이 따로 안 받으면 이걸 쓴다.</summary>
        public static OrderRuleRegistry CreateDefault()
        {
            var registry = new OrderRuleRegistry();
            registry.Register(new AnyRule());
            registry.Register(new FifoRule());
            registry.Register(new ExpiryRule());
            registry.Register(new LifoRule());
            registry.Register(new ShapeRule());
            return registry;
        }
    }
}
