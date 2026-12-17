using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// TypeKey(문자열) → "설비 만드는 함수" 등록표. FacilitySpec을 받아 알맞은 Facility 객체를 new 해 준다.
    /// </summary>
    /// <remarks>
    /// 왜 switch 문 대신 등록 방식인가:
    ///  switch면 새 설비를 넣을 때마다 이 파일의 switch를 고쳐야 한다. 등록 방식이면 Register 한 줄 추가.
    ///  테스트에서 가짜 설비를 등록해 쓰기도 쉽다.
    ///  솔직히 설비 종류가 10개 남짓이라 switch여도 충분히 괜찮다. 단순화 후보 중 하나.
    ///
    /// Func&lt;FacilitySpec, Facility&gt; = "FacilitySpec을 받아 Facility를 돌려주는 함수"를 담는 변수 타입.
    ///  <c>s =&gt; new BeltFacility(s)</c> 같은 람다를 저장해 뒀다가 Create 때 호출한다.
    /// </remarks>
    public sealed class FacilityFactory
    {
        private readonly Dictionary<string, Func<FacilitySpec, Facility>> _creators =
            new Dictionary<string, Func<FacilitySpec, Facility>>();

        /// <summary>TypeKey에 생성 함수 연결. 같은 키를 또 등록하면 덮어쓴다.</summary>
        public void Register(string typeKey, Func<FacilitySpec, Facility> creator) => _creators[typeKey] = creator;

        /// <summary>이 TypeKey를 만들 수 있나. 지금은 쓰는 곳이 없다(에셋 검증 도구를 만들면 쓸 용도로 남겨 둠).</summary>
        public bool CanCreate(string typeKey) => _creators.ContainsKey(typeKey);

        /// <summary>Spec의 TypeKey를 보고 설비를 만든다. 모르는 키면 예외(에셋 오타를 바로 알 수 있게).</summary>
        public Facility Create(FacilitySpec spec)
        {
            if (!_creators.TryGetValue(spec.TypeKey, out var creator))
                throw new InvalidOperationException($"등록되지 않은 TypeKey '{spec.TypeKey}' (설비 Id: {spec.Id})");
            return creator(spec);
        }

        // 창고 용량을 에셋에 안 적었을 때(0) 쓰는 기본값.
        private const int DefaultStorageCapacity = 30;
        private static int Cap(FacilitySpec s) => s.Capacity > 0 ? s.Capacity : DefaultStorageCapacity;

        /// <summary>
        /// 기본 설비 전부 등록된 팩토리. GameSession이 따로 안 받으면 이걸 쓴다.
        /// 창고 4종은 클래스가 같고(StorageFacility) 안에 넣는 컨테이너(자료구조)만 다르다 = 조합(composition).
        /// </summary>
        public static FacilityFactory CreateDefault(bool playground = false)
        {
            var f = new FacilityFactory();

            // 맵 고정 설비
            f.Register(FacilityTypeKeys.Inbound, s => new InboundFacility(s));
            f.Register(FacilityTypeKeys.Outbound, s => new OutboundFacility(s));

            // 운반 설비 (전부 TransportFacility 상속)
            f.Register(FacilityTypeKeys.Belt, s => new BeltFacility(s));
            f.Register(FacilityTypeKeys.Junction, s => new JunctionFacility(s));
            f.Register(FacilityTypeKeys.TypeSorter, s => new TypeSorterFacility(s));
            f.Register(FacilityTypeKeys.ConditionSorter, s => new ConditionSorterFacility(s));
            f.Register(FacilityTypeKeys.Splitter, s => new SplitterFacility(s));

            f.Register(FacilityTypeKeys.HashSorter, s => new HashSorterFacility(s));

            // 창고: 같은 StorageFacility + 다른 자료구조
            f.Register(FacilityTypeKeys.StorageBasic, s => new StorageFacility(s, playground
                ? BasicContainer.CreatePlayground()
                : new BasicContainer(Cap(s))));
            f.Register(FacilityTypeKeys.StorageQueue, s => new StorageFacility(s, new QueueContainer(Cap(s))));
            f.Register(FacilityTypeKeys.StorageStack, s => new StorageFacility(s, new StackContainer(Cap(s))));
            f.Register(FacilityTypeKeys.StorageHeap, s => new StorageFacility(s, new HeapContainer(Cap(s))));

            // 예) 덱 창고를 추가한다면:
            // f.Register("storage.deque", s => new StorageFacility(s, new DequeContainer(Cap(s))));
            return f;
        }
    }
}
