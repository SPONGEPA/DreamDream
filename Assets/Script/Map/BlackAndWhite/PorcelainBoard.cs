using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Script.Map.BlackAndWhite
{
    internal sealed class PorcelainBoard : MonoBehaviour
    {
        private const float Depth = .06f, FlipTime = .26f, SettleTime = .08f;
        private const string Folder = "Prefab/Map/BlackAndWhite/";
        private readonly Tile[] tiles = new Tile[BlackAndWhiteRuleHandler.CellCount];
        private Material white, black;
        private Mesh tileMesh, boxMesh;
        private PorcelainReflection reflections;

        private struct Tile
        {
            public int Index;
            public Transform Model;
            public MeshRenderer Face;
            public Material Target;
            public Vector3 Rest;
            public bool Pressed, Turning;
            public float Time, StartY, Duration;
        }

        internal static PorcelainBoard Open(Transform grid, Renderer[] cells, BlackAndWhiteScore score)
        {
            var board = grid.parent.GetComponentInChildren<PorcelainBoard>(true);
            if (board == null)
            {
                board = new GameObject("PorcelainBoard").AddComponent<PorcelainBoard>();
                board.transform.SetParent(grid.parent, false);
                board.transform.position = grid.position;
                board.Build(cells);
            }
            for (int i = 0; i < cells.Length; i++)
            {
                ref Tile tile = ref board.tiles[i];
                tile.Target = score.OwnerAt(i) == 1 ? board.white : board.black;
                tile.Pressed = false;
                tile.Index = i;
                board.ResetPose(ref tile);
                cells[i].enabled = false;
            }
            return board;
        }

        private static Material Load(string key) => Resources.Load<Material>(Folder + key) ??
            throw new InvalidOperationException("缺少黑白块瓷面材质：" + key);

        private void Build(Renderer[] cells)
        {
            white = Load("TileWhite");
            black = Load("TileBlack");
            var wall = Load("WallWhite");
            var joint = Load("TileJoint");
            tileMesh = CreateBox(new Vector3(.98f, Depth, .98f), .025f);
            boxMesh = CreateBox(Vector3.one * .5f, 0);
            for (int i = 0; i < cells.Length; i++)
            {
                ref Tile tile = ref tiles[i];
                tile.Rest = transform.InverseTransformPoint(cells[i].transform.position) - Vector3.up * Depth;
                tile.Face = Surface("Tile_" + i, tileMesh, tile.Rest, Vector3.one, white);
                tile.Model = tile.Face.transform;
            }
            var center = (tiles[0].Rest + tiles[tiles.Length - 1].Rest) * .5f + Vector3.up * Depth;
            float x = BlackAndWhiteRuleHandler.Columns, z = BlackAndWhiteRuleHandler.Rows;
            Surface("Joints", boxMesh, center + Vector3.down * .46f, new Vector3(x * 2, .08f, z * 2), joint);
            Surface("Back", boxMesh, center + new Vector3(0, 2.25f, z + .25f), new Vector3(2 * x + 1, 5.5f, .5f), wall);
            Surface("Front", boxMesh, center + new Vector3(0, -.2f, -z - .25f), new Vector3(2 * x + 1, .6f, .5f), wall);
            for (int sign = -1; sign <= 1; sign += 2)
                Surface(sign < 0 ? "Left" : "Right", boxMesh, center + new Vector3(sign * (x + .25f), 2.25f, 0),
                    new Vector3(.5f, 5.5f, z * 2), wall);
            reflections = gameObject.AddComponent<PorcelainReflection>();
            reflections.Initialize(transform.TransformPoint(center), white);
            foreach (var surface in GetComponentsInChildren<MeshRenderer>())
                if (surface.sharedMaterial != joint) reflections.Bind(surface);
            Surface("Surround", boxMesh, center + Vector3.down * .61f, new Vector3(120, .2f, 120), wall);
        }

        private MeshRenderer Surface(string label, Mesh mesh, Vector3 offset, Vector3 size, Material material)
        {
            var surface = new GameObject(label);
            surface.transform.SetParent(transform, false);
            surface.transform.localPosition = offset;
            surface.transform.localScale = size;
            surface.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        internal void Turn(int index, byte side, bool immediate)
        {
            ref Tile tile = ref tiles[index];
            tile.Target = side == 1 ? white : black;
            if (immediate || tile.Face.sharedMaterial == tile.Target)
            {
                ResetPose(ref tile);
                return;
            }
            tile.Pressed = false;
            tile.Turning = true;
            tile.StartY = tile.Model.localPosition.y - tile.Rest.y;
            tile.Duration = FlipTime + SettleTime;
            tile.Time = 0;
        }

        internal void SetPressed(int index, bool pressed)
        {
            ref Tile tile = ref tiles[index];
            if (tile.Pressed == pressed) return;
            if (tile.Turning) ResetPose(ref tile);
            tile.Pressed = pressed;
            tile.StartY = tile.Model.localPosition.y - tile.Rest.y;
            tile.Duration = pressed ? .08f : .12f;
            tile.Time = 0;
        }

        private void ShowFace(ref Tile tile)
        {
            tile.Face.sharedMaterial = tile.Target;
            reflections.SetFace(tile.Index, tile.Target);
        }

        private void ResetPose(ref Tile tile)
        {
            ShowFace(ref tile);
            tile.Model.localPosition = tile.Rest - (tile.Pressed ? Vector3.up * Depth : Vector3.zero);
            tile.Model.localRotation = Quaternion.identity;
            tile.Model.localScale = Vector3.one;
            tile.Turning = false;
            tile.Duration = 0;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < tiles.Length; i++)
            {
                ref Tile tile = ref tiles[i];
                if (tile.Duration <= 0) continue;
                tile.Time += dt;
                if (tile.Time >= tile.Duration)
                {
                    ResetPose(ref tile);
                    continue;
                }
                float height;
                if (!tile.Turning)
                    height = Mathf.SmoothStep(tile.StartY, tile.Pressed ? -Depth : 0f, tile.Time / tile.Duration);
                else if (tile.Time < FlipTime)
                {
                    float t = tile.Time / FlipTime;
                    float rotation = Mathf.SmoothStep(0, 1, t);
                    float rise = Mathf.Sin(t * Mathf.PI);
                    height = Mathf.Lerp(tile.StartY, 0, Mathf.Clamp01(t * 2)) + .16f * rise;
                    tile.Model.localRotation = Quaternion.AngleAxis(180f * rotation, Vector3.right);
                    tile.Model.localScale = new Vector3(1, 1, 1 - .65f * Mathf.Sin(rotation * Mathf.PI));
                    if (t >= .5f && tile.Face.sharedMaterial != tile.Target) ShowFace(ref tile);
                }
                else
                {
                    tile.Model.localRotation = Quaternion.identity;
                    tile.Model.localScale = Vector3.one;
                    ShowFace(ref tile);
                    height = -.014f * Mathf.Sin(Mathf.PI * (tile.Time - FlipTime) / SettleTime);
                }
                tile.Model.localPosition = tile.Rest + Vector3.up * height;
            }
        }

        private static Mesh CreateBox(Vector3 half, float radius)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var indices = new List<int>();
            Vector3 inner = half - Vector3.one * radius;
            int steps = radius == 0 ? 1 : 5;
            float Offset(float limit, int step)
            {
                if (step == 0) return -limit;
                if (step == steps) return limit;
                if (step == 1) return -limit + radius * .5f;
                if (step == 4) return limit - radius * .5f;
                return step == 2 ? -limit + radius : limit - radius;
            }
            for (int axis = 0; axis < 3; axis++)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int u = (axis + 1) % 3, v = (axis + 2) % 3;
                Vector3 normal = Vector3.zero;
                normal[axis] = sign;
                for (int row = 0; row <= steps; row++)
                for (int col = 0; col <= steps; col++)
                {
                    Vector3 p = normal * half[axis];
                    p[u] = sign * Offset(half[u], col);
                    p[v] = Offset(half[v], row);
                    Vector3 nearest = Vector3.Min(inner, Vector3.Max(-inner, p));
                    Vector3 outward = radius > 0 ? (p - nearest).normalized : normal;
                    int a = vertices.Count, b = a + steps + 1;
                    vertices.Add(nearest + outward * radius);
                    normals.Add(outward);
                    if (row == steps || col == steps) continue;
                    indices.Add(a); indices.Add(a + 1); indices.Add(b);
                    indices.Add(b); indices.Add(a + 1); indices.Add(b + 1);
                }
            }
            var mesh = new Mesh { name = radius > 0 ? "Bevelled porcelain" : "Porcelain wall" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(indices, 0);
            return mesh;
        }

        private void OnDestroy()
        {
            if (tileMesh != null) Destroy(tileMesh);
            if (boxMesh != null) Destroy(boxMesh);
        }
    }
}
