using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    internal sealed class TransportRobotView
    {
        private readonly GridView _grid;
        private Transform _body;
        private ItemView _cargo;

        public TransportRobotView(GridView grid) => _grid = grid;

        private LineRenderer _ring;
        private Material _ringMaterial;

        public float HitDistance(Ray ray)
        {
            if (_body == null || !_body.gameObject.activeInHierarchy) return float.PositiveInfinity;
            float scale = _grid.CellSize;
            var bounds = new Bounds(_body.position + Vector3.up * (0.19f * scale),
                new Vector3(0.82f, 0.38f, 0.82f) * scale);
            float distance = bounds.IntersectRay(ray, out var hit) ? hit : float.PositiveInfinity;
            if (_cargo != null && new Bounds(_cargo.transform.position, Vector3.one * 0.32f)
                .IntersectRay(ray, out hit)) distance = Mathf.Min(distance, hit);
            return distance;
        }

        private void ShowRing(bool selected)
        {
            if (selected && _ring == null)
            {
                _ring = new GameObject("Selection").AddComponent<LineRenderer>();
                _ring.transform.SetParent(_body, false);
                _ringMaterial = new Material(Shader.Find("Sprites/Default"));
                _ring.sharedMaterial = _ringMaterial;
                _ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _ring.useWorldSpace = false;
                _ring.loop = true;
                _ring.widthMultiplier = 0.045f;
                _ring.startColor = _ring.endColor = new Color32(255, 205, 38, 255);
                _ring.positionCount = 48;
                for (int i = 0; i < _ring.positionCount; i++)
                {
                    float a = i * 2 * Mathf.PI / _ring.positionCount;
                    _ring.SetPosition(i, new Vector3(Mathf.Cos(a) * .51f, .035f, Mathf.Sin(a) * .51f));
                }
            }
            if (_ring != null) _ring.enabled = selected;
        }

        public void Render(TransportRobot robot, bool selected)
        {
            if (robot.State == RobotState.Offline)
            {
                if (_body != null) _body.gameObject.SetActive(false);
                ReleaseCargo();
                return;
            }
            if (_body == null) CreateBody();
            if (!_body.gameObject.activeSelf) _body.gameObject.SetActive(true);
            var from = _grid.ToWorld(robot.Position);
            var to = _grid.ToWorld(robot.Next);
            ShowRing(selected);
            _body.position = Vector3.Lerp(from, to, robot.StepProgress);
            if (to != from) _body.forward = to - from;

            if (_cargo != null && _cargo.Item != robot.Cargo) ReleaseCargo();
            if (robot.Cargo == null || _grid.ItemPool == null) return;
            if (_cargo == null) _cargo = _grid.ItemPool.Get(robot.Cargo, _grid.ItemStyle);

            var deck = _body.position + Vector3.up * ((_grid.RobotModel != null ? 0.345f : 0.32f) * _grid.CellSize + 0.145f);
            var dock = _grid.AreaCenter(robot.Outbound.Position, robot.Outbound.Size, 0.545f);
            float t = Mathf.Clamp01(robot.UnloadProgress / 0.6f);
            _cargo.transform.position = Vector3.Lerp(deck, dock, t) + Vector3.up * (0.6f * t * (1f - t));
        }

        private void CreateBody()
        {
            _body = new GameObject("Transport Robot").transform;
            _body.SetParent(_grid.transform, false);
            _body.localScale = Vector3.one * _grid.CellSize;
            if (_grid.RobotModel != null)
            {
                Object.Instantiate(_grid.RobotModel, _body, false);
                return;
            }
            var dark = new Color(0.08f, 0.12f, 0.18f);
            Part("Chassis", new Vector3(0, 0.16f, 0), new Vector3(0.56f, 0.2f, 0.72f), new Color(1f, 0.48f, 0.06f));
            Part("Deck", new Vector3(0, 0.29f, 0), new Vector3(0.56f, 0.06f, 0.56f), dark);
            Part("Sensor", new Vector3(0, 0.22f, 0.365f), new Vector3(0.32f, 0.07f, 0.03f), Color.cyan);
            for (int side = -1; side <= 1; side += 2)
                Part("Track", new Vector3(side * 0.32f, 0.11f, 0), new Vector3(0.1f, 0.22f, 0.6f), dark);
        }

        private void Part(string name, Vector3 position, Vector3 scale, Color color)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            Object.Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(_body, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            RendererTint.SetColor(part.GetComponent<Renderer>(), color);
        }

        private void ReleaseCargo()
        {
            if (_cargo != null) _grid.ItemPool.Release(_cargo);
            _cargo = null;
        }

        public void Dispose()
        {
            ReleaseCargo();
            if (_ringMaterial != null) Object.Destroy(_ringMaterial);
            if (_body != null) Object.Destroy(_body.gameObject);
        }
    }
}
