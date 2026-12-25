using System.Collections;
using NUnit.Framework;
using Script.Map;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode
{
    public sealed partial class OnlineSmokeTests
    {
        [UnityTest]
        public IEnumerator BoundarySourcesAndTransforms()
        {
            var root = new GameObject().transform;
            try
            {
                root.SetPositionAndRotation(new Vector3(13, 4, -7), Quaternion.Euler(0, 37, 0));
                root.localScale = new Vector3(2, 1, 3);
                var boundary = root.gameObject.AddComponent<MapBoundary>();
                boundary.source = new GameObject().transform;
                boundary.source.SetParent(root, false);

                BoxCollider Box(float x, float z, float width, float depth)
                {
                    var child = new GameObject().transform;
                    child.SetParent(boundary.source, false);
                    child.localPosition = new Vector3(x, 0, z);
                    var box = child.gameObject.AddComponent<BoxCollider>();
                    box.size = new Vector3(width, 2, depth);
                    return box;
                }

                MapBounds Check(MapBoundary.Mode mode, Vector3 localCenter, Vector2 worldSize)
                {
                    boundary.mode = mode;
                    Assert.IsTrue(boundary.Refresh(), boundary.Error);
                    Assert.IsTrue(boundary.TryGetBounds(out var bounds));
                    Assert.Less(Vector3.Distance(root.TransformPoint(localCenter), bounds.Center), 0.001f, mode.ToString());
                    Assert.Less(Vector2.Distance(worldSize, bounds.Size), 0.001f, mode.ToString());
                    Assert.Less(Vector3.Distance(root.forward, bounds.Rotation * Vector3.forward), 0.001f);
                    return bounds;
                }

                var floor = Box(-1, 2, 6, 16);
                floor.transform.localRotation = Quaternion.Euler(0, 90, 0);
                floor.center = Vector3.right;
                boundary.ground = floor;
                Check(MapBoundary.Mode.Ground, new Vector3(-1, 1, 1), new Vector2(32, 18));

                boundary.layers = 1 << 0;
                floor.gameObject.layer = 2;
                Box(-4, 1, 1, 10);
                Box(6, 1, 1, 10);
                Box(1, -3, 12, 1);
                Box(1, 5, 12, 1);
                Box(0, 0, 1, 2); // Interior partition, not a perimeter wall.
                Box(20, 0, 1, 2).gameObject.layer = 2;
                Box(21, 0, 1, 2).enabled = false;
                Box(22, 0, 1, 2).isTrigger = true;
                Box(23, 0, 1, 2).gameObject.SetActive(false);
                Check(MapBoundary.Mode.Children, Vector3.one, new Vector2(24, 30));
                Check(MapBoundary.Mode.Walls, Vector3.one, new Vector2(18, 18));
                boundary.ground = null;
                Check(MapBoundary.Mode.Walls, new Vector3(1, 0, 1), new Vector2(18, 21));

                boundary.customCenter = new Vector3(-2, 2, 1);
                boundary.customSize = new Vector2(5, 4);
                boundary.padding = new Vector2(1, -2);
                var area = Check(MapBoundary.Mode.Custom, boundary.customCenter, new Vector2(12, 8));
                Assert.IsTrue(area.Contains(area.Center + root.rotation * new Vector3(5, 9, -3)));
                var outside = area.Center + root.rotation * new Vector3(8, 9, -5);
                Assert.IsFalse(area.Contains(outside));
                var corner = area.Center + root.rotation * new Vector3(6, 0, -4);
                Assert.Less(Vector3.Distance(corner, area.Clamp(outside)), 0.001f);

                Assert.IsTrue(area.Contains(area.Clamp(outside)));
                int revision = boundary.Revision;
                Assert.IsTrue(boundary.TryGetBounds(out _));
                Assert.AreEqual(revision, boundary.Revision);
                root.position += Vector3.forward * 7;
                Assert.IsTrue(boundary.TryGetBounds(out var moved));
                Assert.Less(Vector3.Distance(area.Center + Vector3.forward * 7, moved.Center), 0.001f);
                Assert.AreEqual(revision + 1, boundary.Revision);
                Check(MapBoundary.Mode.Custom, boundary.customCenter, area.Size);
                boundary.padding = new Vector2(-6, 0);
                Assert.IsFalse(boundary.Refresh());
                Assert.IsFalse(boundary.TryGetBounds(out _));
                var sphere = root.gameObject.AddComponent<SphereCollider>();
                sphere.radius = 5f;
                root.localScale = Vector3.one;
                boundary.padding = Vector2.zero;
                boundary.ground = sphere;
                Check(MapBoundary.Mode.Ground, Vector3.up * 5, new Vector2(10, 10));
            }
            finally
            {
                Object.Destroy(root.gameObject);
            }
            yield return null;
        }
    }
}
