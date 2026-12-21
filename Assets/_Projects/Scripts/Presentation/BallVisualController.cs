using NetworkHeadBall.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace NetworkHeadBall.Presentation
{
    /// <summary>
    /// Visual-only polish controller for the football:
    /// impact squash/stretch, directional blue/orange power-shot flame trail,
    /// impact VFX & audio, and a grounded shadow for crisp aerial depth readability.
    /// </summary>
    public class BallVisualController : MonoBehaviour
    {
        [SerializeField] private BallController _ball;
        [SerializeField] private Transform _ballSpriteTransform;
        [SerializeField] private SpriteRenderer _flameTrailRenderer;
        [SerializeField] private Transform _flameTrailTransform;
        [SerializeField] private Transform _groundShadowTransform;
        [SerializeField] private SpriteRenderer _groundShadowRenderer;
        [SerializeField] private float _baseBallScale = 0.088f;

        private Vector2 _squash = Vector2.one;
        private Vector2 _squashVel;
        private bool _isHeadless;
        private float _flameAlpha;

        private void Awake()
        {
            _isHeadless = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;
            if (_ball == null)
                _ball = GetComponentInParent<BallController>();
        }

        public void SetReferences(
            BallController ball,
            Transform ballSprite,
            SpriteRenderer flameRenderer,
            Transform flameTransform,
            Transform shadowTransform,
            SpriteRenderer shadowRenderer,
            float baseBallScale)
        {
            _ball = ball;
            _ballSpriteTransform = ballSprite;
            _flameTrailRenderer = flameRenderer;
            _flameTrailTransform = flameTransform;
            _groundShadowTransform = shadowTransform;
            _groundShadowRenderer = shadowRenderer;
            _baseBallScale = baseBallScale;
        }

        private void OnEnable()
        {
            if (_ball == null)
                return;

            _ball.OnBallKicked += HandleBallKicked;
            _ball.OnBallBounced += HandleBallBounced;
            _ball.OnBallReset += HandleBallReset;
        }

        private void OnDisable()
        {
            if (_ball == null)
                return;

            _ball.OnBallKicked -= HandleBallKicked;
            _ball.OnBallBounced -= HandleBallBounced;
            _ball.OnBallReset -= HandleBallReset;
        }

        private void HandleBallKicked(Vector2 pos, Vector2 vel, TeamSide team, bool isPowerShot)
        {
            if (_isHeadless)
                return;

            _squash = isPowerShot ? new Vector2(1.30f, 0.76f) : new Vector2(1.20f, 0.84f);
            AudioManager.Instance?.Play(SfxType.Kick, isPowerShot ? 1.0f : 0.85f);
            VfxManager.Instance?.SpawnKickImpact(pos, isPowerShot);
            CameraFeedbackController.Instance?.TriggerKickShake(isPowerShot);
        }

        private void HandleBallBounced(Vector2 contactPos, float impactSpeed)
        {
            if (_isHeadless)
                return;

            float strength = Mathf.Clamp01(impactSpeed / 14f);
            _squash = new Vector2(1f + 0.20f * strength, 1f - 0.16f * strength);
            AudioManager.Instance?.Play(SfxType.BallBounce, 0.35f + 0.65f * strength);
            VfxManager.Instance?.SpawnBallBounce(contactPos, impactSpeed);
        }

        private void HandleBallReset()
        {
            _squash = Vector2.one;
            _flameAlpha = 0f;
            if (_flameTrailRenderer != null)
                _flameTrailRenderer.color = new Color(1f, 1f, 1f, 0f);
        }

        private void LateUpdate()
        {
            if (_isHeadless || _ball == null)
                return;

            float dt = Time.deltaTime;

            // Elastic squash recovery
            _squash.x = Mathf.SmoothDamp(_squash.x, 1f, ref _squashVel.x, 0.08f);
            _squash.y = Mathf.SmoothDamp(_squash.y, 1f, ref _squashVel.y, 0.08f);

            if (_ballSpriteTransform != null)
            {
                _ballSpriteTransform.localScale = new Vector3(
                    _baseBallScale * _squash.x,
                    _baseBallScale * _squash.y,
                    1f);
            }

            // Directional flame trail on fast kicks
            if (_flameTrailRenderer != null && _flameTrailTransform != null)
            {
                Vector2 vel = _ball.CurrentVelocity;
                float speed = vel.magnitude;
                float threshold = _ball.Config != null ? _ball.Config.BallPowerTrailSpeed : 12.5f;
                float targetAlpha = speed >= threshold ? Mathf.Clamp01((speed - threshold) / 6f) * 0.92f : 0f;
                _flameAlpha = Mathf.Lerp(_flameAlpha, targetAlpha, Mathf.Clamp01(dt * 14f));

                if (_flameAlpha > 0.02f && speed > 0.5f)
                {
                    if (VfxManager.Instance != null)
                    {
                        _flameTrailRenderer.sprite = _ball.LastKickTeam == TeamSide.Blue
                            ? VfxManager.Instance.FlameBlueSprite
                            : VfxManager.Instance.FlameOrangeSprite;
                    }

                    // Orient flame sprite (which points right in source texture) along velocity direction
                    float angle = Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg;
                    _flameTrailTransform.rotation = Quaternion.Euler(0f, 0f, angle);
                    _flameTrailTransform.position = transform.position - (Vector3)(vel.normalized * 0.42f);

                    float pulse = 1f + Mathf.Sin(Time.time * 36f) * 0.08f;
                    _flameTrailTransform.localScale = new Vector3(0.24f * pulse, 0.20f * pulse, 1f);
                    _flameTrailRenderer.color = new Color(1f, 1f, 1f, _flameAlpha);
                }
                else
                {
                    _flameTrailRenderer.color = new Color(1f, 1f, 1f, 0f);
                }
            }

            // Ground shadow directly beneath the ball on the grass surface
            if (_groundShadowTransform != null && _groundShadowRenderer != null)
            {
                float heightAboveGround = Mathf.Max(0f, transform.position.y - ArenaBounds.PitchFloorY);
                float factor = Mathf.Clamp01(1f - heightAboveGround / 7.5f);
                _groundShadowTransform.position = new Vector3(transform.position.x, ArenaBounds.PitchFloorY + 0.03f, 0f);
                _groundShadowTransform.rotation = Quaternion.identity;
                _groundShadowTransform.localScale = new Vector3(0.85f * (0.45f + 0.55f * factor), 0.22f * (0.45f + 0.55f * factor), 1f);
                _groundShadowRenderer.color = new Color(0f, 0f, 0f, 0.34f * factor);
            }
        }
    }
}
