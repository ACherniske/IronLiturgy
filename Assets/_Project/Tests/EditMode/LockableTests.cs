using IronLiturgy.Mech;
using NUnit.Framework;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>A target can be locked only while it is shown and allowed (review R2).</summary>
    public class LockableTests
    {
        GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
        }

        [Test]
        public void Shown_AndAllowed_IsLockable()
        {
            _go = new GameObject("Target");
            var t = _go.AddComponent<Lockable>();
            Assert.IsTrue(t.IsLockable);
        }

        [Test]
        public void Hidden_IsNotLockable_UntilShownAgain()
        {
            _go = new GameObject("Target");
            var t = _go.AddComponent<Lockable>();
            _go.SetActive(false);
            Assert.IsFalse(t.IsLockable);
            _go.SetActive(true);
            Assert.IsTrue(t.IsLockable);
        }

        [Test]
        public void HiddenParent_IsNotLockable()
        {
            _go = new GameObject("Lane");
            var child = new GameObject("Target");
            child.transform.SetParent(_go.transform);
            var t = child.AddComponent<Lockable>();
            _go.SetActive(false);
            Assert.IsFalse(t.IsLockable);
        }

        [Test]
        public void DisabledComponent_IsNotLockable()
        {
            _go = new GameObject("Target");
            var t = _go.AddComponent<Lockable>();
            t.enabled = false;
            Assert.IsFalse(t.IsLockable);
        }

        [Test]
        public void CanLockOff_IsNotLockable()
        {
            _go = new GameObject("Target");
            var t = _go.AddComponent<Lockable>();
            t.CanLock = false;
            Assert.IsFalse(t.IsLockable);
        }
    }
}
