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

        // Phase review fixes (2026-11-28).

        [Test]
        public void Reset_WithTheReserveBoxMounted_LeavesItInReserve()
        {
            _a.Item.Discard(Vector3.zero, 10f);          // A kicked out, still fading
            Assert.IsTrue(_rack.Deliver(), "the reserve box B comes in");
            _feed.OnBoxSeated(_b);
            Assert.AreSame(_b, _feed.Mounted);
            _rack.SetCapacity(4);                         // trial reset: B is the rack's reserve again
            _feed.LoadReady(_rack);
            Assert.IsTrue(_b.Item.IsGone, "B stays in reserve");
            Assert.IsFalse(_b.gameObject.activeSelf);
            Assert.AreSame(_a, _feed.Mounted, "A, home and full, is loaded");
            Assert.AreEqual(FeedStatus.Ready, _feed.Feed.Status);
            Assert.AreEqual(4, _feed.Feed.Rounds);
        }

        [Test]
        public void LoadReady_CancelsARunningReloadClock()
        {
            _a.Rounds = 1;
            Ritual(_a);
            Fire();
            _feed.OnLidChanged(false);                    // kick-out: the clock runs
            Assert.IsTrue(_feed.Clock.Running);
            Assert.IsTrue(_rack.Deliver());
            _feed.LoadReady(_rack);
            Assert.IsFalse(_feed.Clock.Running, "a reset is not a reload");
            Assert.AreEqual(0, _feed.Clock.Count);
        }

        [Test]
        public void ClearFeed_SendsASpentBoxToReserve()
        {
            _rack.SetCapacity(4);
            _feed.LoadReady(_rack);
            for (int i = 0; i < 4; i++) Fire();
            _feed.ClearFeed();
            Assert.IsTrue(_a.Item.IsGone, "an empty box is not put back in the rack");
            Assert.AreEqual(1, _rack.Missing, "its slot is free for a resupply");
        }

        [Test]
        public void TakeFull_SkipsAPartUsedBox()
        {
            _a.Rounds = 5;
            Assert.IsNull(_rack.TakeFull(), "5 of 12 is not full");
        }

        [Test]
        public void Mount_TakesOnlyAFullBox_WhenEmpty()
        {
            Assert.IsTrue(_feed.CanMount(_a));
            _b.Rounds = 0;
            Assert.IsFalse(_feed.CanMount(_b), "an empty box");
            _feed.OnBoxSeated(_a);
            _b.Rounds = 12;
            Assert.IsFalse(_feed.CanMount(_b), "the mount is full");
            Assert.IsTrue(_feed.CanMount(_a), "the box already in it stays");
        }

        [Test]
        public void LostFromTheMount_ClearsTheFeed_AndUnlocksTheBox()
        {
            Ritual(_a);
            Assert.IsFalse(_a.Item.HandsCanGrab, "locked in the mount");
            _feed.OnBoxLost(_a);
            Assert.IsNull(_feed.Mounted);
            Assert.AreEqual(FeedStatus.NoBox, _feed.Feed.Status);
            Assert.IsTrue(_a.Item.HandsCanGrab, "hands can take it again");
        }

        [Test]
        public void OutsideCancel_MakesTheBoxLoose()
        {
            // XRI cancels a hold when a controller loses tracking; the box must not hang where it was.
            var handler = typeof(LooseItem).GetMethod("OnSelectExited", F);
            var args = System.Activator.CreateInstance(handler.GetParameters()[0].ParameterType);
            args.GetType().GetProperty("isCanceled").SetValue(args, true);
            handler.Invoke(_a.Item, new[] { args });
            Assert.IsTrue(_a.Item.IsLoose, "loose, so the tidy rule brings it home");
        }

        [Test]
        public void ItsOwnSwitchOff_IsNotADrop()
        {
            // Leaving Play (or hiding the box) switches the box off; its interactable then cancels the
            // hold. That is not a drop: re-parenting a deactivating object is an error in Unity.
            var handler = typeof(LooseItem).GetMethod("OnSelectExited", F);
            var args = System.Activator.CreateInstance(handler.GetParameters()[0].ParameterType);
            args.GetType().GetProperty("isCanceled").SetValue(args, true);
            _a.gameObject.SetActive(false);
            handler.Invoke(_a.Item, new[] { args });
            Assert.IsFalse(_a.Item.IsLoose);
        }

        [Test]
        public void CockpitSwitchingOff_IsNotADrop()
        {
            // Leaving Play switches the cockpit off; the box mount cancels its hold while the box
            // itself is still active. Re-parenting into a deactivating cockpit is an error in Unity.
            var other = Make("OtherCockpit");
            var volume = other.AddComponent<CockpitVolume>();
            other.SetActive(false);
            typeof(LooseItem).GetField("cockpit", F).SetValue(_a.Item, volume);
            var handler = typeof(LooseItem).GetMethod("OnSelectExited", F);
            var args = System.Activator.CreateInstance(handler.GetParameters()[0].ParameterType);
            args.GetType().GetProperty("isCanceled").SetValue(args, true);
            handler.Invoke(_a.Item, new[] { args });
            Assert.IsFalse(_a.Item.IsLoose);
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

        // Cockpit move plan Task 2 (owner headset check, 2026-12-09): the can's own mouth round and the chain's
        // tail round sat in one place once seated, and fought. The chain carries it while the can feeds.
        [Test]
        public void Seated_TheCansMouthRoundHides_TheChainCarriesIt()
        {
            var mouth = Make("MouthRound", _a.transform);
            typeof(AmmoBox).GetField("mouthRound", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(_a, mouth);
            _a.Rounds = 12;
            _feed.OnBoxSeated(_a);
            Assert.IsFalse(mouth.activeSelf, "hidden while seated");
            _feed.OnBoxLost(_a);
            Assert.IsTrue(mouth.activeSelf, "taken out full: shown again");
        }
    }
}
