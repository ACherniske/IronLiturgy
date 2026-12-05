using System.Reflection;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// K3, the guarded toggle (plan 2026-11-29 control kit, Task 4): two flick switches, a flip-up
    /// cover over a toggle. The toggle takes no fingertips while the cover is shut, and shutting the
    /// cover over a toggle that is on pushes it off (raising onChanged(false)).
    /// </summary>
    public class KitGuardedTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
        GameObject _root;
        Transform _tip, _away;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("GuardedTest");
            _tip = new GameObject("Tip").transform;
            _away = new GameObject("Away").transform;
            _tip.SetParent(_root.transform, false);
            _away.SetParent(_root.transform, false);
            _away.localPosition = new Vector3(0f, 5f, 0f);
            _tip.position = _away.position;
            _root.AddComponent<Fingertips>().Bind(_away, _tip, _ => false);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        PokeSwitch Switch(string name, Transform parent, float off, float on, Vector3 centre)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lever = new GameObject(name + "Lever").transform;
            lever.SetParent(go.transform, false);
            lever.localRotation = Quaternion.Euler(off, 0f, 0f);
            var s = go.AddComponent<PokeSwitch>();
            void Field(string n, object v) => typeof(PokeSwitch).GetField(n, F).SetValue(s, v);
            Field("lever", lever);
            Field("offAngle", off);
            Field("onAngle", on);
            Field("fingertips", _root.GetComponent<Fingertips>());
            Field("zoneCentre", centre);
            Field("zoneSize", new Vector3(0.03f, 0.03f, 0.03f));
            s.Set(false, false);
            return s;
        }

        GuardedToggle Make(out PokeSwitch cover, out PokeSwitch toggle)
        {
            var part = new GameObject("Guarded");
            part.transform.SetParent(_root.transform, false);
            part.transform.localPosition = new Vector3(0.2f, 1f, 0.3f);
            toggle = Switch("Toggle", part.transform, 25f, -25f, new Vector3(0f, 0.022f, 0f));
            cover = Switch("Cover", part.transform, 0f, -105f, new Vector3(0f, 0.022f, 0.028f));
            cover.transform.localPosition = new Vector3(0f, 0f, -0.018f);
            var g = part.AddComponent<GuardedToggle>();
            typeof(GuardedToggle).GetField("cover", F).SetValue(g, cover);
            typeof(GuardedToggle).GetField("toggle", F).SetValue(g, toggle);
            g.Init();
            return g;
        }

        // A flick of the toggle's bat from off toward on (its tip swings toward -Z), one pass.
        void FlickToggle(PokeSwitch toggle)
        {
            _tip.position = _away.position;
            toggle.Tick(1f / 72f);
            Transform frame = toggle.transform;
            for (float a = -0.012f; a <= 0.012f; a += 0.003f)
            {
                _tip.position = frame.TransformPoint(Quaternion.Euler(25f, 0f, 0f) * new Vector3(0f, 0.022f, -a));
                toggle.Tick(1f / 72f);
            }

            _tip.position = _away.position;
            toggle.Tick(1f / 72f);
        }

        [Test]
        public void Guarded_ToggleDead_WhileCoverShut()
        {
            GuardedToggle g = Make(out PokeSwitch cover, out PokeSwitch toggle);
            Assert.IsFalse(g.CoverOpen);
            Assert.IsFalse(toggle.Pokeable, "shut cover: the toggle takes no fingertips");
            FlickToggle(toggle);
            Assert.IsFalse(toggle.IsOn, "a flick under the shut cover does nothing");

            cover.Set(true);
            Assert.IsTrue(g.CoverOpen);
            Assert.IsTrue(toggle.Pokeable, "open cover: live");
            FlickToggle(toggle);
            Assert.IsTrue(toggle.IsOn, "the same flick throws it with the cover up");
            Assert.IsTrue(g.IsOn);
        }

        [Test]
        public void Kit_Guarded_CoverHingesAtItsOrigin()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/ControlKit/Kit_Guarded.prefab");
            Assert.IsNotNull(prefab, "Kit_Guarded.prefab exists");
            var g = prefab.GetComponent<GuardedToggle>();
            Assert.IsNotNull(g, "a GuardedToggle on the root");
            var so = new UnityEditor.SerializedObject(g);
            var cover = (PokeSwitch)so.FindProperty("cover").objectReferenceValue;
            var toggle = (PokeSwitch)so.FindProperty("toggle").objectReferenceValue;
            Assert.IsNotNull(cover, "cover set");
            Assert.IsNotNull(toggle, "toggle set");
            Transform Lever(PokeSwitch s) => (Transform)new UnityEditor.SerializedObject(s).FindProperty("lever").objectReferenceValue;
            float On(PokeSwitch s) => new UnityEditor.SerializedObject(s).FindProperty("onAngle").floatValue;
            Transform lid = Lever(cover), bat = Lever(toggle);
            Assert.AreEqual("Cover", lid.name);
            Assert.AreEqual("Bat", bat.name);
            Assert.IsNotNull(prefab.GetComponent<KitPart>(), "seeded wear");

            // The hinge is the cover's origin: its mesh starts at the origin's back and bottom.
            Bounds b = lid.GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.That(b.min.z, Is.InRange(-0.002f, 0f), "mesh begins at the hinge (back)");
            Assert.That(b.min.y, Is.InRange(-0.002f, 0f), "and at the hinge (height)");
            // Opening swings the lip back past the hinge, away from the label and clear of the bat.
            Vector3 lipShut = new Vector3(0f, b.max.y, b.max.z);
            Vector3 lipOpen = lid.localPosition + Quaternion.Euler(On(cover), 0f, 0f) * lipShut;
            Assert.That(lipOpen.z, Is.LessThan(lid.localPosition.z), "open: the lip is behind the hinge");
            Vector3 batTip = bat.localPosition + bat.localRotation * new Vector3(0f, bat.GetComponent<MeshFilter>().sharedMesh.bounds.max.y, 0f);
            Assert.That(Vector3.Distance(lipOpen, batTip), Is.GreaterThan(0.02f), "open: clear of the bat");
            // Shut, the bat at off sits inside the cover.
            Vector3 tipInCover = Quaternion.Inverse(lid.localRotation) * (batTip - lid.localPosition);
            Assert.That(b.Contains(tipInCover), Is.True, "shut: the bat's tip is under the cover");
            Assert.IsEmpty(prefab.GetComponentsInChildren<Collider>(true), "no colliders");
            Assert.AreEqual("ARM", prefab.GetComponentInChildren<TMPro.TextMeshPro>(true).text);
        }

        [Test]
        public void Guarded_ClosingCoverOverOn_TurnsItOff()
        {
            GuardedToggle g = Make(out PokeSwitch cover, out PokeSwitch toggle);
            int offs = 0, ons = 0;
            g.onChanged.AddListener(on => { if (on) ons++; else offs++; });
            cover.Set(true);
            toggle.Set(true);
            Assert.AreEqual(1, ons, "the toggle's change comes through");
            cover.Set(false);
            Assert.IsFalse(toggle.IsOn, "closing the cover pushes the toggle off");
            Assert.IsFalse(g.IsOn);
            Assert.AreEqual(1, offs, "onChanged(false) once");
            Assert.IsFalse(toggle.Pokeable, "and it is dead again");

            cover.Set(true);
            cover.Set(false);
            Assert.AreEqual(1, offs, "closing over an off toggle raises nothing");
        }
    }
}
