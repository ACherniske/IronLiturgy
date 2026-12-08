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
    /// The settings screen on its showcase stand (settings screen Task 13, owner ruling 2026-12-06): the free arm
    /// keeps out of the stand's own wall, shelf and post, and turns its face to a standing visitor's eye over the
    /// stand's teleport spot (the XR camera in play).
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
        public void Showcase_KeepOutWired()
        {
            Assert.IsNotNull(_stand, "Showcase/Stand_SwingScreen");
            Assert.IsNotNull(_arm, "the stand's SwingArm");
            var wall = _stand.Find("Mount/Wall");
            var shelf = _stand.Find("Shelf");
            var post = _stand.Find("Pedestal");
            var keepOut = (Transform[])typeof(SwingArm).GetField("keepOut", F).GetValue(_arm);
            foreach (var t in new[] { wall, shelf, post })
            {
                Assert.IsNotNull(t, "the stand's part");
                CollectionAssert.Contains(keepOut, t, t.name + " kept out");
            }

            Assert.IsNull(typeof(SwingArm).GetField("seat", F).GetValue(_arm), "no seat: a visitor stands");

            // The face turns to a standing visitor's eye over the spot (the head in play).
            var eye = (Transform)typeof(SwingArm).GetField("eyePoint", F).GetValue(_arm);
            Assert.IsNotNull(eye, "an eye point");
            Assert.IsTrue(eye.IsChildOf(_stand), "the stand's own");
            var spot = _show.Find("Spots/Spot_SwingScreen");
            Vector3 want = new Vector3(spot.position.x, spot.position.y + StandingEye, spot.position.z);
            Assert.LessOrEqual(Vector3.Distance(want, eye.position), 0.01f, "a standing eye over the spot");
            var head = (Transform)typeof(SwingArm).GetField("head", F).GetValue(_arm);
            Assert.IsNotNull(head != null ? head.GetComponent<Camera>() : null, "the head: the XR camera");

            // And it does keep out: a hand sweeps the reach every 5 cm; no moving part ever runs into the stand.
            var moving = new List<Renderer>();
            Transform upper = _arm.transform.Find("Bracket/Upper");
            foreach (var r in upper.GetComponentsInChildren<MeshRenderer>(true))
                if (r.GetComponent<TMP_Text>() == null) moving.Add(r);
            Assert.Greater(moving.Count, 5);
            var boxes = new[] { (wall.name, Bounds(wall)), (shelf.name, Bounds(shelf)), (post.name, Bounds(post)) };
            var bracket = _arm.transform.Find("Bracket");
            var screen = upper.Find("Lift/ForeMount/Fore/Yoke/Screen");
            var grip = (Vector3)typeof(SwingArm).GetField("handle", F).GetValue(_arm);
            _arm.Value = 1f;
            Assert.IsTrue(_arm.BeginGrab(Hand.Right, screen.TransformPoint(grip)));
            int ticks = 0;
            float travelled = 0f;
            Vector3 last = screen.TransformPoint(grip);
            bool flipY = false, flipZ = false;
            for (float x = -0.15f; x <= 0.56f; x += 0.05f)
            {
                flipY = !flipY;
                for (int iy = 0; iy <= 12; iy++)
                {
                    float y = flipY ? -0.25f + iy * 0.05f : 0.35f - iy * 0.05f;
                    flipZ = !flipZ;
                    for (int iz = 0; iz <= 20; iz++)
                    {
                        float z = flipZ ? -0.50f + iz * 0.05f : 0.50f - iz * 0.05f;
                        _arm.Drag(Hand.Right, bracket.TransformPoint(new Vector3(x, y, z)));
                        _arm.Tick(1f / 60f);
                        ticks++;
                        foreach (var r in moving)
                        foreach (var (name, box) in boxes)
                            if (Overlap(r.bounds, box))
                                Assert.Fail($"tick {ticks}, hand ({x:F2}, {y:F2}, {z:F2}): {r.name} runs into the {name}");
                        Vector3 g = screen.TransformPoint(grip);
                        travelled += Vector3.Distance(last, g);
                        last = g;
                    }
                }
            }

            Assert.Greater(travelled, 5f, "the arm went all over");
        }
    }
}
