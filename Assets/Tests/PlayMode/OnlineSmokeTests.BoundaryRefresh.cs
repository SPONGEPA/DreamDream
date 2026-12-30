using System.Collections;
using NUnit.Framework;
using Script;
using Script.Map;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode
{
    public sealed partial class OnlineSmokeTests
    {
        [UnityTest]
        public IEnumerator BoundaryLiveRefresh()
        {
            yield return StartTileDuel();
            yield return UseTileTopDown();
            var camera = Camera.main;
            var follow = camera.GetComponent<ArenaCameraFollow>();
            var player = DreamDreamGame.Active.LocalCharacter.transform;
            Assert.AreSame(player, follow.Target);
            var boundary = Object.FindObjectOfType<MapBoundary>();
            Assert.IsNotNull(boundary);
            var mode = boundary.mode;
            Assert.AreEqual(MapBoundary.Mode.Children, mode);
            Assert.IsNotNull(boundary.source);
            Assert.IsTrue(boundary.TryGetBounds(out var original));
            Assert.Less(Vector3.Distance(original.Center, new Vector3(0f, 0f, 2f)), 0.01f);
            var padding = boundary.padding;
            Assert.Less(Vector2.Distance(original.Size, new Vector2(24f, 16f) + padding * 2f), 0.01f);
            CheckCameraCorners(camera, Rect.MinMaxRect(-12f - padding.x, -6f - padding.y, 12f + padding.x, 10f + padding.y), 0f);

            var sourceName = boundary.source.name;
            var center = boundary.customCenter;
            var size = boundary.customSize;
            var root = boundary.transform;
            var rotation = root.localRotation;
            try
            {
                boundary.source.name = "RenamedTileSource";
                boundary.padding = new Vector2(-0.5f, -0.25f);
                Assert.IsTrue(boundary.Refresh());
                yield return null;
                CheckCameraCorners(camera, Rect.MinMaxRect(-11.5f, -5.75f, 11.5f, 9.75f), 0f, -1, -1);
                Assert.AreSame(player, follow.Target);

                var oldSize = camera.orthographicSize;
                var yaw = Quaternion.Euler(0f, 30f, 0f);
                var expectedRight = yaw * camera.transform.right;
                boundary.mode = MapBoundary.Mode.Custom;
                boundary.padding = Vector2.zero;
                root.rotation = yaw * root.rotation;
                var feet = player.position;
                feet.y = original.Center.y;
                boundary.customCenter = root.InverseTransformPoint(feet);
                // 宽度取当前视口的一半，保证旧视口无法落入新边界。
                boundary.customSize = new Vector2(oldSize * camera.aspect / Mathf.Abs(root.lossyScale.x),
                    original.HalfSize.y / Mathf.Abs(root.lossyScale.z));
                Assert.IsTrue(boundary.Refresh());
                yield return null;
                Assert.IsTrue(boundary.TryGetBounds(out var area));
                Assert.Less(Vector3.Angle(expectedRight, camera.transform.right), 0.1f);
                Assert.Less(camera.orthographicSize, oldSize);
                for (int x = 0; x <= 1; x++)
                for (int z = 0; z <= 1; z++)
                {
                    var point = OnGround(camera.ViewportPointToRay(new Vector3(x, z, 0f)), area.Center.y);
                    var local = area.LocalPoint(point);
                    Assert.LessOrEqual(Mathf.Abs(local.x), area.HalfSize.x + 0.015f);
                    Assert.LessOrEqual(Mathf.Abs(local.y), area.HalfSize.y + 0.015f);
                }
                Assert.AreSame(player, follow.Target);
            }
            finally
            {
                root.localRotation = rotation;
                boundary.source.name = sourceName;
                boundary.mode = mode;
                boundary.padding = padding;
                boundary.customCenter = center;
                boundary.customSize = size;
                boundary.Refresh();
            }
        }
    }
}
