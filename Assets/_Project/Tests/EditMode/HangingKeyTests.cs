using IronLiturgy.Mech;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The key on its hook (overhead panels plan, Task 5, owner 2026-12-09): a split ring hangs on the hook and
    /// swings with the cockpit's motion; the key and its REMOVE BEFORE FLIGHT tag hang side by side from the
    /// ring's bottom (owner: "hang from split ring") and swing on it. None goes through the panel, the tag never
    /// through the key. Each piece's local +Y points from its pivot along its length.
    /// </summary>
    public class HangingKeyTests
    {
        const float Dt = 1f / 72f;
        // keyhook.py, as Kit_KeyHook: the ring's centre 6.3 mm under the hook, the key and the tag on its bottom wire.
        const float RingCentre = 0.0063f, RingReach = 0.0149f, KeyCom = 0.013f, KeyTip = 0.0265f, TagEnd = 0.1056f;
        static readonly Vector3 KeyOnRing = new Vector3(-0.0012f, 0.01421f, 0f), TagOnRing = new Vector3(0.0010f, 0.01424f, 0f);
        static readonly Vector3 TagCentre = new Vector3(0f, 0.0496f, 0f);
        const float SideClear = 0.0015f;
        GameObject _root;
        Transform _ring, _key, _tag;
        HangingKey _hang;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("HookTest");
            _root.transform.SetPositionAndRotation(new Vector3(0.1f, 1.5f, 0.2f), Quaternion.Euler(180f, 0f, 0f));   // overhead
            var hook = new Vector3(0f, 0.012f, 0f);
            _ring = Piece("Ring", hook);
            _key = Piece("Key", hook + KeyOnRing);
            _tag = Piece("Tag", hook + TagOnRing);
            _hang = _root.AddComponent<HangingKey>();
            _hang.Bind(_ring, RingCentre, RingReach, _key, KeyCom, KeyTip, _tag, TagCentre, TagEnd, SideClear);
        }

        Transform Piece(string name, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(_root.transform, false);
            t.localPosition = at;
            return t;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        void Run(float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) _hang.Tick(Dt);
        }

        static float Off(Transform t, Vector3 dir) => Vector3.Angle(t.up, dir);

        [Test]
        public void Tag_KnockedAside_ByAHand_ThenHangsAgain()
        {
            // Look gate 2 (owner 2026-12-09): the flight tag takes the purge chain's swing: a free hand is a ball
            // it's knocked aside by, never into.
            Run(4f);
            Vector3 centre = _tag.TransformPoint(TagCentre);
            Vector3 from = centre + Vector3.left * 0.12f, to = centre + Vector3.right * 0.12f;
            float swung = 0f;
            for (int i = 0; i <= 30; i++)
            {
                Vector3 hand = Vector3.Lerp(from, to, i / 30f);
                _hang.HandAt(0, hand);
                _hang.Tick(Dt);
                Assert.GreaterOrEqual(Vector3.Distance(_tag.TransformPoint(TagCentre), hand), HangingKey.HandReach - 0.002f,
                    $"step {i}: the tag never inside the hand");
                swung = Mathf.Max(swung, Off(_tag, Vector3.down));
            }
            Assert.Greater(swung, 15f, "knocked aside");
            Run(12f);
            Assert.Less(Off(_tag, Vector3.down), 3f, "hangs again");
        }

        [Test]
        public void Hangs_AlongGravity_OnATiltedPanel()
        {
            _root.transform.rotation = Quaternion.Euler(150f, 30f, 0f);   // overhead, sloping toward the pilot
            Run(8f);
            Assert.Less(Off(_ring, Vector3.down), 2f, "the ring hangs straight down");
            Assert.Less(Off(_key, Vector3.down), 2f, "the key under it");
            Assert.Less(Off(_tag, Vector3.down), 2f, "and its tag beside the key");
            Assert.Less(Vector3.Distance(_key.position, _ring.TransformPoint(KeyOnRing)), 1e-4f, "the key hangs from the ring");
            Assert.Less(Vector3.Distance(_tag.position, _ring.TransformPoint(TagOnRing)), 1e-4f, "and so does the tag");
        }

        [Test]
        public void PanelMoves_KeySwings_TagLagsTheKey_ThenSettles()
        {
            Run(2f);
            float keyLean = 0f, tagOnKey = 0f, v = 0f;
            for (int k = 0; k < 72; k++)
            {
                v = k < 20 ? v + 3f * Dt : k < 40 ? v - 3f * Dt : 0f;   // a lurch along +X and back to rest
                _root.transform.position += new Vector3(v * Dt, 0f, 0f);
                _hang.Tick(Dt);
                keyLean = Mathf.Max(keyLean, Off(_key, Vector3.down));
                tagOnKey = Mathf.Max(tagOnKey, Vector3.Angle(_tag.up, _key.up));
            }

            Assert.Greater(keyLean, 5f, "the key swings when the cockpit lurches");
            Assert.Greater(tagOnKey, 2f, "the tag swings on the key, not as part of it");
            Run(15f);
            Assert.Less(Off(_key, Vector3.down), 1f, "settled");
            Assert.Less(Off(_tag, Vector3.down), 1f);
        }

        [Test]
        public void Ring_SwingsOnTheHook_CarryingTheKeyAndTag()
        {
            Run(2f);
            float ringLean = 0f, worst = 0f, v = 0f;
            for (int k = 0; k < 72; k++)
            {
                v = k < 20 ? v + 3f * Dt : k < 40 ? v - 3f * Dt : 0f;
                _root.transform.position += new Vector3(v * Dt, 0f, 0f);
                _hang.Tick(Dt);
                ringLean = Mathf.Max(ringLean, Off(_ring, Vector3.down));
                worst = Mathf.Max(worst, Vector3.Distance(_key.position, _ring.TransformPoint(KeyOnRing)),
                    Vector3.Distance(_tag.position, _ring.TransformPoint(TagOnRing)));
            }

            Assert.Greater(ringLean, 5f, "the ring swings on the hook");
            Assert.Less(worst, 1e-4f, "carrying the key and the tag on its bottom");
            Assert.Less(Vector3.Distance(_ring.localPosition, new Vector3(0f, 0.012f, 0f)), 1e-5f, "the ring stays on the hook");
        }

        [Test]
        public void SteadyAcceleration_HangsAtGravityPlusTheLurch()
        {
            // The air moves with the cabin: drag works on the swing, not the cockpit's speed (before, at 2 m/s a
            // lurch read as a gale and blew the streamer out to over 40 deg).
            Run(2f);
            const float A = 2f;
            float v = 0f;
            for (float t = 0f; t < 4f; t += Dt)
            {
                v += A * Dt;
                _root.transform.position += new Vector3(0f, 0f, v * Dt);
                _hang.Tick(Dt);
            }

            float expected = Mathf.Atan2(A, -Physics.gravity.y) * Mathf.Rad2Deg;
            Vector3 apparent = (Physics.gravity - new Vector3(0f, 0f, A)).normalized;
            Assert.Less(Off(_ring, apparent), 1.5f, "the ring hangs along gravity less the lurch");
            Assert.Less(Off(_key, apparent), 1.5f, "the key hangs along gravity less the lurch (" + expected.ToString("F1") + " deg back)");
            Assert.Less(Off(_tag, apparent), 1.5f, "and so does its streamer");
        }

        [Test]
        public void Tag_NeverSwingsThroughTheKey()
        {
            // The tag hangs in front of the key's face from the same ring; shaken hard across the key's face it
            // keeps to its side (the key's +X), its centre at least SideClear off the key's plane.
            Run(1f);
            float worst = float.MaxValue, v = 0f;
            for (int k = 0; k < 216; k++)
            {
                v += (k % 24 < 12 ? 6f : -6f) * Dt;
                _root.transform.position += _key.right * (v * Dt);
                _hang.Tick(Dt);
                Vector3 hook = _key.position;
                worst = Mathf.Min(worst, Vector3.Dot(_tag.TransformPoint(TagCentre) - hook, _key.right));
            }

            Assert.GreaterOrEqual(worst, SideClear - 1e-4f, "the streamer never swings through the key");
        }

        [Test]
        public void NeverThroughThePanel()
        {
            _root.transform.rotation = Quaternion.Euler(20f, 0f, 0f);   // facing up: gravity pulls them into it
            Run(4f);
            float keyEnd = _root.transform.InverseTransformPoint(_key.TransformPoint(new Vector3(0f, 0.026f, 0f))).y;
            float tagEnd = _root.transform.InverseTransformPoint(_tag.TransformPoint(new Vector3(0f, TagEnd, 0f))).y;
            Assert.GreaterOrEqual(keyEnd, HangingKey.Clearance - 1e-4f, "the key's tip lies on the panel, not in it");
            Assert.GreaterOrEqual(tagEnd, HangingKey.Clearance - 1e-4f, "and the streamer's end");
        }

        [Test]
        public void Teleported_StartsAgainAtRest()
        {
            Run(1f);
            _root.transform.position += new Vector3(30f, 0f, 0f);   // a scene load or respawn, not a lurch
            _hang.Tick(Dt);
            Assert.Less(Off(_key, Vector3.down), 1f, "no wild swing");
        }

        [Test]
        public void Tick_NoGarbage()
        {
            void Shake()
            {
                for (int k = 0; k < 60; k++)
                {
                    _root.transform.position += new Vector3(Mathf.Sin(k * 0.3f) * 0.01f, 0f, 0f);
                    _hang.Tick(Dt);
                }
            }

            Shake();
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            Shake();
            long after = System.GC.GetAllocatedBytesForCurrentThread();
            Assert.AreEqual(0, after - before, "swinging: no garbage");
        }

        // ---- the prefab ------------------------------------------------------------------------

        static Vector3 FaceNormal(Transform face)
        {
            Mesh m = face.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] v = m.vertices;
            int[] t = m.triangles;
            return face.TransformDirection(Vector3.Cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]]).normalized);
        }

        [Test]
        public void Prefab_KitRules_AndTheTag()
        {
            const string Path = "Assets/_Project/Prefabs/ControlKit/Kit_KeyHook.prefab";
            const float Tile = 1f / 8f;
            const int TileIndex = 22;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            Assert.IsNotNull(prefab, Path + " exists");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                Assert.IsNotNull(go.GetComponent<KitPart>(), "a KitPart");
                var hang = go.GetComponent<HangingKey>();
                Assert.IsNotNull(hang, "a HangingKey");
                var so = new SerializedObject(hang);
                Assert.AreEqual(go.transform.Find("KitKeyHook/Key"), so.FindProperty("key").objectReferenceValue, "swings the key");
                Assert.AreEqual(go.transform.Find("KitKeyHook/Tag"), so.FindProperty("streamer").objectReferenceValue, "and the streamer's end");
                Assert.AreEqual(0, go.GetComponentsInChildren<Collider>(true).Length, "a still prop for the hands: no colliders");
                Assert.IsNotNull(go.transform.Find("KitKeyHook/Ring"), "a split ring");
                Assert.AreEqual(go.transform.Find("KitKeyHook/Ring"), so.FindProperty("ring").objectReferenceValue, "the split ring on the hook");
                Vector3 keyOn = so.FindProperty("keyOnRing").vector3Value, tagOn = so.FindProperty("tagOnRing").vector3Value;
                Assert.Less(Vector3.Distance(keyOn, tagOn), 0.005f, "the key and the tag side by side on the ring (owner), not one on the other");
                Assert.That(keyOn.y, Is.InRange(0.01f, 0.02f), "on its bottom wire");

                // The streamer is embroidered fabric (owner's references, 2026-12-09): both faces carry the fabric
                // material (weave, overlocked edge, satin-stitch REMOVE BEFORE FLIGHT, the ring's hole cut out).
                Transform tag = go.transform.Find("KitKeyHook/Tag");
                Assert.AreEqual(0, tag.GetComponentsInChildren<TextMeshPro>(true).Length, "the words are stitched into the fabric, not floating text");
                Transform front = tag.Find("Face_Front"), back = tag.Find("Face_Back");
                Assert.IsNotNull(front, "a front face");
                Assert.IsNotNull(back, "a back face");
                foreach (Transform face in new[] { front, back })
                {
                    Material m = face.GetComponent<MeshRenderer>().sharedMaterial;
                    Assert.AreEqual("Tag_Fabric", m.name, face.name + " is fabric");
                    Assert.IsNotNull(m.GetTexture("_BaseMap"), "woven and embroidered");
                    Assert.IsNotNull(m.GetTexture("_BumpMap"), "with its stitches in relief");
                    Assert.AreEqual(1f, m.GetFloat("_AlphaClip"), "the ring's hole cut out");
                }
                Assert.Less(Vector3.Dot(FaceNormal(front), FaceNormal(back)), -0.99f, "one each side");

                int tris = 0;
                float x0 = (TileIndex % 8) * Tile, y0 = (TileIndex / 8) * Tile;
                foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.transform.name.StartsWith("Face_")) continue;   // the fabric's own 0..1 UVs, not the kit atlas
                    Mesh m = mf.sharedMesh;
                    tris += m.triangles.Length / 3;
                    foreach (Vector2 p in m.uv)
                    {
                        Assert.That(p.x, Is.InRange(x0 - 1e-4f, x0 + Tile + 1e-4f), mf.name + " UV in tile 22");
                        Assert.That(p.y, Is.InRange(y0 - 1e-4f, y0 + Tile + 1e-4f), mf.name + " UV in tile 22");
                    }
                }
                Assert.That(tris, Is.LessThan(2000), "under 2,000 triangles");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
