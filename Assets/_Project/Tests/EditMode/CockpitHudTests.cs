using System.Reflection;
using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The canopy readout redraws only when something it shows changes. The drive scheme is one of
    /// those things since DRIVE became a run-time setting (Part B review M1): Classic shows the
    /// throttle line, Modern the first-minute gear prompt.
    /// </summary>
    public class CockpitHudTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;

        GameObject _mech;
        GameObject _hudGo;
        MechMover _mover;
        CockpitHud _hud;
        TextMeshPro _text;

        [SetUp]
        public void SetUp()
        {
            _mech = new GameObject("Mech");
            _mover = _mech.AddComponent<MechMover>();
            _mover.Init();
            _hudGo = new GameObject("Hud");
            _text = _hudGo.AddComponent<TextMeshPro>();
            _hud = _hudGo.AddComponent<CockpitHud>();
            typeof(CockpitHud).GetField("mover", F).SetValue(_hud, _mover);
            typeof(CockpitHud).GetField("text", F).SetValue(_hud, _text);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_hudGo);
            Object.DestroyImmediate(_mech);
        }

        [Test]
        public void SchemeChange_WhileStill_Redraws()
        {
            Assert.AreEqual(DriveScheme.Modern, _mover.Scheme, "setup");
            _hud.Refresh();
            StringAssert.DoesNotContain("THR", _text.text);
            StringAssert.Contains("SET GEAR", _text.text);

            _mover.SetScheme(DriveScheme.Classic);
            _hud.Refresh();
            StringAssert.Contains("THR", _text.text, "Classic shows the throttle line at once");
            StringAssert.DoesNotContain("SET GEAR", _text.text);

            _mover.SetScheme(DriveScheme.Modern);
            _hud.Refresh();
            StringAssert.DoesNotContain("THR", _text.text, "and back");
        }
    }
}
