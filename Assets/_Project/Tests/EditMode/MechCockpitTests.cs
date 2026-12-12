using System.Linq;
using IronLiturgy.Mech;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The new cockpit nested in the mech (cockpit move plan, Task 7): the fitting saved as Cockpit_New.prefab (without its
    /// Outside scenery or its own PilotSeat) sits at Mech/Body/Hips/Torso/Cockpit's origin, which is the mech's own, so
    /// the fitting's mech-space layout lands where it was built. Under Cockpit only PilotEyePoint (with the mech's XR rig)
    /// and the new cockpit are left; every old part is gone.
    /// </summary>
    public class MechCockpitTests
    {
        const string MechPath = "Assets/_Project/Prefabs/Mech.prefab";
        const string NewPath = "Assets/_Project/Prefabs/Cockpit/Cockpit_New.prefab";
        const string CockpitPath = "Body/Hips/Torso/Cockpit";

        GameObject _root;
        Transform _cockpit;

        [SetUp]
        public void SetUp()
        {
            _root = PrefabUtility.LoadPrefabContents(MechPath);
            _cockpit = _root.transform.Find(CockpitPath);
            Assert.IsNotNull(_cockpit, "the mech's Cockpit");
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) PrefabUtility.UnloadPrefabContents(_root);
        }

        [Test]
        public void Mech_HasTheNewCockpit_AtTheOrigin()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(NewPath);
            Assert.IsNotNull(asset, "the fitting saved as " + NewPath);
            Transform nest = _cockpit.Find("Cockpit_New");
            Assert.IsNotNull(nest, "Cockpit_New under Cockpit");
            Assert.IsTrue(PrefabUtility.IsAnyPrefabInstanceRoot(nest.gameObject), "an instance of the prefab, so a fitting change carries over");
            Assert.AreEqual(NewPath, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(nest.gameObject), "of Cockpit_New");
            Assert.AreEqual(Vector3.zero, nest.localPosition, "at the origin");
            Assert.AreEqual(Quaternion.identity, nest.localRotation, "unturned");
            Assert.AreEqual(Vector3.one, nest.localScale, "unscaled");
            Assert.Less(_root.transform.InverseTransformPoint(nest.position).magnitude, 1e-5f, "the Cockpit's origin is the mech's");
            Assert.IsNotNull(nest.GetComponent<CockpitStartup>(), "the start-up came with it");
            Assert.IsNotNull(nest.Find("Panels/Panel_Power/MASTER_KEY")?.GetComponent<KeySwitch>(), "the panels came with it");
            Assert.IsNotNull(nest.Find("PilotChair")?.GetComponent<ChairFold>(), "the chair came with it");
        }

        [Test]
        public void Mech_OldPartsGone()
        {
            string[] old =
            {
                "Throttle", "AimStick", "MoveStick", "PurgePull", "MasterArm", "CellSlot", "CellBracket", "StartupPanel",
                "SwingScreen", "Cabin", "ShellColliders", "AmmoRack", "Feed", "Hud", "AimGlass", "AimPanel", "Shutter",
            };
            var left = old.Where(n => _cockpit.Find(n) != null).ToArray();
            Assert.IsEmpty(left, "old parts under Cockpit");
            var children = _cockpit.Cast<Transform>().Select(t => t.name).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(new[] { "Cockpit_New", "PilotEyePoint" }, children, "only the eye point and the new cockpit");
        }

        [Test]
        public void Mech_EyePointAndRigKept()
        {
            Transform eye = _cockpit.Find("PilotEyePoint");
            Assert.IsNotNull(eye, "PilotEyePoint kept");
            Assert.Less(Vector3.Distance(new Vector3(0f, 3.20f, -0.25f), eye.localPosition), 1e-4f, "where the fitting's EyePoint is");
            Assert.IsNotNull(eye.GetComponentInChildren<XROrigin>(true), "the mech's XR rig under it");
            Assert.IsNull(_cockpit.GetComponent<CockpitVolume>(), "the old cockpit's volume gone (Task 9: Cockpit_New's CabinVolume is the cabin)");
            var seat = _root.GetComponent<PilotSeat>();
            Assert.IsNotNull(seat, "the mech's PilotSeat");
            Assert.AreSame(eye, new SerializedObject(seat).FindProperty("eyePoint").objectReferenceValue, "seats the pilot at PilotEyePoint");
        }

        [Test]
        public void Mech_CockpitCollidersOnMechParts()
        {
            // The mech's body, gaze and range rays skip MechParts; a solid cockpit collider on Default would block them.
            int parts = LayerMask.NameToLayer("MechParts"), loose = LayerMask.NameToLayer("CockpitLoose");
            Assert.GreaterOrEqual(parts, 0, "a MechParts layer");
            Transform nest = _cockpit.Find("Cockpit_New");
            Assert.IsNotNull(nest, "Cockpit_New under Cockpit");
            var wrong = nest.GetComponentsInChildren<Collider>(true)
                .Where(c => !c.isTrigger && c.gameObject.layer != parts && c.gameObject.layer != loose)
                .Select(c => c.name + " on " + LayerMask.LayerToName(c.gameObject.layer)).ToArray();
            Assert.IsEmpty(wrong, "solid colliders off MechParts / CockpitLoose");
        }

        // ---- Task 8: the mech wired to the new controls ------------------------------------------------------------

        const float Dt = 1f / 72f;
        Transform Nest => _cockpit.Find("Cockpit_New");

        T In<T>(string path) where T : Component
        {
            Transform t = Nest.Find(path);
            Assert.IsNotNull(t, "no Cockpit_New/" + path);
            T c = t.GetComponent<T>();
            Assert.IsNotNull(c, path + " has no " + typeof(T).Name);
            return c;
        }

        static Object Ref(Object owner, string field)
        {
            SerializedProperty p = new SerializedObject(owner).FindProperty(field);
            Assert.IsNotNull(p, owner.GetType().Name + " has no field " + field);
            return p.objectReferenceValue;
        }

        AimStick StickL => In<AimStick>("PilotChair/Model/Plate_L/Pad_L/StickL");
        AimStick StickR => In<AimStick>("PilotChair/Model/Plate_R/Pad_R/StickR");

        [Test]
        public void Wire_Sticks()
        {
            var mover = _root.GetComponent<MechMover>();
            var aim = _root.GetComponent<AimController>();
            var seat = _root.GetComponent<PilotSeat>();
            Assert.AreSame(StickL, Ref(mover, "moveStick"), "the left stick moves the mech");
            Assert.AreSame(StickR, Ref(aim, "stick"), "the right stick aims");
            Assert.AreSame(StickL, Ref(seat, "moveStick"), "the seat knows the left stick");
            Assert.AreSame(StickR, Ref(seat, "aimStick"), "and the right");
            Assert.AreSame(StickR, Ref(In<CockpitHud>("Views/Projection/Hud"), "aimStick"), "the HUD reads the aim stick");
        }

        [Test]
        public void Wire_Gear_FromTheChairThrottle()
        {
            var mover = _root.GetComponent<MechMover>();
            var lever = In<KitLever>("PilotChair/GearLever");
            Assert.AreSame(lever, Ref(mover, "gearLever"), "the chair throttle is the gear lever");
            Assert.AreSame(mover, Ref(In<GearScheme>("PilotChair/GearLever"), "mover"), "its R gate follows the mover's scheme");
            for (float n = 0f; n <= 1f && lever.Band != 2; n += 0.01f)
            {
                lever.Drive(n, true);
                lever.Tick(Dt);
            }

            Assert.AreEqual(2, lever.Band, "the lever in its third band");
            Assert.AreEqual(IronLiturgy.Core.ThrottleStep.Walk, mover.Gear, "Band 2: Walk");
            lever.EndDrive();
        }

        [Test]
        public void Fire_FollowsMasterArm_HudShowsSafe()
        {
            var arm = In<GuardedToggle>("Panels/Panel_Armament/MASTER_ARM");
            var cannon = _root.GetComponentInChildren<Cannon>(true);
            var hud = In<AimHud>("Views/Projection/AimPanel");
            Assert.AreSame(arm, Ref(cannon, "armSwitch"), "MASTER ARM arms the cannon");
            Assert.AreSame(arm, Ref(hud, "armSwitch"), "and the HUD's ARM text");
            Assert.IsNotNull(Ref(hud, "armText"), "the HUD has its SAFE / ARMED text");
            arm.Init();
            arm.Cover.Set(false);
            Assert.IsFalse(cannon.Armed || hud.Armed, "cover shut: safe");
            arm.Cover.Set(true);
            arm.Toggle.Set(true);
            Assert.IsTrue(cannon.Armed, "cover up, switch on: the cannon armed");
            Assert.IsTrue(hud.Armed, "the HUD says ARMED");
            arm.Cover.Set(false);
            Assert.IsFalse(cannon.Armed || hud.Armed, "the cover shut drops the switch: SAFE");
        }

        [Test]
        public void Wire_Purge_FromTheChain()
        {
            var chain = In<PullHandle>("Panels/Panel_Slot/PURGE");
            var purge = chain.GetComponent<CoolantPurge>();
            Assert.IsNotNull(purge, "the PURGE chain carries the coolant purge");
            Assert.AreSame(chain, Ref(purge, "handle"), "driven by the chain's pull");
            Assert.AreSame(_root.GetComponent<MechMover>(), Ref(purge, "mover"), "it purges the mech's heat");
            Assert.AreSame(_root.GetComponent<MechHaptics>(), Ref(purge, "haptics"), "with a kick in the hand");
        }

        [Test]
        public void Wire_Power_FromTheStartup()
        {
            var power = _root.GetComponent<MechPower>();
            var startup = Nest.GetComponent<CockpitStartup>();
            Assert.AreSame(startup, Ref(power, "startup"), "the mech's power is the cockpit's start-up");
            int on = 0, off = 0;
            power.PoweredOn += () => on++;
            power.PoweredOff += () => off++;
            Assert.IsFalse(power.Powered, "cold");

            var gait = _root.GetComponent<MechGait>();
            Transform hips = (Transform)Ref(gait, "hips");
            gait.Init();
            float rest = hips.localPosition.y;
            startup.PowerUp();
            Assert.IsTrue(power.Powered, "powered with the start-up");
            Assert.AreEqual(1, on, "PoweredOn relayed");
            var mover = _root.GetComponent<MechMover>();
            mover.Init();
            mover.Tick(Dt);
            Assert.IsTrue(mover.CanDrive, "the mech can drive");
            for (float t = 0f; t < 2f; t += Dt) gait.Tick(Dt);
            Assert.AreEqual(rest - 0.04f, hips.localPosition.y, 0.003f, "the mech sags 4 cm onto its legs");

            power.ColdStart();
            Assert.IsFalse(power.Powered, "Cold Start runs the start-up's cold start");
            Assert.AreEqual(1, off, "PoweredOff relayed");
            for (float t = 0f; t < 2f; t += Dt) gait.Tick(Dt);
            Assert.AreEqual(rest, hips.localPosition.y, 0.003f, "and stands back up");
        }

        [Test]
        public void Wire_Gear_EveryBandIsItsGear()
        {
            var mover = _root.GetComponent<MechMover>();
            var lever = In<KitLever>("PilotChair/GearLever");
            var seen = new System.Collections.Generic.HashSet<int>();
            for (float n = 0f; n <= 1.001f; n += 0.01f)
            {
                lever.Drive(n, true);
                lever.Tick(Dt);
                seen.Add(lever.Band);
                Assert.AreEqual((IronLiturgy.Core.ThrottleStep)lever.Band, mover.Gear, "band " + lever.Band + " at " + n);
            }

            lever.EndDrive();
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, seen, "R, P, 1 and 2 all reached");
        }

        [Test]
        public void Purge_PullingTheChain_VentsTheHeat()
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var mover = _root.GetComponent<MechMover>();
            mover.Init();
            var chain = In<PullHandle>("Panels/Panel_Slot/PURGE");
            var purge = chain.GetComponent<CoolantPurge>();
            typeof(CoolantPurge).GetMethod("Awake", F).Invoke(purge, null);
            typeof(CoolantPurge).GetMethod("OnEnable", F).Invoke(purge, null);
            Assert.IsTrue(mover.Motion.Heat.TryStartDash(), "a dash heats the drive");
            float hot = mover.Motion.Heat.Heat;
            Assert.Greater(hot, 0f, "hot");
            chain.Drive(1f);
            for (int i = 0; i < 10; i++) chain.Step(Dt);
            chain.EndDrive();
            Assert.Less(mover.Motion.Heat.Heat, hot, "the chain pulled: the heat vented");
            Assert.Greater(mover.Motion.Heat.PurgeCooldownRemaining, 0f, "and the purge recharges");
            typeof(CoolantPurge).GetMethod("OnDisable", F).Invoke(purge, null);
            // Deferred clean-up (owner 2026-12-09): the steam. The export cut the purge's vent (on the torso, out of
            // the cockpit); the mech's wiring hands it back.
            var vent = new SerializedObject(purge).FindProperty("vent").objectReferenceValue as ParticleSystem;
            Assert.IsNotNull(vent, "a good purge vents steam");
            Assert.AreSame(_root.transform.Find("Body/Hips/Torso/PurgeVent"), vent.transform, "the torso's purge vent");
            Assert.IsFalse(vent.main.playOnAwake, "only on a purge");
        }

        [Test]
        public void Restart_StartPowered_ReachesTheStartup_NoSinkNoBoot()
        {
            var power = _root.GetComponent<MechPower>();
            var so = new SerializedObject(power);
            so.FindProperty("startPowered").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            var startup = Nest.GetComponent<CockpitStartup>();
            int on = 0;
            power.PoweredOn += () => on++;
            power.Init();
            Assert.IsTrue(startup.StartPowered, "MechPower's startPowered goes to the start-up");
            var order = (DefaultExecutionOrder)System.Attribute.GetCustomAttribute(typeof(CockpitStartup), typeof(DefaultExecutionOrder));
            Assert.IsNotNull(order, "the start-up starts before the HUD reads the power");
            Assert.Less(order.order, 0, "before the default order");
            typeof(CockpitStartup).GetMethod("Start", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(startup, null);
            Assert.IsTrue(power.Powered, "powered from the first frame");
            Assert.AreEqual(1, on, "PoweredOn once");

            var gait = _root.GetComponent<MechGait>();
            Transform hips = (Transform)Ref(gait, "hips");
            float rest = hips.localPosition.y;
            _root.GetComponent<MechMover>().Init();
            gait.Init();
            gait.Tick(Dt);
            Assert.AreEqual(rest - 0.04f, hips.localPosition.y, 0.001f, "already sagged: no sink on a restart");
        }

        [Test]
        public void Mech_OneCabinVolume_TheNewCockpits()
        {
            var volumes = _root.GetComponentsInChildren<CockpitVolume>(true);
            Assert.AreEqual(1, volumes.Length, "one cabin: the old cockpit's volume gone (Task 9)");
            Assert.AreSame(In<CockpitVolume>("CabinVolume"), volumes[0], "the new cockpit's CabinVolume");
        }

        [Test]
        public void Jolt_CarriesThePilot_TheSticksStayUnderTheHands()
        {
            var gait = _root.GetComponent<MechGait>();
            Transform eye = _cockpit.Find("PilotEyePoint");
            Assert.AreSame(eye, Ref(gait, "pilot"), "the gait carries PilotEyePoint (the rig) with the cockpit");
            Transform stick = In<AimStick>("PilotChair/Model/Plate_L/Pad_L/StickL").transform;
            _root.GetComponent<MechMover>().Init();
            gait.Init();
            gait.Tick(Dt);
            Vector3 eyeRest = eye.localPosition;
            Vector3 inView = eye.InverseTransformPoint(stick.position);
            Vector3 cabinRest = Nest.localPosition;

            gait.Jolt.Kick(IronLiturgy.Core.Foot.Left, 1f);
            gait.Tick(Dt);
            Assert.Greater(Vector3.Distance(cabinRest, Nest.localPosition), 1e-4f, "the cockpit jolts");
            Assert.Greater(Vector3.Distance(eyeRest, eye.localPosition), 1e-4f, "the pilot rides it");
            Assert.Less(Vector3.Distance(inView, eye.InverseTransformPoint(stick.position)), 1e-4f, "the stick stays put under the hand");

            gait.RideJolt = false;
            gait.Jolt.Kick(IronLiturgy.Core.Foot.Right, 1f);
            gait.Tick(Dt);
            Assert.Greater(Vector3.Distance(cabinRest, Nest.localPosition), 1e-4f, "RIDE JOLT off: the cockpit still jolts");
            Assert.Less(Vector3.Distance(eyeRest, eye.localPosition), 1e-5f, "but the pilot stays at rest");
        }

        [Test]
        public void Hud_PitchTape_FitsItsBox()
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            Transform glass = Nest.Find("Views/Projection/AimGlass");
            Bounds B(Transform t) => t.GetComponent<Renderer>().bounds;
            Assert.IsNull(glass.Find("PitchScale"), "the long true-scale line gone (owner ruling 2026-12-11)");
            Bounds speed = B(Nest.Find("Views/Projection/Hud/SpeedBox_L"));
            Bounds left = B(glass.Find("PitchBox_L"));
            Assert.AreEqual(2f * speed.size.y, left.size.y, 0.04f * speed.size.y, "the tape's box twice as tall as SPEED's (owner, headset 2026-12-11: bigger)");
            Assert.AreEqual(speed.center.y, left.center.y, 0.02f * speed.size.y, "and level with it");
            Bounds tape = B(glass.Find("PitchBox_T"));
            foreach (var side in new[] { "PitchBox_B", "PitchBox_L", "PitchBox_R" }) tape.Encapsulate(B(glass.Find(side)));
            tape.Expand(new Vector3(0.001f, 0.001f, 1f));
            int ticks = 0;
            foreach (Transform c in glass)
            {
                if (!c.name.StartsWith("Tick_")) continue;
                ticks++;
                Bounds t = B(c);
                Assert.IsTrue(tape.Contains(t.min) && tape.Contains(t.max), c.name + " inside the box");
            }
            Assert.AreEqual(4, ticks, "-10, 0, +10, +20");

            var hud = In<AimHud>("Views/Projection/AimPanel");
            float half = (float)typeof(AimHud).GetField("pitchTapeHalf", F).GetValue(hud);
            Assert.Greater(half, 0f, "the tape on");
            Assert.AreEqual(half, AimHud.PitchOnTape(20f, -10f, 20f, half), 1e-6f, "+20 at the top");
            Assert.AreEqual(-half, AimHud.PitchOnTape(-10f, -10f, 20f, half), 1e-6f, "-10 at the bottom");
            Assert.AreEqual(half, AimHud.PitchOnTape(40f, -10f, 20f, half), 1e-6f, "held in the box");
            Assert.AreEqual(left.size.y / 2f, half * glass.lossyScale.y, 0.05f * left.size.y, "the pip's travel is the box's height");
            float zeroY = glass.TransformPoint(new Vector3(0f, AimHud.PitchOnTape(0f, -10f, 20f, half), 0f)).y;
            Assert.AreEqual(zeroY, B(glass.Find("Tick_0")).center.y, 0.05f * left.size.y, "the 0 tick where the pip reads 0");

            // The pip itself, level (ArmAim 0): on the tape a third of the way up, not at the true-scale eye line.
            _root.GetComponent<AimController>().Init();
            typeof(AimHud).GetMethod("UpdateGlassMarks", F).Invoke(hud, null);
            Transform pip = glass.Find("PitchPip");
            Assert.AreEqual(AimHud.PitchOnTape(0f, -10f, 20f, half), pip.localPosition.y, 1e-5f, "the pip reads 0 on the tape");
        }

        [Test]
        public void Hud_AimMarks_LookLikeTheWindscreen()
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            Transform marks = _root.transform.Find("AimMarksView/AimMarks");
            Assert.IsNotNull(marks, "AimMarks under AimMarksView (AVIONICS shows the view, power the marks)");
            var ws = Nest.GetComponentInChildren<WindscreenHud>(true);
            var parts = (GameObject[])typeof(WindscreenHud).GetField("parts", F).GetValue(ws);
            CollectionAssert.Contains(parts, marks.parent.gameObject, "blank until AVIONICS");
            var powered = (GameObject[])typeof(AimHud).GetField("poweredParts", F).GetValue(In<AimHud>("Views/Projection/AimPanel"));
            CollectionAssert.Contains(powered, marks.gameObject, "and until powered");
            var painted = (Renderer[])typeof(WindscreenHud).GetField("marks", F).GetValue(ws);
            var rs = marks.GetComponentsInChildren<Renderer>(true);
            Assert.GreaterOrEqual(rs.Length, 15, "reticle, dot, brackets, gaze box");
            foreach (var r in rs)
            {
                CollectionAssert.Contains(painted, r, r.name + ": HUD COLOR and HUD BRT");
                var m = r.sharedMaterial;
                Assert.AreEqual(1f, m.GetFloat("_StencilRef"), r.name + ": masked to the window");
                Assert.AreEqual((float)UnityEngine.Rendering.CompareFunction.Equal, m.GetFloat("_StencilComp"), r.name);
                Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.One, m.GetFloat("_DstBlend"), r.name + ": adds light, as the HUD");
                Assert.AreEqual((float)UnityEngine.Rendering.CompareFunction.Always, m.GetFloat("_ZTest"), r.name + ": terrain never hides it");
            }
            Assert.Less(marks.Find("GazeZone/Top").GetComponent<Renderer>().sharedMaterial.GetFloat("_Fade"), 0.6f, "the gaze box stays faint");
            Assert.Less(marks.Find("GazeDot").GetComponent<Renderer>().sharedMaterial.GetFloat("_Fade"), 1f, "the gaze dot softer than the reticle");
            Assert.AreEqual(1f, marks.Find("Reticle/Centre").GetComponent<Renderer>().sharedMaterial.GetFloat("_Fade"), "the reticle full");
        }

        [Test]
        public void Gait_MovesTheCockpit_BeforeWhatIsMountedInIt()
        {
            int Order(System.Type t) => ((DefaultExecutionOrder)System.Attribute.GetCustomAttribute(t, typeof(DefaultExecutionOrder)))?.order ?? 0;
            int gait = Order(typeof(MechGait));
            foreach (var t in new[] { typeof(ChainPull), typeof(LiveWire), typeof(AimHud), typeof(WindscreenHud) })
                Assert.Less(gait, Order(t), "the gait poses the cockpit before " + t.Name + " poses itself in it");
        }

        [Test]
        public void Wire_Settings_FlipScreen()
        {
            var screen = In<SettingsScreen>("FlipScreen");
            Assert.AreSame(screen, Ref(_root.GetComponent<CockpitSettings>(), "screen"), "the settings show on the flip screen");
            Assert.AreSame(_root.GetComponent<MechPower>(), Ref(screen, "power"), "which knows the mech's power");
        }

        [Test]
        public void Wire_CabinAndEye()
        {
            Transform eye = _cockpit.Find("PilotEyePoint");
            var aim = _root.GetComponent<AimController>();
            var hud = In<AimHud>("Views/Projection/AimPanel");
            Assert.AreSame(Nest, Ref(_root.GetComponent<MechGait>(), "cabin"), "the footfall jolts the whole cockpit (owner ruling)");
            Assert.AreSame(eye, Ref(aim, "eyePoint"), "aim from the kept eye point");
            Assert.AreSame(eye, Ref(hud, "eyePoint"), "the HUD too");
            Assert.AreSame(Ref(aim, "head"), Ref(hud, "head"), "the HUD reads the same head");
            var cabin = In<CockpitVolume>("CabinVolume");
            Assert.AreSame(cabin, Ref(In<AmmoRack>("Ammo/AmmoRack"), "cockpit"), "the rack knows the cabin");
            foreach (var box in Nest.GetComponentsInChildren<LooseItem>(true))
                Assert.AreSame(cabin, Ref(box, "cockpit"), box.name + " knows the cabin");
            Transform marks = _root.transform.Find("AimMarksView/AimMarks");
            Assert.IsNotNull(marks, "the mech's aim marks");
            Assert.AreSame(marks.Find("Reticle"), Ref(hud, "reticle"), "the HUD places the reticle");
            Assert.AreSame(marks.Find("GazeDot"), Ref(hud, "gazeDot"), "and the gaze dot");
            Assert.AreSame(marks.Find("Brackets"), Ref(hud, "brackets"), "and the lock brackets");
            Assert.AreSame(marks.Find("GazeZone"), Ref(hud, "gazeZone"), "and the gaze zone");
            var parts = new SerializedObject(hud).FindProperty("poweredParts");
            var shown = Enumerable.Range(0, parts.arraySize).Select(i => parts.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
            Assert.IsFalse(shown.Any(o => o == null), "no empty powered parts");
            Assert.Contains(marks.gameObject, shown, "the marks go dark with the HUD");
        }

        [Test]
        public void Wire_CockpitParts_KnowTheMech()
        {
            // Every link from the new cockpit to the mech's own parts is set (the shutter's power stays empty: the
            // start-up runs the shutter from SHUTTER and its breaker).
            var mechTypes = new[] { typeof(MechHaptics), typeof(MechMover), typeof(MechPower), typeof(AimController), typeof(Cannon) };
            var empty = new System.Collections.Generic.List<string>();
            foreach (var mb in Nest.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                foreach (var f in mb.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public))
                {
                    if (!mechTypes.Contains(f.FieldType)) continue;
                    if (mb is Shutter && f.Name == "power") continue;
                    if (!f.IsPublic && f.GetCustomAttributes(typeof(SerializeField), true).Length == 0) continue;
                    if ((Object)f.GetValue(mb) == null) empty.Add(mb.name + " " + mb.GetType().Name + "." + f.Name);
                }
            }

            Assert.IsEmpty(empty, "cockpit parts not linked to the mech");
            var heading = Ref(In<WindscreenHud>("Views"), "heading") as Transform;
            Assert.AreSame(_root.transform.Find("Body/Hips/Torso"), heading, "the HUD's compass reads the torso's heading");
        }

        [Test]
        public void Mech_OnlyOneRig()
        {
            Assert.AreEqual(1, _root.GetComponentsInChildren<XROrigin>(true).Length, "one XR rig");
            Assert.AreEqual(1, _root.GetComponentsInChildren<PilotSeat>(true).Length, "one PilotSeat (the fitting's own not exported)");
            Assert.AreEqual(1, _root.GetComponentsInChildren<Camera>(true).Length, "one camera, the rig's");
            Transform nest = _cockpit.Find("Cockpit_New");
            Assert.IsNotNull(nest, "Cockpit_New under Cockpit");
            Assert.IsNull(nest.Find("Outside"), "the fitting's outside scenery not exported");
        }
    }
}
