using HeadBall.Simulation;
using UnityEngine;

namespace HeadBall.Presentation
{
    /// <summary>Rolls, stretches and lights up the football.</summary>
    [DisallowMultipleComponent]
    public sealed class BallView : MonoBehaviour
    {
        [SerializeField] private Transform _stretch;
        [SerializeField] private Transform _spin;
        [SerializeField] private Transform _shadow;
        [SerializeField] private TrailRenderer _trail;
        [SerializeField] private SpriteRenderer _blueFlame;
        [SerializeField] private SpriteRenderer _redFlame;

        [SerializeField] private float _trailMinimumSpeed = 9f;
        [SerializeField] private float _trailFullSpeed = 19f;
        [SerializeField] private Spring _squash = new Spring(620f, 20f);

        private Vector3 _shadowScale;
        private Color _trailColor;
        private float _spinAngle;
        private float _squashAngle;
        private float _flame;
        private bool _flameIsRed;

        private void Awake()
        {
            _shadowScale = _shadow.localScale;
            _trailColor = _trail.startColor;
        }

        public void OnTeleported()
        {
            _trail.Clear();
            _flame = 0f;
        }

        /// <summary>Flattens the ball against a surface.</summary>
        public void Impact(Vector2 normal, float speed)
        {
            _squashAngle = Mathf.Atan2(normal.y, normal.x) * Mathf.Rad2Deg;
            _squash.Kick(-Mathf.Clamp(speed * 0.45f, 1.5f, 8f));
        }

        public void Present(Vector2 position, in BallState ball, float radius, float deltaTime)
        {
            transform.position = position;
            _squash.Advance(deltaTime);

            float speed = ball.Velocity.magnitude;
            _spinAngle = Mathf.Repeat(_spinAngle - ball.Velocity.x / radius * Mathf.Rad2Deg * deltaTime * 0.8f, 360f);

            float travelAngle = Mathf.Atan2(ball.Velocity.y, ball.Velocity.x) * Mathf.Rad2Deg;
            float squash = Mathf.Clamp(_squash.Value, -0.35f, 0.25f);
            bool impacting = Mathf.Abs(squash) > 0.02f;
            float angle = impacting ? _squashAngle : travelAngle;
            float amount = impacting ? squash : Mathf.InverseLerp(8f, 22f, speed) * 0.14f;
            _stretch.localRotation = Quaternion.Euler(0f, 0f, angle);
            _stretch.localScale = new Vector3(1f + amount, 1f - amount * 0.75f, 1f);
            _spin.localRotation = Quaternion.Euler(0f, 0f, _spinAngle - angle);

            float heat = Mathf.InverseLerp(_trailMinimumSpeed, _trailFullSpeed, speed);
            Color color = _trailColor;
            color.a *= heat;
            _trail.startColor = color;

            if (ball.PowerTicks > 0 && ball.LastTouch != TeamSide.None) _flameIsRed = ball.LastTouch == TeamSide.Red;
            _flame = Mathf.MoveTowards(_flame, ball.PowerTicks > 0 ? 1f : 0f, deltaTime * 9f);
            PresentFlame(_blueFlame, !_flameIsRed, travelAngle);
            PresentFlame(_redFlame, _flameIsRed, travelAngle);

            float height = Mathf.Clamp01(position.y / 7f);
            _shadow.position = new Vector3(position.x, 0f, 0f);
            _shadow.localScale = _shadowScale * Mathf.Lerp(1f, 0.45f, height);
        }

        private void PresentFlame(SpriteRenderer flame, bool active, float angle)
        {
            bool visible = active && _flame > 0.01f;
            if (flame.enabled != visible) flame.enabled = visible;
            if (!visible) return;

            float flicker = 1f + Mathf.Sin(Time.time * 47f) * 0.05f;
            Transform pivot = flame.transform.parent;
            pivot.localRotation = Quaternion.Euler(0f, 0f, angle);
            pivot.localScale = new Vector3(Mathf.Lerp(0.5f, 1f, _flame) * flicker, Mathf.Lerp(0.7f, 1f, _flame), 1f);
            flame.color = new Color(1f, 1f, 1f, _flame * 0.92f);
        }
    }
}
