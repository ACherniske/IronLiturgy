using System;
using UnityEngine;

namespace IronLiturgy.Core
{
    /// <summary>The free swing arm's five joints, in degrees.</summary>
    public struct ArmJoints
    {
        /// <summary>The upper link's swivel about the bracket's +Y.</summary>
        public float Shoulder;
        /// <summary>The parallelogram's lift, 0 (level) up; it raises the elbow and keeps the forearm level.</summary>
        public float Lift;
        /// <summary>The forearm's swing about +Y, relative to the upper link.</summary>
        public float Elbow;
        /// <summary>The screen's turn about +Y, relative to the forearm.</summary>
        public float ScreenYaw;
        /// <summary>The screen's tilt about its own +X, after its yaw (up is positive: the face looks up).</summary>
        public float Tilt;

        public ArmJoints(float shoulder, float lift, float elbow, float screenYaw, float tilt)
        {
            Shoulder = shoulder; Lift = lift; Elbow = elbow; ScreenYaw = screenYaw; Tilt = tilt;
        }

        /// <summary>Each joint the short way round (the lift straight).</summary>
        public static ArmJoints Lerp(ArmJoints a, ArmJoints b, float t) => new ArmJoints(
            Mathf.LerpAngle(a.Shoulder, b.Shoulder, t),
            Mathf.Lerp(a.Lift, b.Lift, t),
            Mathf.LerpAngle(a.Elbow, b.Elbow, t),
            Mathf.LerpAngle(a.ScreenYaw, b.ScreenYaw, t),
            Mathf.Lerp(a.Tilt, b.Tilt, t));

        public bool IsFinite =>
            Finite(Shoulder) && Finite(Lift) && Finite(Elbow) && Finite(ScreenYaw) && Finite(Tilt);

        static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);

