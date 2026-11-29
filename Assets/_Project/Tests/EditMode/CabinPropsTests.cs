using System.Collections.Generic;
using System.Reflection;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The cockpit reacts to each footfall: a hard landing flickers the cabin lamp (a soft one does
    /// not), loose items hop and nothing else does, and the hanging chain swings toward the foot.
    /// </summary>
    public class CabinPropsTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const float Dt = 1f / 90f;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        readonly List<GameObject> _made = new List<GameObject>();
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        GameObject Make(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            _made.Add(go);
            return go;
        }

        static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, F).SetValue(target, value);

        static FootPlant Plant(Foot foot, StepKind kind, float strength) => new FootPlant(foot, Vector2.zero, kind, strength);

        CabinProps MakeProps(out Transform chain, out Renderer lamp, params LooseItem[] loose)
        {
            var cabin = Make("Cabin").transform;
            var props = cabin.gameObject.AddComponent<CabinProps>();
            chain = Make("Chain", cabin).transform;
            var lampGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _made.Add(lampGo);
            lampGo.transform.SetParent(cabin, false);
            lamp = lampGo.GetComponent<Renderer>();
            Set(props, "chain", chain);
            Set(props, "lamp", lamp);
            Set(props, "loose", loose);
            props.Init();
            return props;
        }

        Color Emission(Renderer r)
        {
            r.GetPropertyBlock(_block);
            return _block.GetColor(EmissionId);
        }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // The greybox lamp material has no _EMISSION keyword, so "off" must show in the base colour too.
        Color Base(Renderer r)
        {
            r.GetPropertyBlock(_block);
            return _block.GetColor(BaseColorId);
        }

        static bool Dark(Color c) => c.r <= 1e-4f && c.g <= 1e-4f && c.b <= 1e-4f;
        static bool Dim(Color c) => c.r < 0.15f && c.g < 0.15f && c.b < 0.15f;

        LooseItem MakeItem(string name)
        {
            var go = Make(name);
            go.AddComponent<BoxCollider>();
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            var item = go.AddComponent<LooseItem>();
            item.Init();
            return item;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        [Test]
        public void HardPlant_FlickersTheLamp_SoftDoesNot()
        {
            var props = MakeProps(out _, out var lamp);
            Color lit = Emission(lamp);
            Color litBase = Base(lamp);
            Assert.IsFalse(Dark(lit), "the lamp is lit");
            Assert.IsFalse(Dim(litBase), "the lamp's colour is lit");

            props.OnPlanted(Plant(Foot.Left, StepKind.Heavy, 1f));
            for (int i = 0; i < 3; i++)
            {
                props.Tick(Dt);
                Assert.IsTrue(Dark(Emission(lamp)), $"off on frame {i}");
                Assert.IsTrue(Dim(Base(lamp)), $"looks off on frame {i}");
            }
            props.Tick(Dt);
            Assert.AreEqual(lit, Emission(lamp), "back on");
            Assert.AreEqual(litBase, Base(lamp), "looks lit again");

            props.OnPlanted(Plant(Foot.Right, StepKind.Square, 0.35f));
            Assert.IsFalse(Dark(Emission(lamp)), "a soft plant leaves it on");
            for (int i = 0; i < 5; i++)
            {
                props.Tick(Dt);
                Assert.IsFalse(Dark(Emission(lamp)), $"still on, frame {i}");
            }

            // A fast-walk step lands at full strength but is not a hard landing: no strobe at 1.8 Hz.
            props.OnPlanted(Plant(Foot.Left, StepKind.Walk, 1f));
            Assert.IsFalse(Dark(Emission(lamp)), "a full-strength walking step leaves it on");
        }

        [Test]
        public void Plant_HopsOnlyLooseItems()
        {
            var loose = MakeItem("LooseBox");
            Set(loose, "_loose", true);
            var looseBody = loose.GetComponent<Rigidbody>();
            looseBody.isKinematic = false;

            var thrown = MakeItem("ThrownBox");   // dynamic but not loose: discarded, falling out of the mech
            thrown.Discard(Vector3.zero);
            var thrownBody = thrown.GetComponent<Rigidbody>();

            var home = MakeItem("HomeBox");       // at home: kinematic, not loose
            var homeBody = home.GetComponent<Rigidbody>();

            var props = MakeProps(out _, out _, loose, thrown, home);
            props.OnPlanted(Plant(Foot.Left, StepKind.Walk, 1f));

            Assert.AreEqual(0.4f, looseBody.linearVelocity.y, 1e-4f, "the loose box hops");
            Assert.AreEqual(0f, thrownBody.linearVelocity.y, 1e-5f, "a discarded box does not");
            Assert.IsTrue(homeBody.isKinematic, "the box at home stays put");
            Assert.AreEqual(Vector3.zero, home.transform.localPosition);
        }

        [Test]
        public void Plant_KicksTheChain_TowardTheFoot()
        {
            var right = MakeProps(out var chainR, out _);
            right.OnPlanted(Plant(Foot.Right, StepKind.Walk, 1f));
            for (int i = 0; i < 9; i++) right.Tick(Dt);
            Assert.Greater(Mathf.DeltaAngle(0f, chainR.localEulerAngles.z), 0.5f, "a right plant swings it positive");

            var left = MakeProps(out var chainL, out _);
            left.OnPlanted(Plant(Foot.Left, StepKind.Walk, 1f));
            for (int i = 0; i < 9; i++) left.Tick(Dt);
            Assert.Less(Mathf.DeltaAngle(0f, chainL.localEulerAngles.z), -0.5f, "a left plant swings it negative");
        }
    }
}
