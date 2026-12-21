using NetworkHeadBall.Config;
using NetworkHeadBall.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace NetworkHeadBall.Presentation
{
    /// <summary>
    /// Subtle dynamic camera framing, micro-shake on kicks & goals, and brief goal zoom punch.
    /// Keeps both goals cleanly readable at all times.
    /// </summary>
    public class CameraFeedbackController : MonoBehaviour
    {
        public static CameraFeedbackController Instance { get; private set; }

        [SerializeField] private GameConfig _config;
        [SerializeField] private float _baseOrthoSize = 5.4f;
        [SerializeField] private float _shakeDecay = 4.2f;

        private Camera _camera;
        private Vector3 _basePosition;
        private float _trauma;
        private float _zoomOffset;
        private float _zoomVelocity;
        private float _currentFollowX;
        private bool _isHeadless;

        private void Awake()
        {
            Instance = this;
            _camera = GetComponent<Camera>();
            _basePosition = transform.position;
            _isHeadless = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;

            if (_camera != null)
                _camera.orthographicSize = _baseOrthoSize;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void SetConfig(GameConfig config) => _config = config;

        public void AddShake(float intensity)
        {
            if (_isHeadless)
                return;
            _trauma = Mathf.Clamp01(_trauma + intensity);
        }

        public void TriggerGoalPunch()
        {
            if (_isHeadless)
                return;
            float shake = _config != null ? _config.GoalShakeIntensity : 0.38f;
            AddShake(shake);
            _zoomOffset = -0.28f;
        }

        public void TriggerKickShake(bool isPowerShot)
        {
            if (_isHeadless)
                return;
            float baseShake = _config != null ? _config.KickShakeIntensity : 0.14f;
            AddShake(isPowerShot ? baseShake * 1.45f : baseShake * 0.75f);
        }

        private void LateUpdate()
        {
            if (_isHeadless || _camera == null)
                return;

            float dt = Time.deltaTime;

            // Subtle horizontal tracking toward the ball
            float targetFollowX = 0f;
            if (BallController.Instance != null && _config != null)
            {
                targetFollowX = Mathf.Clamp(
                    BallController.Instance.PhysicsPosition.x * _config.CameraFollowStrengthX,
                    -_config.CameraMaxOffsetX,
                    _config.CameraMaxOffsetX);
            }
            _currentFollowX = Mathf.Lerp(_currentFollowX, targetFollowX, Mathf.Clamp01(dt * 4.5f));

            // Damped screen shake
            Vector2 shakeOffset = Vector2.zero;
            if (_trauma > 0.001f)
            {
                float shake = _trauma * _trauma;
                float t = Time.unscaledTime * 42f;
                shakeOffset.x = (Mathf.PerlinNoise(t, 1.3f) * 2f - 1f) * 0.45f * shake;
                shakeOffset.y = (Mathf.PerlinNoise(7.7f, t) * 2f - 1f) * 0.45f * shake;
                _trauma = Mathf.Max(0f, _trauma - _shakeDecay * dt);
            }

            // Smooth goal zoom recovery
            _zoomOffset = Mathf.SmoothDamp(_zoomOffset, 0f, ref _zoomVelocity, 0.25f);
            _camera.orthographicSize = _baseOrthoSize + _zoomOffset;

            transform.position = new Vector3(
                _basePosition.x + _currentFollowX + shakeOffset.x,
                _basePosition.y + shakeOffset.y,
                _basePosition.z);
        }
    }
}
