using System.Reflection;
using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// Look gate 2 (owner, 2026-12-09): breakers wouldn't push in, three-way switches and buttons did nothing on the
    /// panels. A kit part placed from its prefab can't name the scene's rig: with no Fingertips wired it takes the
    /// scene's, as PokeSwitch does.
    /// </summary>
    public class KitFingertipsTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
        GameObject _rig, _part;

        [SetUp]
        public void SetUp() => _rig = new GameObject("Rig", typeof(Fingertips));

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_part);
            Object.DestroyImmediate(_rig);
        }

        Transform Child(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(_part.transform, false);
            return t;
        }

        static object Tips(Component c) => c.GetType().GetField("fingertips", F).GetValue(c);

        [Test]
        public void Breaker_Unwired_TakesTheScenesFingertips()
        {
            _part = new GameObject("Breaker");
            var cap = Child("Cap");
            var b = _part.AddComponent<CircuitBreaker>();
            typeof(CircuitBreaker).GetField("cap", F).SetValue(b, cap);
            b.Tick(1f / 72f);
            Assert.AreSame(_rig.GetComponent<Fingertips>(), Tips(b), "the scene's fingertips");
        }

        [Test]
        public void ThreeWay_Unwired_TakesTheScenesFingertips()
        {
            _part = new GameObject("ThreeWay");
            var bat = Child("Bat");
            var s = _part.AddComponent<ThreeWaySwitch>();
            typeof(ThreeWaySwitch).GetField("lever", F)?.SetValue(s, bat);
            s.Tick(1f / 72f);
            Assert.AreSame(_rig.GetComponent<Fingertips>(), Tips(s), "the scene's fingertips");
        }

        [Test]
        public void Button_Unwired_TakesTheScenesFingertips()
        {
            _part = new GameObject("Button");
            var cap = Child("Cap");
            var p = _part.AddComponent<PushButton>();
            typeof(PushButton).GetField("cap", F).SetValue(p, cap);
            p.Tick(1f / 72f);
            Assert.AreSame(_rig.GetComponent<Fingertips>(), Tips(p), "the scene's fingertips");
        }
    }
}
