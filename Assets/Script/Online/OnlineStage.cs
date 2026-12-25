using System;
using System.Collections.Generic;
using UnityEngine;
using C = DreamNet.Palette;
using U = UnityEngine.Object;

namespace DreamNet
{
    internal sealed class OnlineStage : IDisposable
    {
        public const int Layer = 30;
        private const float Pitch = 69f;
        private static readonly float DepthScale = 1f / Mathf.Sin(Pitch * Mathf.Deg2Rad);
        public readonly Arena Map;
        public readonly int Round;
        private readonly Transform root;
        private readonly Material template;
        private readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();
        private readonly Mesh band, dashed;
        private readonly Pawn[] players = new Pawn[Match.Capacity];
        private readonly Renderer[] tiles = new Renderer[Board.Rows * Board.Columns];
        private readonly Stone[] stones = new Stone[Board.CardCount];
        private readonly Transform[] insects = new Transform[Board.Limit];
        private readonly Transform[] nestLights = new Transform[Board.Nests.Length];
        private Transform dreamer, finish;
        private float finishAngle;

        private sealed class Pawn
        {
            public Transform Body, Pulse, Target;
        }

        private sealed class Stone
        {
            public Transform Hinge, Empty, Gap, Shield;
            public Renderer Body;
            public Quaternion Facing;
            public float Angle;
        }

        public static void FrameCamera(Camera camera)
        {
            float unit = DuelCanvas.Unit * UnityDuelCanvas.Scale;
            camera.orthographicSize = Mathf.Max(1, Screen.height) / (2 * unit);
            var center = new Vector3((DuelCanvas.Width * 0.5f - DuelCanvas.Left) / DuelCanvas.Unit, 0,
                (DuelCanvas.Bottom - DuelCanvas.Height * 0.5f) * DepthScale / DuelCanvas.Unit);
            Quaternion angle = Quaternion.Euler(Pitch, 0, 0);
            camera.transform.SetPositionAndRotation(center - angle * Vector3.forward * 36f, angle);
        }

        public OnlineStage(Transform owner, Match game, int localId, bool duo)
        {
            Map = game.Map;
            Round = game.Round;
            root = Group(owner, Labels.Title(Map), Vector3.zero);
            root.localScale = new Vector3(1, 1, DepthScale);
            template = Resources.Load<Material>("Prefab/Dreamer/Attack/LineCube");
            band = RingMesh(false);
            dashed = RingMesh(true);
            BuildTable();
            if (Map == Arena.Tiles) BuildTiles(game);
            else if (Map == Arena.Domino) BuildDomino();
            else BuildSwarm();
            foreach (Runner p in game.Players)
                if (p != null) players[p.Id - 1] = BuildPawn(p, duo || p.Id == localId);
        }

        private static Vector3 At(Point p, float h = 0) { return new Vector3(p.X, h, p.Z); }

        private static Transform Group(Transform parent, string name, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.gameObject.layer = Layer;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        private Material Paint(int rgb)
        {
            if (materials.TryGetValue(rgb, out Material mat)) return mat;
            mat = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            Color color = UnityDuelCanvas.Tint(rgb);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.16f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 0.24f);
            }
            materials.Add(rgb, mat);
            return mat;
        }

