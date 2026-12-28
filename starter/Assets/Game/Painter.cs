using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AlleyDock.Game
{
    /// <summary>每帧重建的彩色三角形网格。后画的盖住先画的。</summary>
    public sealed class Painter
    {
        private readonly List<Vector3> _vertices = new List<Vector3>(32768);
        private readonly List<Color32> _colors = new List<Color32>(32768);
        private readonly List<int> _triangles = new List<int>(65536);
        private readonly Mesh _mesh;

        public Painter(Transform parent, string name, Material material, int order)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            _mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            _mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void Clear()
        {
            _vertices.Clear();
            _colors.Clear();
            _triangles.Clear();
        }

        public void Apply()
        {
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_triangles, 0, false);
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(1000, 1000, 10));
        }

        private int Add(float x, float y, Color32 color)
        {
            _vertices.Add(new Vector3(x, y, 0));
            _colors.Add(color);
            return _vertices.Count - 1;
        }

        private void Tri(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
        {
            var i = Add(a.x, a.y, ca);
            Add(b.x, b.y, cb);
            Add(c.x, c.y, cc);
            Add(d.x, d.y, cd);
            Tri(i, i + 1, i + 2);
            Tri(i, i + 2, i + 3);
        }

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color) =>
            Quad(a, b, c, d, color, color, color, color);

        public void Rect(float x, float y, float width, float height, Color color) =>
            Gradient(x, y, width, height, color, color);

        /// <summary>竖直渐变矩形，(x, y) 是左下角。</summary>
        public void Gradient(float x, float y, float width, float height, Color bottom, Color top) =>
            Quad(new Vector2(x, y), new Vector2(x, y + height), new Vector2(x + width, y + height), new Vector2(x + width, y),
                bottom, top, top, bottom);

        public void Polygon(Color color, params Vector2[] points)
        {
            var first = Add(points[0].x, points[0].y, color);
            for (var i = 1; i < points.Length; i++) Add(points[i].x, points[i].y, color);
            for (var i = 1; i < points.Length - 1; i++) Tri(first, first + i, first + i + 1);
        }

        public void Ellipse(Vector2 center, float rx, float ry, Color inner, Color outer, int segments = 20)
        {
            var hub = Add(center.x, center.y, inner);
            for (var i = 0; i <= segments; i++)
            {
                var angle = Mathf.PI * 2 * i / segments;
                Add(center.x + Mathf.Cos(angle) * rx, center.y + Mathf.Sin(angle) * ry, outer);
                if (i > 0) Tri(hub, hub + i + 1, hub + i);
            }
        }

        public void Circle(Vector2 center, float radius, Color color, int segments = 16) =>
            Ellipse(center, radius, radius, color, color, segments);

        /// <summary>中心亮、边缘透明的光晕。</summary>
        public void Glow(Vector2 center, float rx, float ry, Color color) =>
            Ellipse(center, rx, ry, color, new Color(color.r, color.g, color.b, 0), 24);

        public void Line(Vector2 a, Vector2 b, float width, Color color) => Line(a, b, width, color, color);

        public void Line(Vector2 a, Vector2 b, float width, Color colorA, Color colorB)
        {
            var direction = b - a;
            if (direction.sqrMagnitude < 1e-8f) return;
            direction.Normalize();
            var side = new Vector2(-direction.y, direction.x) * (width * 0.5f);
            Quad(a - side, a + side, b + side, b - side, colorA, colorA, colorB, colorB);
        }

        /// <summary>两端圆头、两端半径可不同的胶囊，用来拼角色的躯干和四肢。</summary>
        public void Capsule(Vector2 a, Vector2 b, float radiusA, float radiusB, Color color)
        {
            var direction = b - a;
            if (direction.sqrMagnitude > 1e-6f)
            {
                direction.Normalize();
                var side = new Vector2(-direction.y, direction.x);
                Quad(a - side * radiusA, a + side * radiusA, b + side * radiusB, b - side * radiusB, color);
            }
            Circle(a, radiusA, color, 12);
            Circle(b, radiusB, color, 12);
        }
    }
}
