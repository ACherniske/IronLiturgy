using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>
    /// A point hanging a fixed length from a moving pivot (the key on its hook, its tag on the key): Verlet,
    /// so the pivot's own motion swings it as the cockpit lurches, under gravity, with velocity damping, and
    /// kept a clearance off a plane (the panel it hangs from). The damping (friction, air drag) works on its
    /// velocity through the air, and the air moves with the cabin: <c>airMoved</c>, or a lurch would read as a
    /// gale and blow it out sideways. Stepped in sub-steps of at most 1/240 s, the
    /// pivot moving evenly through the frame, so a long frame can't blow it up.
    /// </summary>
    public sealed class SwingPoint
    {
        const float MaxStep = 1f / 240f;

        /// <summary>Pivot to point, metres.</summary>
        public float Length;
        /// <summary>Velocity damping per second.</summary>
        public float Damping = 1.2f;

        Vector3 _prev;
        Vector3 _pivot;

        public Vector3 Position { get; private set; }

        public SwingPoint(float length) => Length = length;

        /// <summary>Puts it at rest at <paramref name="position"/>, its pivot at <paramref name="pivot"/>.</summary>
        public void Place(Vector3 pivot, Vector3 position)
        {
            _pivot = pivot;
            Position = _prev = position;
        }

        /// <summary>Advances <paramref name="dt"/> seconds, the pivot moving to <paramref name="pivot"/> and the air
        /// (the cabin) <paramref name="airMoved"/>.</summary>
        public void Step(Vector3 pivot, Vector3 gravity, float dt, Vector3 planePoint, Vector3 planeNormal, float clearance, Vector3 airMoved)
        {
            if (!(dt > 0f)) return;
            int steps = Mathf.CeilToInt(dt / MaxStep);
            float h = dt / steps;
            float keep = Mathf.Clamp01(1f - Damping * h);
            Vector3 from = _pivot;
            Vector3 air = airMoved / steps;
            for (int i = 1; i <= steps; i++)
            {
                Vector3 p = Vector3.Lerp(from, pivot, (float)i / steps);
                Vector3 v = Position - _prev;
                _prev = Position;
                Vector3 x = Position + air + (v - air) * keep + gravity * (h * h);
                for (int k = 0; k < 2; k++)
                {
                    x = OnLength(p, x);
                    float s = Vector3.Dot(x - planePoint, planeNormal) - clearance;
                    if (s < 0f) x -= planeNormal * s;
                }

                Position = x;
            }

            _pivot = pivot;
        }

        /// <summary>Pushes it out of a ball (a hand) of <paramref name="radius"/> at <paramref name="ball"/>, still its length
        /// from its pivot; the push carries on as its swing (never faster than the hand moved it).</summary>
        public void PushOut(Vector3 ball, float radius)
        {
            for (int k = 0; k < 2; k++)
            {
                Vector3 d = Position - ball;
                float m = d.magnitude;
                if (m >= radius) return;
                Vector3 away = m > 1e-6f ? d / m : Vector3.Cross(Position - _pivot, Vector3.up).normalized;
                Position = OnLength(_pivot, ball + away * radius);
            }
        }

        /// <summary>Keeps it at least <paramref name="clearance"/> on the <paramref name="normal"/> side of a plane through
        /// <paramref name="planePoint"/> (another piece it mustn't swing through), still its length from its pivot.</summary>
        public void KeepOff(Vector3 planePoint, Vector3 normal, float clearance)
        {
            for (int k = 0; k < 2; k++)
            {
                float s = Vector3.Dot(Position - planePoint, normal) - clearance;
                if (s >= 0f) return;
                Position = OnLength(_pivot, Position - normal * s);
            }
        }

        Vector3 OnLength(Vector3 pivot, Vector3 x)
        {
            Vector3 d = x - pivot;
            float len = d.magnitude;
            return len > 1e-7f ? pivot + d * (Length / len) : pivot + Vector3.down * Length;
        }
    }
}
