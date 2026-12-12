using Mosaic.Core;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 화면에 보이는 글자 모음. 문구를 한 곳에 모아 두면 나중에 영어 발표용/다국어로 바꾸기 쉽다.
    /// </summary>
    /// <remarks>
    /// Core에 화면 문구를 두지 않는 이유: Core는 "무슨 일이 일어났나"(enum)만 알고, "어떻게 보여 줄지"는 화면 몫.
    /// 예외: 순서 위반 설명(IOrderRule.ExplainViolation)은 규칙마다 달라서 Core에 있다.
    /// 새 enum 값을 추가하면 여기 switch에도 추가할 것(빠지면 "?"나 빈 글자가 나옴).
    /// </remarks>
    public static class UiText
    {
        /// <summary>주문 레일에 쓰는 한 글자 기호.</summary>
        public static string Symbol(OrderKind kind)
        {
            switch (kind)
            {
                case OrderKind.Any: return "＊";
                case OrderKind.Fifo: return "선";
                case OrderKind.Expiry: return "임";
                case OrderKind.Shape: return "◇";
                case OrderKind.Lifo: return "최";
                default: return "?";
            }
        }

        /// <summary>주문 종류 전체 이름.</summary>
        public static string Name(OrderKind kind)
        {
            switch (kind)
            {
                case OrderKind.Any: return "아무거나";
                case OrderKind.Fifo: return "선입선출";
                case OrderKind.Expiry: return "유통기한 임박순";
                case OrderKind.Shape: return "상품 지정";
                case OrderKind.Lifo: return "최신 입고 우선";
                default: return kind.ToString();
            }
        }

        /// <summary>단계 이름(HUD).</summary>
        public static string Phase(GamePhaseId phase)
        {
            switch (phase)
            {
                case GamePhaseId.Build: return "정비";
                case GamePhaseId.Run: return "운영";
                case GamePhaseId.Result: return "결산";
                case GamePhaseId.GameOver: return "게임 오버";
                default: return "";
            }
        }

        /// <summary>설치·철거 실패 이유(토스트). Ok·Empty는 빈 글자.</summary>
        public static string Check(BuildCheck check)
        {
            switch (check)
            {
                case BuildCheck.NotBuildPhase: return "정비 시간에만 할 수 있어요.";
                case BuildCheck.OutOfBounds: return "맵 밖이에요.";
                case BuildCheck.Blocked: return "막힌 칸이에요.";
                case BuildCheck.Occupied: return "이미 설비가 있어요.";
                case BuildCheck.Locked: return "아직 잠겨 있어요.";
                case BuildCheck.NotEnoughMoney: return "돈이 모자라요.";
                case BuildCheck.NotRemovable: return "이 설비는 바꿀 수 없어요.";
                case BuildCheck.InvalidConnection: return "이 방향으로는 벨트를 연결하거나 회전할 수 없어요.";
                default: return "";
            }
        }

        /// <summary>찾은 방식 이름(결산 화면).</summary>
        public static string Method(PickMethod method)
        {
            switch (method)
            {
                case PickMethod.FrontOnly: return "맨 앞 확인";
                case PickMethod.Scan: return "하나씩 뒤지기";
                case PickMethod.DirectLookup: return "바로 찾기";
                default: return method.ToString();
            }
        }

        /// <summary>화면 기준 방향 이름(분류기 방향 버튼).</summary>
        public static string DirectionName(Direction side)
        {
            switch (side)
            {
                case Direction.Up: return "위";
                case Direction.Right: return "오른쪽";
                case Direction.Down: return "아래";
                default: return "왼쪽";
            }
        }
    }
}
