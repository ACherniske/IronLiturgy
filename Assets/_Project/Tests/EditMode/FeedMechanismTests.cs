using System.Collections.Generic;
using System.Reflection;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The chain-fed reload glue without sockets or Play: a FeedMechanism, an AmmoRack (one slot, two
    /// boxes) and a ChainView built from new GameObjects, driven through the handlers the XRI events
    /// call. Only an empty box is kicked out through the chute; a reload is timed from the kick-out to
    /// the prime; the mounted box's rounds follow the feed.
    /// </summary>
    public class FeedMechanismTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        readonly List<GameObject> _made = new List<GameObject>();
        FeedMechanism _feed;
        AmmoRack _rack;
        AmmoBox _a, _b;
        int _kicked, _mounted;
        readonly List<float> _reloads = new List<float>();

        GameObject Make(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            _made.Add(go);
            return go;
        }

        static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, F).SetValue(target, value);

        AmmoBox Box(string name, Transform parent)
        {
            var go = Make(name, parent);
            go.AddComponent<Rigidbody>().isKinematic = true;
            go.AddComponent<BoxCollider>();
            return go.AddComponent<AmmoBox>();   // brings LooseItem and its grab interactable
        }

        [SetUp]
        public void SetUp()
        {
            var cockpit = Make("Cockpit");
            var rackGo = Make("Rack", cockpit.transform);
            var slot = Make("Slot_0", rackGo.transform).transform;
            _a = Box("BoxA", slot);
            _b = Box("BoxB", rackGo.transform);
            _rack = rackGo.AddComponent<AmmoRack>();
            SetField(_rack, "boxes", new[] { _a, _b });
            SetField(_rack, "slots", new[] { slot });
            _rack.Init();

            var mechGo = Make("Feed", cockpit.transform);
            var chainGo = Make("Chain", mechGo.transform);
            var chain = chainGo.AddComponent<ChainView>();
            var chute = Make("ChuteExit", mechGo.transform).transform;
            _feed = mechGo.AddComponent<FeedMechanism>();
            SetField(_feed, "chain", chain);
            SetField(_feed, "chuteExit", chute);
            _feed.Init();
            _kicked = 0;
            _mounted = 0;
            _reloads.Clear();
            _feed.BoxKicked += () => _kicked++;
            _feed.BoxMounted += () => _mounted++;
            _feed.Reloaded += s => _reloads.Add(s);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        // Seat a box, open the lid, lay the chain, shut the lid, prime.
        void Ritual(AmmoBox box)
        {
            _feed.OnBoxSeated(box);
            _feed.OnLidChanged(false);
            _feed.OnChainPulled();
            _feed.OnLidChanged(true);
            _feed.OnPrimed();
            Assert.AreEqual(FeedStatus.Ready, _feed.Feed.Status, "ritual done");
        }

        // A shot: FireControl takes the round, then the cannon tells the feed.
        void Fire()
        {
            Assert.IsTrue(_feed.Feed.TakeRound(), "a round to take");
            _feed.OnFired();
        }

        [Test]
        public void LidOpened_OnAnEmptyBox_DiscardsItThroughTheChute()
        {
            _a.Rounds = 1;
            Ritual(_a);
            Fire();
            Assert.AreEqual(FeedStatus.Empty, _feed.Feed.Status);
            _feed.OnLidChanged(false);
            Assert.AreEqual(1, _kicked, "kicked once");
            Assert.IsNull(_feed.Mounted);
            Assert.IsTrue(_a.Item.IsDiscarded, "out through the chute");
            Assert.IsTrue(_feed.Clock.Running, "the reload clock starts");
            Assert.AreEqual(FeedStatus.NoBox, _feed.Feed.Status);
        }

        [Test]
        public void LidOpened_OnALiveBox_KeepsIt()
        {
            _a.Rounds = 7;
            Ritual(_a);
            _feed.OnLidChanged(false);
            Assert.AreEqual(0, _kicked);
            Assert.AreSame(_a, _feed.Mounted);
            Assert.IsFalse(_a.Item.IsDiscarded);
            Assert.AreEqual(FeedStatus.CloseLid, _feed.Feed.Status);
        }

        [Test]
        public void Prime_RaisesReloaded_OnlyAfterAKickOut()
        {
            _a.Rounds = 1;
            Ritual(_a);
            Assert.AreEqual(0, _reloads.Count, "the session's first chain is not a reload");
            Fire();
            _feed.OnLidChanged(false);
            _feed.Clock.Tick(6f);
            _b.Rounds = 12;
            _feed.OnBoxSeated(_b);
            _feed.OnChainPulled();
            _feed.OnLidChanged(true);
            _feed.OnPrimed();
            Assert.AreEqual(1, _reloads.Count, "one reload");
            Assert.AreEqual(6f, _reloads[0], 0.05f);
            Assert.AreEqual(2, _mounted);
        }

        [Test]
        public void Fired_MirrorsTheBoxRounds()
        {
            _rack.SetCapacity(4);
            _feed.LoadReady(_rack);
            Assert.IsNotNull(_feed.Mounted, "a full box from the rack");
            Assert.AreEqual(FeedStatus.Ready, _feed.Feed.Status);
            Fire();
            Fire();
            Fire();
            Assert.AreEqual(1, _feed.Mounted.Rounds);
        }
    }
}
