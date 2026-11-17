using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 타입별 이벤트 버스. 시스템끼리 서로를 직접 참조하지 않게 하는 게 목적이다.
    /// 예: 출고구는 "주문 실패" 이벤트만 던지고, 만족도·통계·UI가 각자 듣는다.
    /// → 새 시스템(예: 업적, AI 데이터 수집)을 붙일 때 출고구 코드를 안 고쳐도 된다.
    ///
    /// static이 아니라 인스턴스인 이유: 테스트마다, "그날 다시하기"마다 깨끗한 버스를 쓸 수 있게.
    /// </summary>
    public sealed class EventBus
    {
        private readonly Dictionary<Type, Delegate> _handlers = new Dictionary<Type, Delegate>();

        public IDisposable Subscribe<T>(Action<T> handler)
        {
            _handlers.TryGetValue(typeof(T), out var existing);
            _handlers[typeof(T)] = Delegate.Combine(existing, handler);
            return new Subscription(() => Unsubscribe(handler));
        }

        public void Unsubscribe<T>(Action<T> handler)
        {
            if (!_handlers.TryGetValue(typeof(T), out var existing)) return;
            var remaining = Delegate.Remove(existing, handler);
            if (remaining == null) _handlers.Remove(typeof(T));
            else _handlers[typeof(T)] = remaining;
        }

        public void Publish<T>(T evt)
        {
            if (_handlers.TryGetValue(typeof(T), out var d)) ((Action<T>)d).Invoke(evt);
        }

        private sealed class Subscription : IDisposable
        {
            private Action _dispose;
            public Subscription(Action dispose) { _dispose = dispose; }
            public void Dispose()
            {
                _dispose?.Invoke();
                _dispose = null;
            }
        }
    }

    /// <summary>구독 여러 개를 한 번에 해제하기 위한 묶음.</summary>
    public sealed class SubscriptionBag : IDisposable
    {
        private readonly List<IDisposable> _items = new List<IDisposable>();
        public void Add(IDisposable d) => _items.Add(d);
        public void Dispose()
        {
            foreach (var d in _items) d.Dispose();
            _items.Clear();
        }
    }
}
