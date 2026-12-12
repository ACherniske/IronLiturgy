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

        // Cockpit move plan Task 2, design 10a: the roof chute holds the spare cans stacked. Cans at home always
        // fill the lowest slots (Slot_0 is the mouth); a can taken out or seated is re-homed to the top.
        AmmoRack Stacked(out Transform[] slots, out AmmoBox[] boxes)
        {
            var rackGo = Make("Chute");
            slots = new[] { Make("S0", rackGo.transform).transform, Make("S1", rackGo.transform).transform, Make("S2", rackGo.transform).transform };
            boxes = new[] { Box("P", slots[0]), Box("Q", slots[1]), Box("R", slots[2]), Box("Spare", rackGo.transform) };
            var rack = rackGo.AddComponent<AmmoRack>();
            typeof(AmmoRack).GetField("boxes", F).SetValue(rack, boxes);
            typeof(AmmoRack).GetField("slots", F).SetValue(rack, slots);
            typeof(AmmoRack).GetField("stacked", F).SetValue(rack, true);
            rack.Init();
            return rack;
        }

        [Test]
        public void Stacked_TakingTheMouthCan_DropsTheRestDown()
        {
            var rack = Stacked(out var s, out var b);
            b[0].transform.SetParent(null, true);              // taken out of the mouth (held, or seated in the feed)
            rack.Settle();
            Assert.AreSame(s[0], b[1].Item.Home, "the next can drops to the mouth");
            Assert.AreSame(s[0], b[1].transform.parent, "and is there");
            Assert.AreSame(s[1], b[2].Item.Home);
            Assert.AreSame(s[1], b[2].transform.parent);
            Assert.AreSame(s[2], b[0].Item.Home, "the taken can's home is the top");
        }

        [Test]
        public void Stacked_ATakenCan_GoesHomeToTheTop()
        {
            var rack = Stacked(out var s, out var b);
            b[0].transform.SetParent(null, true);
            rack.Settle();
            b[0].Item.GoHome();                                  // dropped and tidied away
            rack.Settle();
            Assert.AreSame(s[2], b[0].transform.parent, "back in at the top");
            Assert.AreSame(s[0], b[1].transform.parent, "the mouth can stays");
        }

        [Test]
        public void Stacked_Deliver_FillsTheTop()
        {
            var rack = Stacked(out var s, out var b);
            b[0].transform.SetParent(null, true);
            rack.Settle();
            b[0].Item.Discard(Vector3.zero, 0.1f);                // the empty kicked out
            b[0].Item.Tick(0.2f);
            rack.Settle();
            Assert.IsTrue(rack.Deliver(), "a slot is free and the spare is in reserve");
            rack.Settle();
            Assert.AreSame(s[0], b[1].transform.parent);
            Assert.AreSame(s[1], b[2].transform.parent);
            var top = System.Array.Find(b, x => x.Item.Home == s[2] && !x.Item.IsDiscarded);
            Assert.IsNotNull(top, "a can calls the top home");
            Assert.AreSame(s[2], top.transform.parent, "the delivered can lands on top");
        }
    }
}
