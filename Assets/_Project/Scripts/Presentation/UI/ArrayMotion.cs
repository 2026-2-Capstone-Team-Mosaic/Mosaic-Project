using System;
using Mosaic.Core;
using Motion = Mosaic.Core.ArraySortProgram.Motion;

namespace Mosaic.Presentation
{
    // 선반 좌표(360 × 232). 같은 품목이라도 칸마다 별개 물품으로 이동시킨다.
    public readonly struct ArrayMotion
    {
        public readonly float X, Y, Alpha;
        public readonly bool Active, Marker;
        public readonly int Layer;

        private ArrayMotion(float x, float y, float alpha, bool active, bool marker, int layer)
        {
            X = x; Y = y; Alpha = alpha; Active = active; Marker = marker; Layer = layer;
        }

        public static ArrayMotion Pose(int index, float arrival, ArraySortProgram.Step? current, float progress)
        {
            float at = index, lift = 0, alpha = 1;
            bool active = false, marker = false;
            int layer = 0;
            if (arrival < 1)
            {
                // 입구에서 선반을 따라 이동한 다음 빈칸에 내려놓는다.
                float t = Math.Min(1, arrival / .84f);
                at = -2 + (index + 2) * (1 - (1 - t) * (1 - t));
                lift = 48 * (float)Math.Sin(Math.PI * arrival);
                alpha = Math.Min(1, arrival * 5);
                active = true;
                layer = 3;
            }
            else if (current.HasValue)
            {
                var step = current.Value;
                int left = step.Left, right = step.Right;
                float t = progress * progress * (3 - 2 * progress);
                float arc = (float)Math.Sin(Math.PI * progress);
                marker = index == step.Marker;
                active = index == left || index == right;
                switch (step.Kind)
                {
                    case Motion.Exchange:
                        if (active)
                        {
                            bool over = index == (step.Marker == right ? right : left);
                            at += ((index == left ? right : left) - index) * t;
                            lift = (over ? 55 : -12) * arc;
                            layer = over ? 3 : 1;
                        }
                        break;
                    case Motion.Insert:
                    case Motion.Merge:
                        active = index >= left && index <= right;
                        if (!active) break;
                        bool key = index == right;
                        at += (key ? left - right : 1) * t;
                        lift = (key ? (step.Kind == Motion.Insert ? 60 : 46) : -6) * arc;
                        layer = key ? 3 : 1;
                        break;
                    case Motion.Split:
                        active = index >= left && index <= right;
                        if (active)
                        {
                            at += (index < step.Marker ? -.13f : .13f) * arc;
                            lift = (index < step.Marker ? 13 : 6) * arc;
                        }
                        break;
                    default:
                        if (marker) { lift = 15; layer = 2; }
                        else if (active) { lift = 9 * arc; layer = 1; }
                        break;
                }
            }
            return new ArrayMotion(180 + (at - 2.5f) * 47, 123 - (at - 2.5f) * 19 - lift,
                alpha, active, marker, layer);
        }
    }
}
