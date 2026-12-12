using System.Collections.Generic;
using System.Reflection;
using IronLiturgy.Mech;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The settings screen on its showcase stand (settings screen Task 13, owner ruling 2026-12-06): the arm's
    /// one path (Task 16) keeps out of the stand's own wall, shelf and post.
    /// </summary>
    public class SwingScreenShowcaseTests
    {
        const string ScenePath = "Assets/_Project/Scenes/ControlKit_Showcase.unity";
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const float Slack = 0.002f;   // the bracket sits on the wall and the shelf
        const float StandingEye = 1.65f;

        Scene _scene;
        bool _opened;
        bool _listed;
        Transform _show;
        Transform _stand;
        SwingArm _arm;

        [SetUp]
        public void SetUp()
        {
            _scene = SceneManager.GetSceneByPath(ScenePath);
            _listed = _scene.IsValid();
            _opened = !_scene.isLoaded;
            if (_opened) _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            _show = null;
            foreach (var root in _scene.GetRootGameObjects())
                if (root.name == "Showcase") _show = root.transform;
            _stand = _show != null ? _show.Find("Stand_SwingScreen") : null;
            _arm = _stand != null ? _stand.GetComponentInChildren<SwingArm>(true) : null;
        }

        [TearDown]
        public void TearDown()
        {
            if (_arm != null)
            {
                _arm.EndGrab(Hand.Right);
                _arm.Value = 0f;   // as it stands in the scene
            }

            if (_opened) EditorSceneManager.CloseScene(_scene, !_listed);
        }

        static Bounds Bounds(Transform t)
        {
            var r = t.GetComponent<Renderer>();
            Assert.IsNotNull(r, t.name + " has a body");
            return r.bounds;
        }

        static bool Overlap(Bounds a, Bounds b) =>
            a.min.x < b.max.x - Slack && a.max.x > b.min.x + Slack &&
            a.min.y < b.max.y - Slack && a.max.y > b.min.y + Slack &&
            a.min.z < b.max.z - Slack && a.max.z > b.min.z + Slack;

        [Test]
        public void Showcase_ArmPath_ClearsTheStand()
        {
            // Task 16 (design 13: one fixed path): the whole path, stowed to out in 200 steps, keeps every moving
            // part clear of the stand's own wall, shelf and post.
            Assert.IsNotNull(_stand, "Showcase/Stand_SwingScreen");
            Assert.IsNotNull(_arm, "the stand's SwingArm");
            var wall = _stand.Find("Mount/Wall");
            var shelf = _stand.Find("Shelf");
            var post = _stand.Find("Pedestal");
            foreach (var t in new[] { wall, shelf, post }) Assert.IsNotNull(t, "the stand's part");
            var moving = new List<Renderer>();
            Transform upper = _arm.transform.Find("Bracket/Upper");
            foreach (var r in upper.GetComponentsInChildren<MeshRenderer>(true))
                if (r.GetComponent<TMP_Text>() == null) moving.Add(r);
            Assert.Greater(moving.Count, 5);
            var boxes = new[] { (wall.name, Bounds(wall)), (shelf.name, Bounds(shelf)), (post.name, Bounds(post)) };
            for (int i = 0; i <= 200; i++)
            {
                _arm.Value = i / 200f;
                foreach (var r in moving)
                foreach (var (name, box) in boxes)
                    if (Overlap(r.bounds, box))
                        Assert.Fail($"at {i / 200f:F3}: {r.name} runs into the {name}");
            }
        }
    }
}
