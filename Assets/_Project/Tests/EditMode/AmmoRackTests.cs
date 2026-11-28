using System.Collections.Generic;
using System.Reflection;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The rack's counts with boxes kicked out and still fading: Missing counts only boxes that
    /// can be delivered now, while Full (the pad lamp's green) waits for every slot.
    /// Two slots, three boxes, built from new GameObjects.
    /// </summary>
    public class AmmoRackTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        readonly List<GameObject> _made = new List<GameObject>();
        AmmoRack _rack;
        AmmoBox _a, _b, _c;

        GameObject Make(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            _made.Add(go);
            return go;
        }

        AmmoBox Box(string name, Transform parent)
        {
            var go = Make(name, parent);
            go.AddComponent<Rigidbody>().isKinematic = true;
            go.AddComponent<BoxCollider>();
            return go.AddComponent<AmmoBox>();
        }

        [SetUp]
        public void SetUp()
        {
            var rackGo = Make("Rack");
            var s0 = Make("Slot_0", rackGo.transform).transform;
            var s1 = Make("Slot_1", rackGo.transform).transform;
            _a = Box("A", s0);
            _b = Box("B", s1);
            _c = Box("C", rackGo.transform);
            _rack = rackGo.AddComponent<AmmoRack>();
            typeof(AmmoRack).GetField("boxes", F).SetValue(_rack, new[] { _a, _b, _c });
            typeof(AmmoRack).GetField("slots", F).SetValue(_rack, new[] { s0, s1 });
            _rack.Init();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        [Test]
        public void Starts_Full_WithOneInReserve()
        {
            Assert.AreEqual(0, _rack.Missing);
            Assert.IsTrue(_rack.Full);
            Assert.IsTrue(_c.Item.IsGone);
        }

        [Test]
        public void Full_OnlyWhenNoSlotIsFree_EvenWhileBoxesFade()
        {
            _a.Item.Discard(Vector3.zero, 10f);
            _b.Item.Discard(Vector3.zero, 10f);
            Assert.AreEqual(1, _rack.Missing, "only the reserve box can come now");
            Assert.IsTrue(_rack.Deliver());
            Assert.AreEqual(0, _rack.Missing, "the other two are still fading");
            Assert.IsFalse(_rack.Full, "a slot is still empty: the pad lamp stays amber");
            _a.Item.Tick(10.1f);
            Assert.AreEqual(1, _rack.Missing, "faded: deliverable");
            Assert.IsTrue(_rack.Deliver());
            Assert.IsTrue(_rack.Full);
            Assert.AreEqual(12, _a.Rounds, "delivered full");
        }

        [Test]
        public void Deliver_NothingMissing_IsRefused()
        {
            Assert.IsFalse(_rack.Deliver());
        }
    }
}
