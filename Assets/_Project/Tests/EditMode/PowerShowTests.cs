using System.Collections.Generic;
using System.Reflection;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The start-up show (end-of-plan review, finding 7): MechPower's events with startPowered; the
    /// shutter opening, closing and starting open; the HUD booting four lines, holding, coming up,
    /// and booting again after a cut mid-boot (with every tick).
    /// </summary>
    public class PowerShowTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        readonly List<GameObject> _made = new List<GameObject>();

        GameObject Make(string name)
        {
            var go = new GameObject(name);
            _made.Add(go);
            return go;
        }

        static void Call(object o, string method) => o.GetType().GetMethod(method, F)?.Invoke(o, null);

        static void PowerOn(MechPower p)
        {
            p.Init();
            p.PowerUp();
        }

        MechPower Power(bool startPowered)
        {
            var p = Make("Power").AddComponent<MechPower>();
            typeof(MechPower).GetField("startPowered", F).SetValue(p, startPowered);
            p.Init();
            return p;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        [Test]
        public void StartPowered_RaisesPoweredOnOnce()
        {
            var p = Power(true);
            int on = 0, off = 0;
            p.PoweredOn += () => on++;
            p.PoweredOff += () => off++;
            typeof(MechPower).GetMethod("Start", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(p, null);
            p.PowerUp();
            p.PowerUp();
            Assert.AreEqual(1, on, "once: announced on the first frame, a power-up of a powered mech says nothing");
            p.ColdStart();
            p.ColdStart();
            Assert.AreEqual(1, off);
            Assert.AreEqual(1, on, "no PoweredOn while dead");
            Assert.IsFalse(p.Powered);
        }

        Shutter Shutter(MechPower p, out Transform slabs)
        {
            var go = Make("Shutter");
            slabs = new GameObject("Slabs").transform;
            slabs.SetParent(go.transform, false);
            var s = go.AddComponent<Shutter>();
            typeof(Shutter).GetField("power", F).SetValue(s, p);
            typeof(Shutter).GetField("slabs", F).SetValue(s, slabs);
            s.Init();
            Call(s, "OnEnable");
            Call(s, "Start");
            return s;
        }

        [Test]
        public void Shutter_ShutWhileDead_OpensOnPower_ShutsOnColdStart()
        {
            var p = Power(false);
            var s = Shutter(p, out Transform slabs);
            Assert.AreEqual(0f, s.Open01, "dead: shut");
            PowerOn(p);
            s.Tick(0.75f);
            Assert.AreEqual(0.5f, s.Open01, 0.01f, "half way at 0.75 s of 1.5 s");
            s.Tick(1f);
            Assert.AreEqual(1f, s.Open01, 1e-4);
            Assert.IsFalse(slabs.gameObject.activeSelf, "open: out of view");
            p.ColdStart();
            s.Tick(0.75f);
            Assert.AreEqual(0.5f, s.Open01, 0.01f, "sliding back down");
            Assert.IsTrue(slabs.gameObject.activeSelf);
            s.Tick(1f);
            Assert.AreEqual(0f, s.Open01, 1e-4);
            Call(s, "OnDisable");
        }

        [Test]
        public void Shutter_StartPowered_StartsOpen()
        {
            var s = Shutter(Power(true), out Transform slabs);
            Assert.AreEqual(1f, s.Open01);
            Assert.IsFalse(slabs.gameObject.activeSelf);
            Call(s, "OnDisable");
        }

        // The HUD on a copy of the Mech prefab, started as Unity would (OnEnable, Start).
        AimHud Hud(out MechPower power, out GameObject[] parts, out Component boot)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Mech.prefab");
            var mech = Object.Instantiate(prefab, new Vector3(0f, 5000f, 0f), Quaternion.identity);
            _made.Add(mech);
            power = mech.GetComponent<MechPower>();
            power.Init();
            var hud = mech.GetComponentInChildren<AimHud>(true);
            parts = (GameObject[])typeof(AimHud).GetField("poweredParts", F).GetValue(hud);
            boot = (Component)typeof(AimHud).GetField("bootText", F).GetValue(hud);
            Call(hud, "OnEnable");
            Call(hud, "Start");
            return hud;
        }

        // TMP_Text: this assembly does not reference TextMeshPro, so its text is read by reflection.
        static string Text(Component t) => (string)t.GetType().GetProperty("text").GetValue(t);

        static int Shown(GameObject[] parts)
        {
            int n = 0;
            foreach (var p in parts) if (p != null && p.activeSelf) n++;
            return n;
        }

        [Test]
        public void Hud_DeadThenBootsFourLines_HoldsThenComesUp()
        {
            var hud = Hud(out MechPower power, out GameObject[] parts, out Component boot);
            Assert.IsFalse(hud.HudUp);
            Assert.AreEqual(0, Shown(parts), "dead: nothing on the canopy");
            Assert.IsFalse(boot.gameObject.activeSelf);
            PowerOn(power);
            Assert.IsTrue(boot.gameObject.activeSelf, "booting");
            Assert.AreEqual(1, Text(boot).Split('\n').Length);
            for (int i = 0; i < 3; i++) hud.StepPower(0.36f);
            Assert.AreEqual(4, Text(boot).Split('\n').Length, "four lines at 0.35 s each");
            Assert.AreEqual(4, hud.BootTicks, "a tick per line");
            Assert.IsFalse(hud.HudUp, "holding the boot text");
            hud.StepPower(0.3f);
            Assert.IsFalse(hud.HudUp, "still holding at 0.3 s of 0.6 s");
            hud.StepPower(0.35f);
            Assert.IsTrue(hud.HudUp, "the HUD is up");
            Assert.IsFalse(boot.gameObject.activeSelf);
            Assert.AreEqual(parts.Length, Shown(parts));
            Call(hud, "OnDisable");
        }

        [Test]
        public void Hud_PoweredWhileAvionicsOff_BootsWhenAvionicsComesOn()
        {
            // Owner, headset 2026-12-11: the reticles never showed when AVIONICS went on after the power (AVIONICS hides
            // the projection the HUD sits on, so it missed the power-on).
            var hud = Hud(out MechPower power, out GameObject[] parts, out Component boot);
            Call(hud, "OnDisable");            // AVIONICS off
            PowerOn(power);
            Call(hud, "OnEnable");             // AVIONICS on
            for (int i = 0; i < 12; i++) hud.StepPower(0.35f);
            Assert.IsTrue(hud.HudUp, "up once AVIONICS is on");
            Assert.AreEqual(parts.Length, Shown(parts), "the reticles and boxes with it");
            Call(hud, "OnDisable");            // AVIONICS off
            power.ColdStart();
            Call(hud, "OnEnable");             // AVIONICS on, the mech dead
            Assert.IsFalse(hud.HudUp, "dead: down");
            Assert.AreEqual(0, Shown(parts), "nothing on the canopy");
            Call(hud, "OnDisable");
        }

        [Test]
        public void Hud_CutMidBoot_BootsAgainWithEveryTick()
        {
            var hud = Hud(out MechPower power, out GameObject[] parts, out Component boot);
            PowerOn(power);
            Assert.AreEqual(1, hud.BootTicks);
            power.ColdStart();
            Assert.IsFalse(hud.HudUp);
            Assert.IsFalse(boot.gameObject.activeSelf, "the boot text goes with the power");
            Assert.AreEqual(0, Shown(parts));
            PowerOn(power);
            Assert.AreEqual(2, hud.BootTicks, "the first line ticks again on the second boot");
            Assert.IsTrue(boot.gameObject.activeSelf);
            Call(hud, "OnDisable");
        }
    }
}
