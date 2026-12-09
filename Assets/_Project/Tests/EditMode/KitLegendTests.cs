using IronLiturgy.Core;
using IronLiturgy.Mech;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests
{
    /// <summary>
    /// The legend light, its pressable twin and the caged dome lamp (overhead panels plan, Task 3):
    /// a legend is dark when off and lit in its own colour, its text fits the 22 x 14 mm window on
    /// two lines, the button's face is its cap, and every part keeps the kit's rules.
    /// </summary>
    public class KitLegendTests
    {
        const string Dir = "Assets/_Project/Prefabs/ControlKit/";
        const string LegendPath = Dir + "Kit_Legend.prefab";
        const string ButtonPath = Dir + "Kit_LegendButton.prefab";
        const string DomePath = Dir + "Kit_Dome.prefab";
        const float Tile = 1f / 8f;

        GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
        }

        GameObject Spawn(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, path + " exists");
            _go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            return _go;
        }

        static Color Emission(Renderer r, int index)
        {
            var mpb = new MaterialPropertyBlock();
            if (index >= 0) r.GetPropertyBlock(mpb, index); else r.GetPropertyBlock(mpb);
            return mpb.GetColor("_EmissionColor");
        }

        static readonly object[] Colours =
        {
            new object[] { "amber", new Color(1f, 0.55f, 0.12f) },
            new object[] { "red", new Color(1f, 0.12f, 0.08f) },
            new object[] { "green", new Color(0.25f, 1f, 0.35f) },
            new object[] { "white", new Color(1f, 1f, 1f) },
        };

        [TestCaseSource(nameof(Colours))]
        public void Legend_DarkWhenOff_LitInItsColour(string name, Color colour)
        {
            GameObject go = Spawn(LegendPath);
            var lamp = go.GetComponent<KitLamp>();
            Assert.IsNotNull(lamp, "a KitLamp on the root");
            var so = new SerializedObject(lamp);
            var lens = (Renderer)so.FindProperty("target").objectReferenceValue;
            int index = so.FindProperty("materialIndex").intValue;
            Assert.IsNotNull(lens, "the lamp lights a renderer");
            Assert.AreEqual("Face", lens.name, "the lamp lights the legend face");
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "one material of the face");
            Assert.AreEqual("Kit_Lens", lens.sharedMaterials[index].name, "the face's lens slot");

            lamp.Bind(lens, index, colour, 1f);
            lamp.Mode = LampMode.Off;
            lamp.Tick(0f);
            Color off = Emission(lens, index);
            Assert.AreEqual(0f, off.r + off.g + off.b, 1e-6f, name + " dark when off");

            lamp.Mode = LampMode.On;
            lamp.Tick(0.1f);
            Color on = Emission(lens, index);
            Assert.AreEqual(colour.r, on.r, 1e-3f, name + " red channel");
            Assert.AreEqual(colour.g, on.g, 1e-3f, name + " green channel");
            Assert.AreEqual(colour.b, on.b, 1e-3f, name + " blue channel");
        }

        [TestCase(LegendPath)]
        [TestCase(ButtonPath)]
        public void Legend_TextFitsTheWindow(string path)
        {
            GameObject go = Spawn(path);
            var text = go.GetComponentInChildren<TextMeshPro>(true);
            Assert.IsNotNull(text, "a legend text");
            Assert.AreEqual("Legend", text.name);
            Assert.AreEqual("Face", text.transform.parent.name, "printed on the face, so it moves with it");
            text.text = "COOLANT PRESS";
            text.ForceMeshUpdate();
            Assert.AreEqual(2, text.textInfo.lineCount, "two lines");
            Vector3 size = Vector3.Scale(text.textBounds.size, text.transform.localScale);   // in the face's metres
            Assert.That(size.x, Is.InRange(0.012f, 0.021f), "inside the 22 mm window with a margin");
            Assert.That(size.y, Is.InRange(0.005f, 0.013f), "inside the 14 mm window with a margin");
            Vector3 centre = text.transform.parent.InverseTransformPoint(text.transform.TransformPoint(text.textBounds.center));
            Assert.That(Mathf.Abs(centre.x), Is.LessThan(0.001f), "centred across the face");
            Assert.That(Mathf.Abs(centre.z), Is.LessThan(0.001f), "centred down the face");
            Assert.That(centre.y, Is.InRange(0f, 0.0005f), "on the face's top");
        }

        [Test]
        public void Legend_HasAPanelMount_FootprintTwentySixByEighteen()
        {
            GameObject go = Spawn(LegendPath);
            Assert.IsNotNull(go.GetComponent<PanelMount>(), "a PanelMount");
            Bounds b = go.transform.Find("KitLegend/Bezel").GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.AreEqual(0.026f, b.size.x, 0.0003f, "26 mm wide");
            Assert.AreEqual(0.018f, b.size.z, 0.0003f, "18 mm tall");
        }

        [Test]
        public void LegendButton_FaceIsTheCap_PressesIn()
        {
            GameObject go = Spawn(ButtonPath);
            Assert.IsNotNull(go.GetComponent<KitLamp>(), "lit like the legend");
            Assert.IsNotNull(go.GetComponent<PanelMount>(), "a PanelMount");
            var button = go.GetComponent<PushButton>();
            Assert.IsNotNull(button, "a PushButton");
            var so = new SerializedObject(button);
            var cap = (Transform)so.FindProperty("cap").objectReferenceValue;
            Assert.AreEqual("Face", cap != null ? cap.name : null, "the face is the cap");
            Assert.IsNull(so.FindProperty("lamp").objectReferenceValue, "the caution logic lights it, not the press");
            Assert.AreEqual(0.0108f, so.FindProperty("halfSize").vector2Value.x, 0.0005f, "pressable across the face");

            Transform bezel = go.transform.Find("KitLegend/Bezel");
            float bezelTop = bezel.GetComponent<MeshFilter>().sharedMesh.bounds.max.y + bezel.localPosition.y;
            float rest = cap.localPosition.y;
            Assert.That(rest - bezelTop, Is.InRange(0.003f, 0.0045f), "the face stands proud of the bezel");
            int pressed = 0;
            button.onPressed.AddListener(() => pressed++);
            button.Drive(0.004f);
            for (int i = 0; i < 4; i++) button.Tick(0.02f);
            Assert.AreEqual(1, pressed, "one press");
            Assert.That(rest - cap.localPosition.y, Is.GreaterThan(0.003f), "the face goes in");
        }

        [Test]
        public void Dome_LensAndAPointLight()
        {
            GameObject go = Spawn(DomePath);
            Transform lens = go.transform.Find("KitDome/Lens");
            Assert.IsNotNull(lens, "a Lens");
            var r = lens.GetComponent<MeshRenderer>();
            Assert.AreEqual("Kit_Lens", r.sharedMaterial.name);
            Assert.IsTrue(r.sharedMaterial.HasProperty("_EmissionColor"), "an emissive lens");
            Assert.AreEqual(0.090f, lens.GetComponent<MeshFilter>().sharedMesh.bounds.size.x, 0.002f, "a 90 mm dome");
            var light = go.GetComponentInChildren<Light>(true);
            Assert.IsNotNull(light, "a Light");
            Assert.AreNotEqual(go.transform, light.transform, "on a child");
            Assert.AreEqual(LightType.Point, light.type);
            Assert.AreEqual(2.2f, light.range, 1e-4f);
            Assert.AreEqual(LightShadows.None, light.shadows);
            Vector3 l = go.transform.InverseTransformPoint(light.transform.position);
            Assert.That(l.y, Is.InRange(0.01f, 0.05f), "under the dome");
        }

        [TestCase(LegendPath, 17)]
        [TestCase(ButtonPath, 17)]
        [TestCase(DomePath, 18)]
        public void Parts_KitRules(string path, int tile)
        {
            GameObject go = Spawn(path);
            Assert.IsNotNull(go.GetComponent<KitPart>(), "a KitPart");
            Assert.AreEqual(0, go.GetComponentsInChildren<MeshCollider>(true).Length, "no mesh collider");
            int tris = 0;
            float x0 = (tile % 8) * Tile, y0 = (tile / 8) * Tile;
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.GetComponent<TMP_Text>() != null) continue;
                Mesh m = mf.sharedMesh;
                tris += m.triangles.Length / 3;
                foreach (Vector2 p in m.uv)
                {
                    Assert.That(p.x, Is.InRange(x0 - 1e-4f, x0 + Tile + 1e-4f), mf.name + " UV in tile " + tile);
                    Assert.That(p.y, Is.InRange(y0 - 1e-4f, y0 + Tile + 1e-4f), mf.name + " UV in tile " + tile);
                }
            }
            Assert.That(tris, Is.LessThan(2000), "under 2,000 triangles");
        }
    }
}
