using UnityEngine;

namespace HeadBall.Simulation
{
    /// <summary>Geometry helpers shared by ball and player collision. Pure functions, no engine physics.</summary>
    internal static class BallCollision
    {
        private const float Epsilon = 1e-6f;

        public static Vector2 ClosestPointOnSegment(Vector2 a, Vector2 b, Vector2 point)
        {
            Vector2 ab = b - a;
            float lengthSqr = ab.x * ab.x + ab.y * ab.y;
            if (lengthSqr < Epsilon) return a;
            float t = ((point.x - a.x) * ab.x + (point.y - a.y) * ab.y) / lengthSqr;
            return a + ab * Mathf.Clamp01(t);
        }

        /// <summary>
        /// Moves a circle out of a capsule. Returns the contact normal pointing from the capsule to the circle.
        /// </summary>
        public static bool Separate(ref Vector2 centre, float radius, Vector2 a, Vector2 b, float capsuleRadius, Vector2 fallbackNormal, out Vector2 normal)
        {
            Vector2 closest = ClosestPointOnSegment(a, b, centre);
            Vector2 delta = centre - closest;
            float minimum = radius + capsuleRadius;
            float distanceSqr = delta.x * delta.x + delta.y * delta.y;
            if (distanceSqr >= minimum * minimum)
            {
                normal = default;
                return false;
            }

            float distance = Mathf.Sqrt(distanceSqr);
            normal = distance > 1e-4f ? delta / distance : fallbackNormal;
            centre = closest + normal * minimum;
            return true;
        }

        /// <summary>
        /// Reflects <paramref name="velocity"/> off a surface moving with <paramref name="surfaceVelocity"/>.
        /// Returns the approach speed, or 0 when the two were already separating.
        /// </summary>
        public static float Reflect(ref Vector2 velocity, Vector2 surfaceVelocity, Vector2 normal, float bounce, float minimumSeparation)
        {
            Vector2 relative = velocity - surfaceVelocity;
            float approach = -(relative.x * normal.x + relative.y * normal.y);
            if (approach <= 0f) return 0f;

            float separation = Mathf.Max(approach * bounce, minimumSeparation);
            velocity += normal * (approach + separation);
            return approach;
        }
    }
}