        private Renderer Shape(Transform parent, PrimitiveType type, Vector3 position, Vector3 size, int color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.layer = Layer;
            Transform t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            t.localScale = size;
            var collider = go.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = Paint(color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private Renderer Box(Transform t, float x, float y, float z, float w, float h, float d, int color)
        {
            return Shape(t, PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(w, h, d), color);
        }

        private Transform Oval(Transform t, float x, float y, float z, float w, float h, float d, int color)
        {
            return Shape(t, PrimitiveType.Sphere, new Vector3(x, y, z), new Vector3(w, h, d), color).transform;
        }

        private Transform Disk(Transform t, float x, float h, float z, float radius, int color)
        {
            return Shape(t, PrimitiveType.Cylinder, new Vector3(x, h, z), new Vector3(2 * radius, 0.015f, 2 * radius), color).transform;
        }

        private static Mesh RingMesh(bool broken)
        {
            const int segments = 48;
            var vertices = new Vector3[segments * 2];
            var triangles = new List<int>(segments * 6);
            for (int i = 0; i < segments; i++)
            {
                float theta = 2 * Mathf.PI * i / segments;
                Vector3 radial = new Vector3(Mathf.Cos(theta), 0, Mathf.Sin(theta));
                int a = 2 * i, b = (a + 2) % vertices.Length;
                vertices[a] = radial;
                vertices[a + 1] = radial * (broken ? 0.95f : 0.86f);
                if (broken && i % 3 == 2) continue;
                triangles.Add(a); triangles.Add(a + 1); triangles.Add(b);
                triangles.Add(b); triangles.Add(a + 1); triangles.Add(b + 1);
            }
            var mesh = new Mesh { name = "Arena ring", vertices = vertices, triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Transform Ring(Transform parent, Vector3 position, float radius, int color, bool broken = false)
        {
            Transform t = Group(parent, "Ring", position);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = broken ? dashed : band;
            var renderer = t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Paint(color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.localScale = Vector3.one * radius;
            return t;
        }

        private static void Show(Transform t, bool active)
        {
            if (t.gameObject.activeSelf != active) t.gameObject.SetActive(active);
        }

        private void BuildTable()
        {
            var table = Group(root, "Arena", Vector3.zero);
            Box(table, 12, -0.39f, 8, 24.6f, 0.65f, 16.6f, C.Edge);
            Box(table, 12, -0.05f, 8, 24, 0.1f, 16, Map == Arena.Tiles ? C.Slate : C.Ground);
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -0.15f : 24.15f;
                Box(table, x, 0, 8, 0.3f, 0.36f, 16.5f, C.Slate);
                Box(table, 12, 0, i == 0 ? -0.15f : 16.15f, 24, 0.36f, 0.3f, C.Slate);
                for (int j = 0; j < 2; j++) Box(table, x, 0.19f, 3 + 10 * j, 0.16f, 0.05f, 3, i == 0 ? C.Angel : C.Demon);
            }
            if (Map == Arena.Tiles) return;
            for (int i = 1; i < Board.Width; i++) Box(table, i, 0.003f, 8, 0.02f, 0.006f, 16, 0xA7BCCE);
            for (int i = 1; i < Board.Depth; i++) Box(table, 12, 0.003f, i, 24, 0.006f, 0.02f, 0xA7BCCE);
        }

        private void BuildTiles(Match game)
        {
            var floor = Group(root, "96 tiles", Vector3.zero);
            for (int i = 0; i < tiles.Length; i++)
            {
                Point cell = Board.Tile(i);
                tiles[i] = Box(floor, cell.X, -0.03f, cell.Z, 1.92f, 0.18f, 1.92f, game.Tiles[i] == Side.Angel ? C.Ice : C.Ink);
            }
        }

        private void SyncTiles(Match game, float dt)
        {
            for (int i = 0; i < tiles.Length; i++)
            {
                Renderer tile = tiles[i];
                Material desired = Paint(game.Tiles[i] == Side.Angel ? C.Ice : C.Ink);
                Vector3 pos = tile.transform.localPosition;
                if (tile.sharedMaterial != desired)
                {
                    tile.sharedMaterial = desired;
                    pos.y = 0.14f;
                }
                else if (pos.y <= -0.03f) continue;
                else pos.y = Mathf.MoveTowards(pos.y, -0.03f, dt * 0.9f);
                tile.transform.localPosition = pos;
            }
        }

        private void BuildDomino()
        {
            var tracks = Group(root, "Three routes", Vector3.zero);
            Disk(tracks, Board.Start.X, 0.04f, Board.Start.Z, 0.87f, C.Angel);
            Ring(tracks, At(Board.Start, 0.055f), Board.StartReach, C.Slate, true);
            Disk(tracks, Board.Finish.X, 0.04f, Board.Finish.Z, 0.94f, C.Coal);
            finish = Group(tracks, "T", At(Board.Finish, 0.07f));
            Box(finish, 0, 0.76f, 0, 0.8f, 1.52f, 1.32f, C.Gold);
            for (int lane = 0; lane < Board.Lanes; lane++)
            {
                Vector3 prev = At(Board.Start);
                for (int n = 0; n <= Board.Length; n++)
                {
                    int index = lane * Board.Length + n;
                    Vector3 pos = At(n == Board.Length ? Board.Finish : Board.Slot(index));
                    Vector3 mid = (prev + pos) * 0.5f;
                    Box(tracks, mid.x, 0.013f, mid.z, 0.18f, 0.01f, (pos - prev).magnitude, 0x829CB5).transform.localRotation = Quaternion.LookRotation(pos - prev);
                    prev = pos;
                    if (n == Board.Length) break;
                    Vector3 next = At(n == Board.Length - 1 ? Board.Finish : Board.Slot(index + 1));
                    var stone = new Stone();
                    stones[index] = stone;
                    stone.Empty = Disk(tracks, pos.x, 0.045f, pos.z, 0.17f, C.Slate);
                    stone.Gap = Ring(tracks, pos + Vector3.up * 0.07f, 0.57f, 0x983750, true);
                    stone.Shield = Ring(tracks, pos + Vector3.up * 0.08f, 0.72f, C.Gold);
                    stone.Hinge = Group(tracks, "Card " + index, pos);
                    stone.Facing = Quaternion.LookRotation(next - pos);
                    stone.Body = Box(stone.Hinge, 0, 0.77f, 0, 0.89f, 1.54f, 0.48f, C.Paper);
                    Box(stone.Hinge, 0, 0.77f, 0, 0.9f, 0.04f, 0.49f, C.Edge);
                    Disk(stone.Hinge, 0, 1.55f, 0, 0.096f, C.Ink);
                    Oval(stone.Hinge, 0, 1.17f, -0.24f, 0.21f, 0.21f, 0.035f, C.Coal);
                    for (int side = -1; side <= 1; side += 2)
                        Oval(stone.Hinge, side * 0.17f, 0.39f, -0.24f, 0.15f, 0.15f, 0.035f, C.Coal);
                }
            }
            dreamer = Group(tracks, "Dreamer", Vector3.zero);
            Oval(dreamer, 0, 0, 0, 0.92f, 0.84f, 0.9f, C.Purple);
            for (int k = -1; k <= 1; k += 2) Oval(dreamer, k * 0.16f, 0.27f, -0.27f, 0.1f, 0.1f, 0.18f, C.Ink);
            Oval(dreamer, 0.3f, 0.45f, 0.22f, 0.3f, 0.3f, 0.3f, C.Gold);
        }

        private void SyncDomino(Match game, float dt)
        {
            for (int i = 0; i < stones.Length; i++)
            {
                Stone stone = stones[i];
                Card card = game.Cards[i];
                Show(stone.Empty, card.Kind == CardKind.Planned);
                Show(stone.Gap, card.Kind == CardKind.Gap);
                Show(stone.Shield, card.Shield > 0 && !card.Down);
                Show(stone.Hinge, card.Kind == CardKind.Normal || card.Kind == CardKind.Gold);
                stone.Body.sharedMaterial = Paint(card.Kind == CardKind.Gold ? C.Gold : C.Paper);
                stone.Angle = Mathf.MoveTowards(stone.Angle, card.Down ? 90f : 0f, dt * 410f);
                stone.Hinge.localPosition = At(Board.Slot(i), 0.04f + 0.24f * Mathf.Sin(stone.Angle * Mathf.Deg2Rad));
                stone.Hinge.localRotation = stone.Facing * Quaternion.Euler(stone.Angle, 0, 0);
            }
            Show(dreamer, game.Dealt < Board.CardCount && game.State != Phase.Result);
            if (dreamer.gameObject.activeSelf) dreamer.localPosition = At(Board.Slot(game.NextCard), 2.2f + 0.15f * Mathf.Sin(Time.unscaledTime * 4));
            finishAngle = Mathf.MoveTowards(finishAngle, game.Winner == Side.Angel ? 90 : 0, dt * 320f);
            finish.localRotation = Quaternion.Euler(0, 0, -finishAngle);
            finish.localPosition = At(Board.Finish, 0.07f + 0.4f * Mathf.Sin(finishAngle * Mathf.Deg2Rad));
        }

        private void BuildSwarm()
        {
            var field = Group(root, "Hive", Vector3.zero);
            foreach (Block b in Board.Blocks)
            {
                Box(field, b.X, 0.3f, b.Z, b.Width, 0.6f, b.Depth, C.Slate);
                Box(field, b.X, 0.68f, b.Z, b.Width, 0.16f, b.Depth, C.Paper);
                Disk(field, b.X, 0.77f, b.Z, 0.12f, C.Ground);
            }
            for (int i = 0; i < Board.Nests.Length; i++)
            {
                Point p = Board.Nests[i];
                Disk(field, p.X, 0.03f, p.Z, 0.89f, C.Slate);
                Disk(field, p.X, 0.07f, p.Z, 0.7f, C.Coal);
                for (int j = -1; j <= 1; j++) Box(field, p.X + 0.27f * j, 0.1f, p.Z, 0.09f, 0.07f, 1.24f, C.Slate);
                nestLights[i] = Ring(field, At(p, 0.11f), 1, C.Gold);
            }
            for (int i = 0; i < insects.Length; i++)
            {
                var bug = Group(field, "Roach", Vector3.zero);
                insects[i] = bug;
                Oval(bug, 0, 0.16f, 0, 0.48f, 0.38f, 0.7f, C.Ink);
                Oval(bug, 0, 0.24f, -0.07f, 0.41f, 0.32f, 0.49f, 0xA4473E);
                for (int k = -1; k <= 1; k += 2)
                {
                    Oval(bug, k * 0.085f, 0.3f, 0.22f, 0.09f, 0.09f, 0.1f, C.Gold);
                    for (int j = -1; j <= 1; j++)
                        Box(bug, k * 0.25f, 0.07f, j * 0.2f, 0.29f, 0.05f, 0.064f, C.Ink).transform.localRotation = Quaternion.Euler(0, -j * k * 31, 0);
                }
            }
        }

        private void SyncSwarm(Match game)
        {
            for (int i = 0; i < nestLights.Length; i++)
            {
                Show(nestLights[i], game.Spawned < Board.Quota && game.Spawned % Board.Nests.Length == i);
                nestLights[i].localScale = Vector3.one * (1.02f + 0.09f * Mathf.Sin(Time.unscaledTime * 5));
            }
            for (int i = 0; i < insects.Length; i++)
            {
                Transform bug = insects[i];
                Show(bug, i < game.Bugs.Count);
                if (i >= game.Bugs.Count) continue;
                Bug b = game.Bugs[i];
                bug.localPosition = new Vector3(b.X, 0.08f, b.Z);
                bug.localRotation = Quaternion.Euler(0, b.Id * 137 + 9 * Mathf.Sin(Time.unscaledTime * 16 + b.Id), 0);
            }
        }

        private Pawn BuildPawn(Runner p, bool local)
        {
            bool angel = p.Team == Side.Angel;
            int tint = C.Team(p.Team);
            var body = Group(root, "P" + p.Id, Vector3.zero);
            Disk(body, 0, 0.11f, 0, 0.49f, C.Coal);
            Ring(body, Vector3.up * 0.15f, 0.57f, tint);
            if (local) Box(body, 0, 0.17f, -0.66f, 0.24f, 0.08f, 0.24f, C.Gold).transform.localRotation = Quaternion.Euler(0, 45, 0);
            Oval(body, 0, 0.48f, 0, 0.75f, 0.78f, 0.73f, angel ? 0x318BA3 : 0x923F63);
            var head = Group(body, "Head", new Vector3(0, 0.97f, 0));
            head.localRotation = Quaternion.Euler(49, 0, 0);
            Oval(head, 0, 0, 0, 1.02f, 1, 0.96f, tint);
            Oval(head, 0, -0.06f, -0.33f, 0.8f, 0.61f, 0.38f, angel ? C.Paper : C.Coal);
            for (int k = -1; k <= 1; k += 2)
            {
                Oval(head, k * 0.16f, -0.06f, -0.51f, 0.094f, 0.2f, 0.09f, angel ? C.Ink : C.Gold);
                if (angel)
                    Oval(body, k * 0.52f, 0.68f, 0.05f, 0.58f, 0.38f, 0.42f, C.Paper).localRotation = Quaternion.Euler(0, -k * 37, 0);
                else
                {
                    Oval(head, k * 0.36f, 0.43f, 0, 0.27f, 0.48f, 0.28f, 0xA64069).localRotation = Quaternion.Euler(0, 0, -k * 24);
                    Oval(head, k * 0.45f, 0.63f, 0, 0.15f, 0.21f, 0.17f, C.Gold);
                }
            }
            if (angel)
            {
                var halo = Ring(head, Vector3.up * 0.59f, 0.37f, C.Gold);
                halo.localRotation = Quaternion.Euler(-18, 0, 0);
            }
            if (local && Map == Arena.Swarm) Ring(body, Vector3.up * 0.19f, Board.BugReach, tint, true);
            return new Pawn
            {
                Body = body, Pulse = Ring(root, Vector3.zero, 1, tint),
                Target = local && Map == Arena.Domino ? Ring(root, Vector3.zero, 0.85f, tint) : null
            };
        }

        public void Sync(Match game, float dt)
        {
            if (Map == Arena.Tiles) SyncTiles(game, dt);
            else if (Map == Arena.Domino) SyncDomino(game, dt);
            else SyncSwarm(game);
            for (int i = 0; i < players.Length; i++)
            {
                Pawn pawn = players[i];
                if (pawn == null) continue;
                Runner p = game.Players[i];
                Show(pawn.Body, p != null);
                Show(pawn.Pulse, p != null && p.Pulse > 0);
                if (pawn.Target != null)
                {
                    int target = p != null && p.Cooldown == 0 && game.Wave == 0 ? game.FindCard(p) : -1;
                    Show(pawn.Target, target >= 0);
                    if (target >= 0) pawn.Target.localPosition = At(Board.Slot(target), 0.14f);
                }
                if (p == null) continue;
                pawn.Body.localPosition = new Vector3(p.X, 0, p.Z);
                if (p.Pulse == 0) continue;
                float range = Map == Arena.Swarm ? Board.BugReach : Map == Arena.Domino ? 1 : 2.7f;
                pawn.Pulse.localPosition = new Vector3(p.CastX, 0.29f, p.CastZ);
                pawn.Pulse.localScale = Vector3.one * range * (1f - 0.8f * p.Pulse / Match.PulseTicks);
            }
        }

        public void Dispose()
        {
            if (root != null)
            {
                root.gameObject.SetActive(false);
                U.Destroy(root.gameObject);
            }
            U.Destroy(band);
            U.Destroy(dashed);
            foreach (Material mat in materials.Values) U.Destroy(mat);
        }
    }
}
