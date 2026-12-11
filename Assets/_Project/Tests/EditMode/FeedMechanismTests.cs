using System.Collections.Generic;
using System.Reflection;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The chain-fed reload glue without sockets or Play: a FeedMechanism, an AmmoRack (one slot, two
    /// boxes) and a ChainView built from new GameObjects, driven through the handlers the XRI events
    /// call. A reload is timed from the box leaving to the prime; the mounted box's rounds follow the feed. Weapon
    /// arm Task 5: the tip lever (pulled toward the pilot, 1 -> 0) tips the bed and dumps the mounted box, full or
    /// empty, out through the flap, only with the lid open; opening the lid no longer throws anything out.
    /// </summary>
    public class FeedMechanismTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        readonly List<GameObject> _made = new List<GameObject>();
        FeedMechanism _feed;
        AmmoRack _rack;
        AmmoBox _a, _b;
        int _kicked, _mounted;
        KitLever _lever;
        Transform _bed, _flap, _chute, _socket;
        static readonly Vector3 SocketRest = new Vector3(-0.15f, 0.1f, 0f);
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
            chute.localPosition = new Vector3(0.6f, -0.3f, 0f);   // out through the wall, below the bed
            chute.localRotation = Quaternion.LookRotation(new Vector3(1f, -0.4f, 0f));
            _chute = chute;
            _bed = Make("Bed", mechGo.transform).transform;
            _flap = Make("Flap", mechGo.transform).transform;
            _flap.localPosition = new Vector3(0.3f, -0.1f, 0f);   // between the bed and the exit
            var leverGo = Make("TipLever", mechGo.transform);
            var arm = Make("Arm", leverGo.transform).transform;
            _lever = leverGo.AddComponent<KitLever>();
            SetField(_lever, "bandEdges", new[] { 0f, 0.9f });
            SetField(_lever, "gateEdge", 0.01f);
            SetField(_lever, "gateBack", true);                    // never latches: free forward from the end stop
            SetField(_lever, "springBack", true);
            _lever.Bind(arm, 30f, 1f);                              // rests forward; pulled toward the pilot to 0
            _feed = mechGo.AddComponent<FeedMechanism>();
            SetField(_feed, "chain", chain);
            SetField(_feed, "chuteExit", chute);
            SetField(_feed, "tipLever", _lever);
            SetField(_feed, "bed", _bed);
            SetField(_feed, "flap", _flap);
            _socket = Make("BoxMount", mechGo.transform).transform;   // on the bed, inboard of its hinge
            _socket.localPosition = SocketRest;
            SetField(_feed, "mount", _socket.gameObject.AddComponent<XRSocketInteractor>());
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

        void Pull(float pull) => _lever.Drive(1f - pull, false);

        float Tip => (float)typeof(FeedMechanism).GetField("tipAngle", F).GetValue(_feed);

        float BedAngle => Quaternion.Angle(_bed.localRotation, Quaternion.identity);

        float FlapAngle => Quaternion.Angle(_flap.localRotation, Quaternion.identity);

        // Frames of dt for the lever and the feed, as Update would.
        void Run(float seconds, float dt = 0.02f)
        {
            int n = Mathf.RoundToInt(seconds / dt);
            for (int i = 0; i < n; i++)
            {
                _lever.Tick(dt);
                _feed.Tick(dt);
            }
        }

        // An empty box mounted, the lid open, the box on the bed.
        void EmptyAndOpen()
        {
            _a.Rounds = 1;
            Ritual(_a);
            Fire();
            _feed.OnLidChanged(false);
            _a.transform.position = _bed.position + Vector3.up * 0.1f;
        }

        // Pulled through, the box out and the flap shut, the lever let go and home: 1.5 s on the clock.
        void DumpWithLever()
        {
            Pull(1f);
            Run(0.5f);
            _lever.EndDrive();
            Run(1f);
        }

        // A shot: FireControl takes the round, then the cannon tells the feed.
        void Fire()
        {
            Assert.IsTrue(_feed.Feed.TakeRound(), "a round to take");
            _feed.OnFired();
        }

        [Test]
        public void OpeningTheLid_NoLongerEjects()
        {
            _a.Rounds = 1;
            Ritual(_a);
            Fire();
            Assert.AreEqual(FeedStatus.Empty, _feed.Feed.Status);
            _feed.OnLidChanged(false);
            Assert.AreEqual(0, _kicked, "nothing thrown out");
            Assert.AreSame(_a, _feed.Mounted);
            Assert.IsFalse(_a.Item.IsDiscarded);
            Assert.IsFalse(_feed.Clock.Running, "no reload yet");
            Assert.AreEqual(FeedStatus.DumpBox, _feed.Feed.Status);
        }

        [Test]
        public void Lever_LidOpen_DumpsTheBoxThroughTheFlap()
        {
            EmptyAndOpen();
            Pull(1f);
            _feed.Tick(0.02f);
            Assert.IsTrue(_feed.Dumping, "past the tip point");
            Assert.IsNull(_feed.Mounted);
            Assert.AreEqual(FeedStatus.NoBox, _feed.Feed.Status);
            Assert.AreEqual(Tip, BedAngle, 0.5f, "the bed tipped");
            Assert.IsTrue(_feed.Clock.Running, "the reload clock starts");
            Vector3 across = (_chute.position - _bed.position).normalized;
            Assert.Less(Vector3.Dot(_a.transform.position - _flap.position, across), 0f, "the box starts inboard of the flap");
            bool crossed = false;
            float widest = 0f;
            for (int i = 0; i < 21; i++)
            {
                _feed.Tick(0.02f);
                widest = Mathf.Max(widest, FlapAngle);
                if (Vector3.Dot(_a.transform.position - _flap.position, across) > 0f) crossed = true;
            }

            Assert.IsTrue(crossed, "through the flap's plane");
            Assert.Greater(widest, 40f, "the flap pushed open");
            Assert.IsTrue(_a.Item.IsDiscarded, "out");
            Assert.Less(Vector3.Distance(_a.transform.position, _chute.position), 0.01f, "let go at the chute exit");
            Assert.AreEqual(1, _kicked);
            Assert.IsFalse(_feed.Dumping);
            Run(0.3f);
            Assert.Less(FlapAngle, 1f, "the flap shut behind it");
        }

        [Test]
        public void Lever_LidShut_NothingLeaves()
        {
            _a.Rounds = 1;
            Ritual(_a);
            Fire();
            _a.transform.position = _bed.position + Vector3.up * 0.1f;
            Pull(1f);
            Run(0.6f);
            Assert.IsFalse(_feed.Dumping);
            Assert.AreSame(_a, _feed.Mounted);
            Assert.IsFalse(_a.Item.IsDiscarded);
            Assert.AreEqual(0, _kicked);
            Assert.AreEqual(3f, BedAngle, 0.05f, "the bed stops at 3 degrees");
            Assert.Less(FlapAngle, 0.5f, "at the stop the box doesn't reach the flap");
        }

        [Test]
        public void BoxTakenOut_MidLean_FlapSwingsShut()
        {
            EmptyAndOpen();
            Pull(0.7f);                                              // short of the tip point: the box leans, the flap pushed
            Run(0.3f);
            Assert.IsFalse(_feed.Dumping);
            Assert.Greater(FlapAngle, 20f, "the leaning box pushes the flap");
            _feed.OnBoxLost(_a);                                    // pulled out by hand
            Run(0.4f);
            Assert.Less(FlapAngle, 0.5f, "nothing holds it: sprung shut");
        }

        [Test]
        public void Socket_TurnsWithTheBed_AboutItsHinge()
        {
            // The socket is the bed's sibling (cockpit paths keep it under Feed); a seated box leans with the bed.
            Pull(1f);
            Run(0.5f);                                               // lid shut: to the stop
            Assert.AreEqual(3f, Quaternion.Angle(_socket.localRotation, Quaternion.identity), 0.05f);
            Vector3 want = Quaternion.AngleAxis(3f, Vector3.back) * SocketRest;
            Assert.Less((_socket.localPosition - want).magnitude, 1e-4f, "about the bed's hinge");
            _lever.EndDrive();
            Run(1f);
            Assert.Less((_socket.localPosition - SocketRest).magnitude, 1e-4f, "home with the bed");
            Assert.Less(Quaternion.Angle(_socket.localRotation, Quaternion.identity), 0.01f);
        }

        [Test]
        public void Lever_NoBox_NoError_Returns()
        {
            _feed.OnLidChanged(false);
            Pull(1f);
            Assert.DoesNotThrow(() => Run(0.5f));
            Assert.IsFalse(_feed.Dumping, "nothing to dump");
            Assert.AreEqual(0, _kicked);
            Assert.AreEqual(Tip, BedAngle, 0.5f, "lid open, nothing holds the bed: it tips empty");
            _lever.EndDrive();
            Run(1f);
            Assert.AreEqual(1f, _lever.Normalized, 1e-3f, "the lever springs back");
            Assert.Less(BedAngle, 0.01f, "and the bed with it");
        }

        [Test]
        public void Lever_LetGoMidSlide_BoxStillLeaves()
        {
            EmptyAndOpen();
            Pull(1f);
            Run(0.1f);
            Assert.IsTrue(_feed.Dumping);
            _lever.EndDrive();
            Run(0.1f);
            Assert.IsTrue(_feed.Dumping, "the slide goes on");
            Assert.GreaterOrEqual(BedAngle, Tip * 0.8f - 0.5f, "the bed waits for it");
            Run(0.3f);
            Assert.IsTrue(_a.Item.IsDiscarded, "the box still leaves");
            Assert.Less(Vector3.Distance(_a.transform.position, _chute.position), 0.01f);
            Run(1.5f);
            Assert.AreEqual(1f, _lever.Normalized, 1e-3f, "the lever home");
            Assert.Less(BedAngle, 0.01f, "the bed home");
            Assert.Less(FlapAngle, 1f, "the flap shut");
        }

        [Test]
        public void Dump_WhileWalking_CarriesTheMechsVelocity()
        {
            var mover = Make("Mover").AddComponent<MechMover>();
            mover.Init();
            for (int i = 0; i < 200; i++) mover.Motion.Tick(3f, 0.05f);
            float speed = mover.Motion.Speed;
            Assert.Greater(speed, 0.5f, "walking");
            SetField(_feed, "mover", mover);
            EmptyAndOpen();
            Pull(1f);
            Run(0.5f);
            Assert.IsTrue(_a.Item.IsDiscarded);
            Vector3 expected = _chute.forward * 2f + mover.transform.forward * speed;
            Assert.Less((_a.GetComponent<Rigidbody>().linearVelocity - expected).magnitude, 1e-3f, "the kick plus the mech's speed");
            Run(0.3f);
            Assert.Less(FlapAngle, 1f, "the flap doesn't stay open");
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
        public void Prime_RaisesReloaded_OnlyAfterADump()
        {
            _a.Rounds = 1;
            Ritual(_a);
            Assert.AreEqual(0, _reloads.Count, "the session's first chain is not a reload");
            Fire();
            _feed.OnLidChanged(false);
            DumpWithLever();                              // 1.5 s
            _feed.Clock.Tick(4.5f);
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
            _feed.OnLidChanged(false);
            DumpWithLever();                              // the box dumped: the clock runs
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

        [Test]
        public void DumpedFull_TheCansMouthRoundShowsAgain()
        {
            // Phase review: a dumped full box went home to the rack with its mouth round still hidden.
            var mouth = Make("MouthRound", _a.transform);
            typeof(AmmoBox).GetField("mouthRound", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(_a, mouth);
            _a.Rounds = 12;
            Ritual(_a);
            _feed.OnLidChanged(false);
            DumpWithLever();
            Assert.AreEqual(1, _kicked);
            Assert.IsTrue(mouth.activeSelf, "out of the feed: its own round shows");
        }

        [Test]
        public void Lever_PulledThroughTwice_FollowsTheHandEachTime()
        {
            // Phase review: let go from the end stop, the sprung lever's gate rule still thought it sat behind the gate,
            // and the next grab snapped it to a full pull (dumping whatever box was seated). Checked on the gate that
            // showed it (forward gate, gateBack off): KitLever tells the rule it is home whatever the gate.
            SetField(_lever, "gateBack", false);
            _lever.Bind(_lever.transform.Find("Arm"), 30f, 1f);
            Pull(1f);
            Run(0.3f);
            _lever.EndDrive();
            Run(1f);
            Assert.AreEqual(1f, _lever.Normalized, 1e-3f, "home");
            Pull(0.1f);
            Assert.AreEqual(0.9f, _lever.Normalized, 1e-3f, "the second pull follows the hand");
        }

        [Test]
        public void LeverHeldThrough_TheNextBoxStays_UntilPulledAgain()
        {
            // Phase review: a lever still held past the tip point dumped the next box seated, too.
            EmptyAndOpen();
            Pull(1f);
            Run(1f);                                                 // the first box out; the lever still held
            Assert.AreEqual(1, _kicked);
            _b.Rounds = 20;
            _feed.OnBoxSeated(_b);
            Assert.AreSame(_b, _feed.Mounted);
            Run(0.5f);
            Assert.AreSame(_b, _feed.Mounted, "held through: not dumped");
            Assert.AreEqual(1, _kicked);
            Pull(0.5f);                                              // eased back short of the tip point
            Run(0.1f);
            Pull(1f);                                                // and pulled through again
            Run(1f);
            Assert.AreEqual(2, _kicked, "a fresh pull dumps it");
        }

        [Test]
        public void FlapShutSecondsZero_FlapStillShuts()
        {
            SetField(_feed, "flapShutSeconds", 0f);
            EmptyAndOpen();
            DumpWithLever();
            Assert.Less(FlapAngle, 0.5f);
        }
    }
}
