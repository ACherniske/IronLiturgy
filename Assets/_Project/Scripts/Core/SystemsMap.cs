using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>The cockpit systems a run belongs to.</summary>
    public enum SystemKind { Power, Hydraulic, Coolant, Air, Signal }

    /// <summary>What a run is built as: a tied bundle of wires, a ribbed hose, a rigid pipe, a ribbed conduit.</summary>
    public enum RunKind { Loom, Hose, Pipe, Conduit }

    /// <summary>What a run ends on: a panel zone, a built part, a junction box, or a bulkhead fitting in the hull.</summary>
    public enum AnchorKind { Zone, Part, Junction, Bulkhead }

    /// <summary>
    /// The cockpit's systems map (cockpit finish plan, Task 1): every run of pipe, loom, hose and conduit, its system,
    /// the named anchors it runs between, and its route, all in fitting space (Cockpit_Fitting's Fitting frame). The
    /// Blender run generator builds the art from it and the tests read it, so a move is one edit here and a rebuild.
    /// JSON: <c>{ "anchors": [ { "id", "kind", "zone", "part", "point" } ], "runs": [ { "id", "system", "kind",
    /// "from", "to", "route", "sag", "radius", "ties", "behind" } ] }</c>; points and routes are written "x,y,z" and
    /// "x,y,z; x,y,z; ..."; enums as lower-case words; ties as fractions along the run, "0.2, 0.55". Pure C#.
    /// </summary>
    public sealed class SystemsMap
    {
        public sealed class Anchor
        {
            public string Id { get; set; }
            public AnchorKind Kind { get; set; }
            /// <summary>The CockpitLayout zone id, for a Zone anchor.</summary>
            public string Zone { get; set; }
            /// <summary>The part's path under Fitting, for a Part anchor.</summary>
            public string Part { get; set; }
            /// <summary>Where runs meet the anchor, fitting space.</summary>
            public Vector3 Point { get; set; }
        }

        public sealed class Run
        {
            public string Id { get; set; }
            public SystemKind System { get; set; }
            public RunKind Kind { get; set; }
            public string From { get; set; }
            public string To { get; set; }
            /// <summary>From's point, the route's bends, then To's point.</summary>
            public Vector3[] Route { get; set; } = Array.Empty<Vector3>();
            /// <summary>How far a free span droops, metres per metre of span.</summary>
            public float Sag { get; set; }
            /// <summary>The run's outer radius, metres (a loom's bundle).</summary>
            public float Radius { get; set; }
            /// <summary>Hand-placed ties (zip ties, straps), as fractions 0..1 along the run.</summary>
            public float[] Ties { get; set; } = Array.Empty<float>();
            /// <summary>Runs behind the panels (panel to panel inside a pod, the visor or the dash), as a real build
            /// hides them: part of the systems, never modelled.</summary>
            public bool Behind { get; set; }
        }

        [Serializable] class AnchorDto { public string id, kind, zone, part, point; }
        [Serializable] class RunDto { public string id, system, kind, from, to, route, ties; public float sag, radius; public bool behind; }
        [Serializable] class MapDto { public AnchorDto[] anchors; public RunDto[] runs; }

        readonly List<Run> _runs = new List<Run>();
        readonly Dictionary<string, Anchor> _anchors = new Dictionary<string, Anchor>();

        public IReadOnlyList<Run> Runs => _runs;
        public IReadOnlyDictionary<string, Anchor> Anchors => _anchors;

        public static SystemsMap Load(string json)
        {
            MapDto dto = JsonUtility.FromJson<MapDto>(json) ?? new MapDto();
            var map = new SystemsMap();
            foreach (AnchorDto a in dto.anchors ?? Array.Empty<AnchorDto>())
            {
                if (map._anchors.ContainsKey(a.id)) throw new FormatException("anchor " + a.id + " twice");
                map._anchors[a.id] = new Anchor
                {
                    Id = a.id, Kind = Word<AnchorKind>(a.kind, a.id), Zone = Blank(a.zone), Part = Blank(a.part),
                    Point = Vec(a.point, a.id),
                };
            }

            foreach (RunDto r in dto.runs ?? Array.Empty<RunDto>())
            {
                string[] pts = (r.route ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                var route = new Vector3[pts.Length];
                for (int i = 0; i < pts.Length; i++) route[i] = Vec(pts[i], r.id);
                map._runs.Add(new Run
                {
                    Id = r.id, System = Word<SystemKind>(r.system, r.id), Kind = Word<RunKind>(r.kind, r.id),
                    From = r.from, To = r.to, Route = route, Sag = r.sag, Radius = r.radius, Ties = Floats(r.ties, r.id),
                    Behind = r.behind,
                });
            }

            return map;
        }

        /// <summary>
        /// True when <paramref name="to"/> can be reached from <paramref name="from"/> over runs of
        /// <paramref name="system"/>, either way along each run, never passing through <paramref name="avoid"/>.
        /// </summary>
        public bool Reaches(string from, string to, SystemKind system, string avoid = null)
        {
            if (from == avoid || to == avoid) return false;
            var seen = new HashSet<string> { from };
            var todo = new Queue<string>();
            todo.Enqueue(from);
            while (todo.Count > 0)
            {
                string at = todo.Dequeue();
                if (at == to) return true;
                foreach (Run r in _runs)
                {
                    if (r.System != system) continue;
                    string next = r.From == at ? r.To : r.To == at ? r.From : null;
                    if (next != null && next != avoid && seen.Add(next)) todo.Enqueue(next);
                }
            }

            return false;
        }

        static string Blank(string s) => string.IsNullOrEmpty(s) ? null : s;

        static T Word<T>(string s, string owner) where T : struct
        {
            if (Enum.TryParse(s, true, out T v)) return v;
            throw new FormatException(owner + ": '" + s + "' is not a " + typeof(T).Name);
        }

        static Vector3 Vec(string s, string owner)
        {
            string[] p = (s ?? "").Split(',');
            if (p.Length != 3) throw new FormatException(owner + ": '" + s + "' is not x,y,z");
            return new Vector3(F(p[0], owner), F(p[1], owner), F(p[2], owner));
        }

        static float[] Floats(string s, string owner)
        {
            if (string.IsNullOrWhiteSpace(s)) return Array.Empty<float>();
            string[] p = s.Split(',');
            var f = new float[p.Length];
            for (int i = 0; i < p.Length; i++) f[i] = F(p[i], owner);
            return f;
        }

        static float F(string s, string owner)
        {
            if (float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) return v;
            throw new FormatException(owner + ": '" + s + "' is not a number");
        }
    }
}
