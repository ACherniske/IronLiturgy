using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronLiturgy.Tests.EditMode
{
    /// <summary>The shared wear and grime atlas (KitMasks.png): every kit part bakes its own tile, and nothing bakes as
    /// buried that shows (grime pass, owner 2026-12-11: too much grime in a number of spots).</summary>
    public class KitMaskTests
    {
        const string Models = "Assets/_Project/Models/ControlKit";
        Texture2D _atlas;

        [SetUp]
        public void SetUp()
        {
            _atlas = new Texture2D(2, 2);
            _atlas.LoadImage(System.IO.File.ReadAllBytes("Assets/_Project/Textures/ControlKit/KitMasks.png"));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_atlas);

        static IEnumerable<(string part, Mesh mesh)> Meshes()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Models }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string part = System.IO.Path.GetFileNameWithoutExtension(path);
                if (part.EndsWith("_L") || part.EndsWith("_R")) part = part.Substring(0, part.Length - 2);   // a handed pair is one part
                foreach (var m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>())
                    if (m.uv.Length > 0) yield return (part, m);
            }
        }

        static int Tile(Mesh m)
        {
            Vector2 c = Vector2.zero;
            foreach (var uv in m.uv) c += uv;
            c /= m.uv.Length;
            return Mathf.FloorToInt(c.y * 8f) * 8 + Mathf.FloorToInt(c.x * 8f);
        }

        [Test]
        public void EachPart_BakesItsOwnTile()
        {
            // The panels and the flip screen shared tile 16: each bake wiped the other's masks, so the lamp lenses and the
            // whole flip screen read another part's cavities (solid grime).
            var byTile = new Dictionary<int, HashSet<string>>();
            foreach (var (part, mesh) in Meshes())
            {
                int t = Tile(mesh);
                if (!byTile.TryGetValue(t, out var parts)) byTile[t] = parts = new HashSet<string>();
                parts.Add(part);
            }

            foreach (var kv in byTile)
                Assert.AreEqual(1, kv.Value.Count, $"tile {kv.Key} baked by {string.Join(", ", kv.Value)}");
        }

        [TestCase("KitWeaponArm", 32)]
        [TestCase("KitShoulders", 33)]
        public void WeaponArmParts_OnTheirOwnTiles(string part, int tile)
        {
            // Weapon arm plan Task 2: the gun with its mount, and the shoulders, each bake a free tile of their own.
            var meshes = Meshes().Where(x => x.part == part).Select(x => x.mesh).ToList();
            Assert.IsNotEmpty(meshes, part + " imported");
            foreach (var m in meshes) Assert.AreEqual(tile, Tile(m), $"{part}/{m.name} on tile {tile}");
        }

        // The area-weighted share of a mesh's surface that bakes as deep cavity (full grime).
        float Buried(Mesh m)
        {
            var v = m.vertices; var uv = m.uv; var tri = m.triangles;
            float all = 0f, deep = 0f;
            for (int i = 0; i < tri.Length; i += 3)
            {
                float a = Vector3.Cross(v[tri[i + 1]] - v[tri[i]], v[tri[i + 2]] - v[tri[i]]).magnitude;
                Vector2 c = (uv[tri[i]] + uv[tri[i + 1]] + uv[tri[i + 2]]) / 3f;
                all += a;
                if (_atlas.GetPixelBilinear(c.x, c.y).g > 0.75f) deep += a;
            }

            return all > 0f ? deep / all : 0f;
        }

        [Test]
        public void OverheadProps_NotBakedInsideEachOther()
        {
            // Built about one origin, inside each other: every piece baked as buried in the rest.
            // Not the Vent: its louvres shade each other on their hidden inner faces (its faces in view are clean).
            foreach (var (part, mesh) in Meshes().Where(x => x.part == "KitOverheadProps" && x.mesh.name != "Vent"))
                Assert.Less(Buried(mesh), 0.4f, mesh.name + ": baked as buried");
        }

        [Test]
        public void FlipScreen_NotBakedFolded()
        {
            // Built folded as stowed, its keys and rod under the screen and bracket: baked as buried.
            foreach (var (part, mesh) in Meshes().Where(x => x.part == "KitFlipScreen"))
                Assert.Less(Buried(mesh), 0.4f, mesh.name + ": baked as buried");
        }

        [Test]
        public void AmmoBay_PaintedInside_SteelOnlyForTheHardware()
        {
            // Owner, headset 2026-12-11: the ammo bay read as heavily grimed. It was the flap, bed, stops and tray floor
            // in polished bare steel, a big mottled mirror of the cabin; painted, only hinges, pins, springs and rails
            // stay steel.
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/ControlKit/KitFeeder.fbx");
            float steel = 0f;
            foreach (string piece in new[] { "FeederBase", "Bed", "Flap" })   // weapon arm Task 5: the bed and flap move, own pieces
            {
                var r = model.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(x => x.name == piece);
                Assert.IsNotNull(r, "KitFeeder's " + piece);
                Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                var v = mesh.vertices;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    if (r.sharedMaterials[sub].name != "Kit_Steel") continue;
                    var t = mesh.GetTriangles(sub);
                    for (int i = 0; i < t.Length; i += 3) steel += Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).magnitude / 2f;
                }
            }

            Assert.Less(steel * 1e4f, 400f, "bare steel on the feeder, cm2: only its hardware");
        }

        [Test]
        public void GrilleAndCage_NoGrime()
        {
            // A grille or a wire cage shades itself all over: it bakes no grime at all (NO_GRIME).
            foreach (var (part, name) in new[] { ("KitOverheadProps", "Speaker"), ("KitDome", "Base") })
            {
                Mesh mesh = Meshes().First(x => x.part == part && x.mesh.name == name).mesh;
                Assert.Less(Buried(mesh), 0.01f, part + "/" + name);
            }
        }
    }
}
