using System;

namespace Mosaic.Core
{
    public enum ConveyorPortState : byte
    {
        None,
        In,
        Out,
    }

    /// <summary>타일의 운송 경로. 연결되지 않은 끝점도 입구와 출구 방향을 가진다.</summary>
    public readonly struct ConveyorFlow : IEquatable<ConveyorFlow>
    {
        public ConveyorFlow(Direction inputSide, Direction outputSide, Direction? secondaryInputSide = null)
        {
            if (inputSide < Direction.Up || inputSide > Direction.Left) throw new ArgumentOutOfRangeException(nameof(inputSide));
            if (outputSide < Direction.Up || outputSide > Direction.Left || inputSide == outputSide)
                throw new ArgumentOutOfRangeException(nameof(outputSide));
            if (secondaryInputSide is Direction secondary
                && (secondary < Direction.Up || secondary > Direction.Left || secondary == inputSide || secondary == outputSide))
                throw new ArgumentOutOfRangeException(nameof(secondaryInputSide));
            InputSide = inputSide;
            SecondaryInputSide = secondaryInputSide;
            OutputSide = outputSide;
        }

        public Direction InputSide { get; }
        public Direction? SecondaryInputSide { get; }
        public Direction OutputSide { get; }

        public ConveyorPortState GetPort(Direction side)
            => (side == InputSide || side == SecondaryInputSide) ? ConveyorPortState.In : side == OutputSide ? ConveyorPortState.Out : ConveyorPortState.None;

        /// <summary>
        /// 모델 로컬 기준 정방향은 직선·끝의 +Z, 커브의 위쪽 입구→오른쪽 출구이다.
        /// 향후 이 기준으로 제작한 애니메이션의 속도에 곱할 +1/-1 값이다.
        /// </summary>
        public int GetPlaybackDirection(Direction modelFacing, ConveyorShape shape)
        {
            int localOutput = ((int)OutputSide - (int)modelFacing + 4) % 4;
            return shape == ConveyorShape.Curve ? (localOutput == 1 ? 1 : -1) : (localOutput == 0 ? 1 : -1);
        }

        public static ConveyorFlow Straight(Direction outputSide) => new ConveyorFlow(outputSide.Opposite(), outputSide);

        public bool Equals(ConveyorFlow other) => InputSide == other.InputSide && OutputSide == other.OutputSide && SecondaryInputSide == other.SecondaryInputSide;
        public override bool Equals(object obj) => obj is ConveyorFlow other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(InputSide, OutputSide, SecondaryInputSide);
    }
}
