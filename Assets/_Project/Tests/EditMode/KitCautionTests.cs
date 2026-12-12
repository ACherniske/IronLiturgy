using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// K13, the caution panel (plan 2026-11-29 control kit, Task 10): a grid of lens tiles, each a
    /// <see cref="KitLamp"/>, set one at a time; no garbage once running. Then the prefab.
    /// </summary>
    public class KitCautionTests
    {
        GameObject _root;
        CautionPanel _panel;
        Renderer[] _tiles;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("CautionTest");
            _tiles = new Renderer[8];
            var lamps = new KitLamp[8];
            for (int i = 0; i < 8; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "Tile_" + i;
                go.transform.SetParent(_root.transform, false);
                _tiles[i] = go.GetComponent<Renderer>();
                lamps[i] = go.AddComponent<KitLamp>();
                lamps[i].Bind(_tiles[i], -1, new Color(1f, 0.5f, 0.1f), 2f);
            }

            _panel = _root.AddComponent<CautionPanel>();
            _panel.Bind(lamps);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        float Emission(int i)
        {
            var mpb = new MaterialPropertyBlock();
            _tiles[i].GetPropertyBlock(mpb);
            Color c = mpb.GetColor("_EmissionColor");
            return c.r + c.g + c.b;
        }

        [Test]
        public void Caution_SetTile_SetsOnlyThatLamp()
        {
            _panel.Tick(0f);
            _panel.Set(2, LampMode.On);
            _panel.Tick(0.1f);
            for (int i = 0; i < 8; i++)
            {
                if (i == 2) Assert.That(Emission(i), Is.GreaterThan(1f), "tile 2 lit");
                else Assert.AreEqual(0f, Emission(i), 1e-6f, "tile " + i + " dark");
            }

            Assert.AreEqual(LampMode.On, _panel.Get(2));
            Assert.AreEqual(LampMode.Off, _panel.Get(3));
            _panel.Set(5, LampMode.Blink);
            _panel.Set(2, LampMode.Off);
            _panel.Tick(0.1f);
            Assert.AreEqual(0f, Emission(2), 1e-6f, "tile 2 out again");
            Assert.That(Emission(5), Is.GreaterThan(1f), "tile 5 blinking (on in the first quarter second)");
            _panel.Set(8, LampMode.On);    // no such tile: ignored
            _panel.Set(-1, LampMode.On);
            _panel.Tick(0.1f);
            Assert.AreEqual(0f, Emission(0), 1e-6f);
        }

        [Test]
        public void Caution_NoGC_AfterFirstFrame()
        {
            _panel.Set(1, LampMode.Blink);
            _panel.Set(4, LampMode.Dim);
            _panel.Tick(0f);
            // As KitLamp_NoGC_AfterFirstFrame: the profiler's "GC Allocated In Frame", a 1 KB positive
            // control, the least of three windows.
            using (var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame"))
            {
                long start = gc.CurrentValue;
                var control = new byte[1024];
                Assert.GreaterOrEqual(gc.CurrentValue - start, 1024, "the counter must see a known 1 KB allocation");
                System.GC.KeepAlive(control);
                long least = long.MaxValue;
                for (int window = 0; window < 3; window++)
                {
                    long before = gc.CurrentValue;
                    for (int i = 0; i < 100; i++)
                    {
                        _panel.Set(i % 8, (LampMode)(i % 4));
                        _panel.Tick(i * 0.05f);
                    }

                    least = System.Math.Min(least, gc.CurrentValue - before);
                }

                Assert.AreEqual(0, least, "bytes allocated by 100 sets and ticks (least of 3 windows)");
            }
        }

        [Test]
        public void Kit_Caution_EightTiles_EachALampWithALabel()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/ControlKit/Kit_Caution.prefab");
            Assert.IsNotNull(prefab, "Kit_Caution.prefab exists");
            var panel = prefab.GetComponent<CautionPanel>();
            Assert.IsNotNull(panel);
            var lamps = new UnityEditor.SerializedObject(panel).FindProperty("lamps");
            Assert.AreEqual(8, lamps.arraySize, "4 x 2");
            for (int i = 0; i < 8; i++)
            {
                var lamp = (KitLamp)lamps.GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.IsNotNull(lamp, "lamp " + i);
                var target = (Renderer)new UnityEditor.SerializedObject(lamp).FindProperty("target").objectReferenceValue;
                Assert.AreEqual("Tile_" + i, target.name, "lamp " + i + " lights its own tile");
                Assert.AreEqual("Kit_Lens", target.sharedMaterial.name);
                Transform label = prefab.transform.Find("Label_" + i);
                Assert.IsNotNull(label, "label " + i);
                Assert.IsFalse(string.IsNullOrEmpty(label.GetComponent<TMPro.TextMeshPro>().text));
                Vector3 d = label.position - target.bounds.center;
                Assert.That(new Vector2(d.x, d.z).magnitude, Is.LessThan(0.004f), "label " + i + " on its tile");
            }

            Assert.IsNull(prefab.GetComponentInChildren<Collider>(), "an output: nothing to grab");
        }
    }
}
