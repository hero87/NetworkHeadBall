using UnityEngine;

namespace HeadBall.Presentation
{
    /// <summary>
    /// Hides prediction corrections. The simulation jumps to the corrected position immediately; the picture starts
    /// from where it was and catches up, so accuracy is never traded for smoothness.
    /// </summary>
    public struct CorrectionSmoother
    {
        private const float SnapDistance = 3.5f;
        private const float IgnoredDistance = 0.0005f;

        public Vector2 Offset { get; private set; }

        public void Clear() => Offset = Vector2.zero;

        /// <param name="shown">Position before the correction.</param>
        /// <param name="corrected">Position after the correction, for the same tick.</param>
        public void Add(Vector2 shown, Vector2 corrected)
        {
            Offset += shown - corrected;
            if (Offset.sqrMagnitude > SnapDistance * SnapDistance) Offset = Vector2.zero;
        }

        public void Advance(float deltaTime, float halfLife)
        {
            Offset *= Mathf.Pow(0.5f, deltaTime / halfLife);
            if (Offset.sqrMagnitude < IgnoredDistance * IgnoredDistance) Offset = Vector2.zero;
        }
    }
}