        public override string ToString() => $"({Shoulder:F1}, lift {Lift:F1}, {Elbow:F1}, {ScreenYaw:F1}, {Tilt:F1})";
    }

    /// <summary>
    /// The settings screen's free arm (design 12.1): where the joints go to put the held point of the screen
    /// at the hand, with the face toward the pilot's eye. Positions are in the bracket's frame: the shoulder
    /// hinge at the origin, +Y up, links along +Z at rest. The upper link is a parallelogram: lifting it
    /// raises the elbow on a circle (its reach across the floor shrinks as cos of the lift) and keeps the
    /// forearm level. The solve: the lift from the wrist's height, then the swivel and the forearm by
    /// two-link IK across the floor (the elbow always on the same side, the one the stowed and deployed
    /// poses use, away from the wall), a wrist beyond reach pulled to the edge of reach; then the screen's
    /// yaw and tilt aim the face at the eye within their limits. The aim moves the held point, so the two
    /// steps go round a few times.
    /// </summary>
    public sealed class FreeArm
    {
        const int Iterations = 16;
        const float Margin = 1e-4f;   // keeps the planar links off dead straight and dead folded

        readonly float _upper, _fore, _maxLift;
        readonly Vector2 _yaw, _tilt;

        /// <summary>The screen's hinge, in the yoke's frame (after the yoke's yaw).</summary>
        public Vector3 ScreenPivot;
        /// <summary>The point that must land on the hand, in the screen's frame (after its yaw and tilt).</summary>
        public Vector3 HandleOffset;
        /// <summary>The middle of the face, in the screen's frame: what aims at the eye. The face looks along the screen's -Z.</summary>
        public Vector3 FaceCentre;

        /// <param name="upper">Shoulder to elbow (the lift bar's pin to pin), metres.</param>
        /// <param name="fore">Elbow to the yoke's swivel, metres.</param>
        /// <param name="maxLiftDeg">The parallelogram's highest lift; 0 for an arm with none.</param>
        /// <param name="yokeYawLimits">The screen's yaw, min and max, degrees, relative to the forearm.</param>
        /// <param name="tiltLimits">The screen's tilt, min and max, degrees.</param>
        public FreeArm(float upper, float fore, float maxLiftDeg, Vector2 yokeYawLimits, Vector2 tiltLimits)
        {
            if (!(upper > 0f) || !(fore > 0f)) throw new ArgumentException("links must have length");
            _upper = upper;
            _fore = fore;
            _maxLift = Mathf.Clamp(maxLiftDeg, 0f, 89f);
            _yaw = yokeYawLimits;
            _tilt = tiltLimits;
        }

        public float MaxLift => _maxLift;

        static Quaternion Yaw(float deg) => Quaternion.Euler(0f, deg, 0f);
        static Quaternion Pitch(float deg) => Quaternion.Euler(deg, 0f, 0f);

        /// <summary>The forearm's pin, bracket frame.</summary>
        public Vector3 ElbowAt(ArmJoints j)
        {
            float l = j.Lift * Mathf.Deg2Rad;
            return Yaw(j.Shoulder) * new Vector3(0f, _upper * Mathf.Sin(l), _upper * Mathf.Cos(l));
        }

        /// <summary>The yoke's swivel, bracket frame.</summary>
        public Vector3 WristAt(ArmJoints j) => ElbowAt(j) + Yaw(j.Shoulder + j.Elbow) * new Vector3(0f, 0f, _fore);

        /// <summary>The screen's turn in the bracket's frame.</summary>
        public static Quaternion ScreenTurn(ArmJoints j) => Yaw(j.Shoulder + j.Elbow + j.ScreenYaw) * Pitch(j.Tilt);

        /// <summary>The held point, bracket frame.</summary>
        public Vector3 GripAt(ArmJoints j) =>
            WristAt(j) + Yaw(j.Shoulder + j.Elbow + j.ScreenYaw) * ScreenPivot + ScreenTurn(j) * HandleOffset;

        /// <summary>The face's middle, bracket frame.</summary>
        public Vector3 CentreAt(ArmJoints j) =>
            WristAt(j) + Yaw(j.Shoulder + j.Elbow + j.ScreenYaw) * ScreenPivot + ScreenTurn(j) * FaceCentre;

        /// <summary>The way the face looks, bracket frame.</summary>
        public static Vector3 FaceAt(ArmJoints j) => ScreenTurn(j) * Vector3.back;

        /// <summary>
        /// The joints that put the held point at <paramref name="gripTarget"/> (or as near as the arm reaches)
        /// with the face toward <paramref name="eye"/>, starting from <paramref name="from"/>. The aim turns at
        /// most <paramref name="maxAimStep"/> degrees from <paramref name="from"/>'s (yaw and tilt each); a
        /// non-finite eye keeps <paramref name="from"/>'s aim. A non-finite target changes nothing.
        /// </summary>
        public ArmJoints Solve(Vector3 gripTarget, Vector3 eye, ArmJoints from, float maxAimStep = 360f)
        {
            if (!Finite(gripTarget) || !from.IsFinite) return from;
            bool aim = Finite(eye) && maxAimStep > 0f;
            float yaw0 = from.Shoulder + from.Elbow + from.ScreenYaw, tilt0 = from.Tilt;
            float step = float.IsNaN(maxAimStep) ? 0f : Mathf.Max(0f, maxAimStep);

            var j = from;
            float yaw = yaw0, tilt = tilt0;   // the screen's aim in the bracket's frame
            if (aim) Aim(eye - gripTarget, yaw0, tilt0, step, ref yaw, ref tilt);   // a first guess: the face near the hand
            for (int i = 0; i < Iterations; i++)
            {
                Quaternion turn = Yaw(yaw) * Pitch(tilt);
                Vector3 wrist = gripTarget - Yaw(yaw) * ScreenPivot - turn * HandleOffset;
                PlaceWrist(ref j, wrist);

                if (aim) Aim(eye - (WristAt(j) + Yaw(yaw) * ScreenPivot + turn * FaceCentre), yaw0, tilt0, step, ref yaw, ref tilt);

                // The limits are the yoke's, relative to the forearm.
                j.ScreenYaw = ClampAngle(yaw - (j.Shoulder + j.Elbow), _yaw.x, _yaw.y, from.ScreenYaw);
                j.Tilt = Mathf.Clamp(tilt, _tilt.x, _tilt.y);
                yaw = j.Shoulder + j.Elbow + j.ScreenYaw;
                tilt = j.Tilt;
            }

            return j;
        }

        // The aim whose face looks along d (toward the eye), no more than `step` from (yaw0, tilt0).
        static void Aim(Vector3 d, float yaw0, float tilt0, float step, ref float yaw, ref float tilt)
        {
            float len = d.magnitude;
            if (!(len > 1e-4f)) return;
            float wantYaw = Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg;
            float wantTilt = Mathf.Asin(Mathf.Clamp(d.y / len, -1f, 1f)) * Mathf.Rad2Deg;
            yaw = yaw0 + Mathf.Clamp(Mathf.DeltaAngle(yaw0, wantYaw), -step, step);
            tilt = tilt0 + Mathf.Clamp(wantTilt - tilt0, -step, step);
        }

        // The lift from the wrist's height, then the swivel and forearm across the floor.
        void PlaceWrist(ref ArmJoints j, Vector3 wrist)
        {
            float sinLift = Mathf.Clamp(wrist.y / _upper, 0f, Mathf.Sin(_maxLift * Mathf.Deg2Rad));
            float lift = Mathf.Asin(sinLift);
            float a = _upper * Mathf.Cos(lift), b = _fore;

            float d = new Vector2(wrist.x, wrist.z).magnitude;
            float theta;
            if (d > 1e-5f) theta = Mathf.Atan2(wrist.x, wrist.z) * Mathf.Rad2Deg;
            else
            {
                Vector3 w = WristAt(j);   // on the shoulder's axis: keep the way it was
                theta = Mathf.Atan2(w.x, w.z) * Mathf.Rad2Deg;
            }

            d = Mathf.Clamp(d, Mathf.Abs(a - b) + Margin, a + b - Margin);
            float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            float shoulder = theta + Mathf.Acos(cosA) * Mathf.Rad2Deg;   // + : the elbow's side (cross(wrist, elbow).y > 0)

            float s = shoulder * Mathf.Deg2Rad, t = theta * Mathf.Deg2Rad;
            float fx = d * Mathf.Sin(t) - a * Mathf.Sin(s), fz = d * Mathf.Cos(t) - a * Mathf.Cos(s);
            float foreYaw = Mathf.Atan2(fx, fz) * Mathf.Rad2Deg;

            j.Shoulder = Mathf.DeltaAngle(0f, shoulder);
            j.Lift = lift * Mathf.Rad2Deg;
            j.Elbow = Mathf.DeltaAngle(0f, foreYaw - shoulder);
        }

        // An angle into [min, max] (degrees), wrapped first; outside, the limit the joint would stop at turning
        // the short way from where it is now (`current`): never a spin round to the other limit.
        static float ClampAngle(float a, float min, float max, float current)
        {
            a = Mathf.DeltaAngle(0f, a);
            if (a >= min && a <= max) return a;
            float c = Mathf.Clamp(Mathf.DeltaAngle(0f, current), min, max);
            return Mathf.DeltaAngle(c, a) >= 0f ? max : min;
        }

        static bool Finite(Vector3 v) =>
            !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
              float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
    }
}
