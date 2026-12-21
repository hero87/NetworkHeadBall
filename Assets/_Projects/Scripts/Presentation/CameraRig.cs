using UnityEngine;

namespace HeadBall.Presentation
{
    /// <summary>
    /// Always shows the whole pitch, whatever the aspect ratio, and adds restrained shake and zoom.
    /// Offsets stay within the overscan of the background, so its edges are never visible.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        [SerializeField] private Transform _background;
        [SerializeField] private Vector2 _backgroundSize = new Vector2(27.2f, 15.3f);
        [Tooltip("Visible width in world units.")]
        [SerializeField] private float _visibleWidth = 19.2f;
        [Tooltip("Very wide screens show more of the stadium at the sides instead of cutting off high balls.")]
        [SerializeField] private float _minimumVisibleHeight = 10.2f;
        [Tooltip("World height of the bottom screen edge. Leaves room for touch buttons below the pitch.")]
        [SerializeField] private float _bottom = -1.95f;
        [SerializeField] private float _overscan = 1.05f;

        [Header("Shake")]
        [SerializeField] private float _maximumOffset = 0.2f;
        [SerializeField] private float _maximumAngle = 0.5f;
        [SerializeField] private float _recovery = 2.4f;

        private Camera _camera;
        private float _trauma;
        private float _zoom;
        private int _screenWidth, _screenHeight;
        private Vector3 _restPosition;
        private float _restSize;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            Fit();
        }

        /// <param name="amount">0 to 1. Adds up, the effect grows with the square.</param>
        public void Shake(float amount) => _trauma = Mathf.Clamp01(_trauma + amount);

        /// <summary>Short push towards the action.</summary>
        public void Punch(float amount) => _zoom = Mathf.Max(_zoom, amount);

        private void LateUpdate()
        {
            if (Screen.width != _screenWidth || Screen.height != _screenHeight) Fit();

            _trauma = Mathf.Max(0f, _trauma - _recovery * Time.deltaTime);
            _zoom = Mathf.Lerp(_zoom, 0f, 1f - Mathf.Exp(-5f * Time.deltaTime));

            float strength = _trauma * _trauma;
            float time = Time.time * 28f;
            float x = (Mathf.PerlinNoise(time, 0.3f) - 0.5f) * 2f * _maximumOffset * strength;
            float y = (Mathf.PerlinNoise(0.7f, time) - 0.5f) * 2f * _maximumOffset * strength;
            float angle = (Mathf.PerlinNoise(time, time) - 0.5f) * 2f * _maximumAngle * strength;

            transform.position = _restPosition + new Vector3(x, y, 0f);
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
            _camera.orthographicSize = _restSize * (1f - _zoom);
        }

        private void Fit()
        {
            _screenWidth = Screen.width;
            _screenHeight = Mathf.Max(Screen.height, 1);
            float aspect = (float)_screenWidth / _screenHeight;
            _restSize = Mathf.Max(_visibleWidth / aspect, _minimumVisibleHeight) * 0.5f;
            _restPosition = new Vector3(0f, _bottom + _restSize, -10f);

            float scale = Mathf.Max(_restSize * 2f * aspect / _backgroundSize.x, _restSize * 2f / _backgroundSize.y) * _overscan;
            _background.localScale = new Vector3(scale, scale, 1f);
            // Anchored at the bottom so that the painted grass lines up with the simulated ground.
            float margin = (_overscan - 1f) * 0.5f * _backgroundSize.y * scale;
            _background.position = new Vector3(0f, _bottom - margin + _backgroundSize.y * scale * 0.5f, 0f);
        }
    }
}
