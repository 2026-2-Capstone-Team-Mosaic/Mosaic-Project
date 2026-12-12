using System.Collections.Generic;
using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 벨트 위 물건 화면 보간. 시뮬레이션은 0.05초마다 한 번씩만 움직이는데(1초에 20번),
    /// 화면은 60프레임이라 그대로 그리면 3프레임 중 2프레임은 멈춰서 뚝뚝 끊겨 보인다(1배속에서 특히).
    /// 그래서 "직전 스텝 위치 → 지금 스텝 위치" 사이를 다음 스텝까지 남은 비율만큼 이어서 그린다.
    /// </summary>
    /// <remarks>
    /// - 화면이 시뮬레이션보다 최대 한 스텝(0.05초 × 배속) 늦게 그려진다. 대신 끊김이 없다(게임에서 흔한 방식).
    /// - 물건이 다음 칸으로 넘어가면 그 칸의 뷰가 풀에서 다른 모델을 꺼내 쓰므로, 기록은 모델이 아니라 물건(Item) 기준.
    /// - 규칙(Core)은 그대로다. 보이는 위치만 부드럽게 한다.
    /// </remarks>
    public sealed class ItemMotionSmoother
    {
        private sealed class Track
        {
            public Vector3 Current;     // 가장 최근 스텝에서의 위치
            public Vector3 PerStep;     // 스텝 하나 동안 움직인 거리(속도)
            public float StampTime;     // Current를 찍은 시뮬레이션 시각
            public int LastFrame;       // 마지막으로 그린 프레임(오래 안 그린 기록은 지운다)
        }

        // 순간이동으로 볼 거리(칸 단위). 이보다 멀리 뛰면 보간하지 않고 바로 옮긴다(재도전·새 날 등).
        private const float TeleportCells = 1.5f;

        private readonly Dictionary<Item, Track> _tracks = new Dictionary<Item, Track>();
        private readonly List<Item> _stale = new List<Item>();
        private int _cleanedFrame = -1;

        /// <param name="target">지금 스텝 기준 물건 위치(보간 전).</param>
        /// <param name="simNow">시뮬레이션 현재 시각. 바뀌었으면 새 스텝이 지나간 것.</param>
        /// <param name="tick">스텝 길이(초).</param>
        /// <param name="fraction">다음 스텝까지 온 비율(SimulationRunner.StepFraction).</param>
        /// <param name="cellSize">칸 크기(순간이동 판정용).</param>
        public Vector3 Smooth(Item item, Vector3 target, float simNow, float tick, float fraction, float cellSize)
        {
            int frame = Time.frameCount;
            CleanUp(frame);

            if (!_tracks.TryGetValue(item, out var track))
            {
                track = new Track { Current = target, PerStep = Vector3.zero, StampTime = simNow };
                _tracks[item] = track;
            }
            else if (!Mathf.Approximately(track.StampTime, simNow))
            {
                // 새 스텝: 지난번 기록 이후 몇 스텝이 지났는지로 나눠 "스텝당 이동"을 구한다(배속이면 한 프레임에 여러 스텝).
                int steps = Mathf.Max(1, Mathf.RoundToInt((simNow - track.StampTime) / tick));
                var moved = target - track.Current;
                bool teleport = simNow < track.StampTime || moved.magnitude > TeleportCells * cellSize * steps;
                track.PerStep = teleport ? Vector3.zero : moved / steps;
                track.Current = target;
                track.StampTime = simNow;
            }
            track.LastFrame = frame;

            // 한 스텝 늦게: 지금 위치에서 (1 - 진행 비율)만큼 덜 간 곳.
            return track.Current - track.PerStep * (1f - fraction);
        }

        // 프레임마다 한 번: 2프레임 넘게 안 그린 물건(창고에 들어감·반송 등) 기록 삭제.
        private void CleanUp(int frame)
        {
            if (_cleanedFrame == frame) return;
            _cleanedFrame = frame;
            _stale.Clear();
            foreach (var pair in _tracks)
                if (pair.Value.LastFrame < frame - 2) _stale.Add(pair.Key);
            foreach (var item in _stale) _tracks.Remove(item);
        }
    }
}
