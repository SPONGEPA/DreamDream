using System.Collections.Generic;
using DreamNet;
using UnityEngine;

namespace Script.Charactor.Pattern
{
    internal sealed class WarningRangeMeshes
    {
        private readonly MeshFilter[] _filters;
        private readonly Mesh[] _circles = new Mesh[3];
        private readonly Mesh[] _shaped = new Mesh[3];
        private AreaRange _baked;

        internal WarningRangeMeshes(GameObject warning, Transform progress, GameObject impact)
        {
            _filters = new[]
            {
                warning.transform.Find("Boundary").GetComponent<MeshFilter>(),
                progress.GetComponent<MeshFilter>(),
                impact.GetComponent<MeshFilter>()
            };
            for (int i = 0; i < _filters.Length; i++)
            {
                _circles[i] = _filters[i].sharedMesh;
                _shaped[i] = new Mesh { name = "Warning " + _filters[i].name, hideFlags = HideFlags.HideAndDontSave };
            }
        }

        internal void Apply(AreaRange range)
        {
            bool circle = range.Shape == AreaShape.Circle;
            if (!circle && !_baked.SameDimensions(range))
            {
                Bake(range);
                _baked = range;
            }
            for (int i = 0; i < _filters.Length; i++)
                _filters[i].sharedMesh = circle ? _circles[i] : _shaped[i];
        }

        internal void Release()
        {
            foreach (var mesh in _shaped) Object.Destroy(mesh);
        }

        private void Bake(AreaRange range)
        {
            var surface = new Surface(range);
            float stroke = WarningGeometry.Stroke(range);
            surface.Fill(0, 0.040f);
            surface.Border(1, 0.047f, 0f, stroke);
            surface.Border(2, 0.053f, 0.12f * stroke, 0.83f * stroke);
            surface.Border(3, 0.062f, 0.24f * stroke, 0.47f * stroke);
            surface.Finish(_shaped[0], 4);

            surface.Band(0, 0.073f, 0f, stroke);
            surface.Band(1, 0.082f, stroke * 0.16f, stroke * 0.82f);
            if (range.Shape != AreaShape.Ring) surface.Fill(2, 0.069f);
            surface.Finish(_shaped[1], 3);

            surface.Fill(0, 0.051f);
            surface.Border(1, 0.061f, 0f, stroke * 1.65f);
            surface.Border(2, 0.077f, stroke * 0.12f, stroke * 1.15f);
            surface.Border(3, 0.089f, stroke * 0.26f, stroke * 0.72f);
            surface.Finish(_shaped[2], 4);
        }

        private sealed class Surface
        {
            private readonly AreaRange _range;
            private readonly int _count;
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<int>[] _indices = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };

            internal Surface(AreaRange range)
            {
                _range = range;
                _count = WarningGeometry.VertexCount(range);
            }

            private int Contour(float y, float inset)
            {
                int start = _vertices.Count;
                for (int i = 0; i < _count; i++)
                {
                    var p = WarningGeometry.Vertex(_range, i, _count, inset);
                    _vertices.Add(new Vector3(p.x, y, p.y));
                }
                return start;
            }

            internal void Fill(int slot, float y)
            {
                if (_range.Shape == AreaShape.Ring)
                {
                    Band(slot, y, 0f, _range.Radius - _range.InnerRadius);
                    return;
                }
                int edge = Contour(y, 0f);
                int center = _vertices.Count;
                _vertices.Add(new Vector3(0f, y, 0f));
                bool open = _range.Shape == AreaShape.Sector && _range.Angle < 360f;
                var indices = _indices[slot];
                for (int i = open ? 1 : 0; i < (open ? _count - 1 : _count); i++)
                {
                    indices.Add(center);
                    indices.Add(edge + i);
                    indices.Add(edge + (i + 1) % _count);
                }
            }

            internal void Border(int slot, float y, float outer, float inner)
            {
                Band(slot, y, outer, inner);
                if (_range.Shape != AreaShape.Ring) return;
                float span = _range.Radius - _range.InnerRadius;
                Band(slot, y, span - inner, span - outer);
            }

            internal void Band(int slot, float y, float outer, float inner)
            {
                int a = Contour(y, outer), b = Contour(y, inner);
                var indices = _indices[slot];
                for (int i = 0; i < _count; i++)
                {
                    int next = (i + 1) % _count;
                    indices.Add(a + i);
                    indices.Add(a + next);
                    indices.Add(b + i);
                    indices.Add(a + next);
                    indices.Add(b + next);
                    indices.Add(b + i);
                }
            }

            internal void Finish(Mesh mesh, int slots)
            {
                mesh.Clear();
                mesh.SetVertices(_vertices);
                mesh.subMeshCount = slots;
                for (int i = 0; i < slots; i++)
                {
                    mesh.SetTriangles(_indices[i], i, false);
                    _indices[i].Clear();
                }
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                _vertices.Clear();
            }
        }
    }
}
