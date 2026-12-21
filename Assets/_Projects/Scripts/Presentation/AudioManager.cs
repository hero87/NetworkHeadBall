using UnityEngine;
using UnityEngine.Rendering;

namespace NetworkHeadBall.Presentation
{
    public enum SfxType
    {
        Kick,
        BallBounce,
        Jump,
        Landing,
        Goal,
        Countdown,
        Whistle,
        Victory,
        ButtonClick
    }

    /// <summary>
    /// Zero-GC pooled sound effects manager with subtle pitch variation and anti-duplicate cooldowns.
    /// Automatically disabled on headless dedicated servers.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Audio Clips")]
        [SerializeField] private AudioClip _kickClip;
        [SerializeField] private AudioClip _ballBounceClip;
        [SerializeField] private AudioClip _jumpClip;
        [SerializeField] private AudioClip _landingClip;
        [SerializeField] private AudioClip _goalClip;
        [SerializeField] private AudioClip _countdownClip;
        [SerializeField] private AudioClip _whistleClip;
        [SerializeField] private AudioClip _victoryClip;
        [SerializeField] private AudioClip _buttonClickClip;

        [Header("Settings")]
        [SerializeField] private int _poolSize = 12;
        [SerializeField] private float _masterVolume = 0.85f;

        private AudioSource[] _sources;
        private int _nextSourceIndex;
        private float[] _lastPlayTimes;
        private bool _isHeadless;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _isHeadless = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;
            _lastPlayTimes = new float[16];

            if (_isHeadless)
                return;

            _sources = new AudioSource[_poolSize];
            for (int i = 0; i < _poolSize; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _sources[i] = src;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void SetClips(
            AudioClip kick,
            AudioClip bounce,
            AudioClip jump,
            AudioClip landing,
            AudioClip goal,
            AudioClip countdown,
            AudioClip whistle,
            AudioClip victory,
            AudioClip buttonClick)
        {
            _kickClip = kick;
            _ballBounceClip = bounce;
            _jumpClip = jump;
            _landingClip = landing;
            _goalClip = goal;
            _countdownClip = countdown;
            _whistleClip = whistle;
            _victoryClip = victory;
            _buttonClickClip = buttonClick;
        }

        public void Play(SfxType type, float volumeScale = 1f, float pitchOverride = -1f)
        {
            if (_isHeadless || _sources == null)
                return;

            int typeIndex = (int)type;
            float minInterval = GetMinCooldown(type);
            if (Time.unscaledTime - _lastPlayTimes[typeIndex] < minInterval)
                return;

            AudioClip clip = GetClip(type);
            if (clip == null)
                return;

            _lastPlayTimes[typeIndex] = Time.unscaledTime;

            AudioSource src = _sources[_nextSourceIndex];
            _nextSourceIndex = (_nextSourceIndex + 1) % _sources.Length;

            float pitch = pitchOverride > 0f ? pitchOverride : GetDefaultPitch(type);
            src.pitch = pitch;
            src.volume = Mathf.Clamp01(_masterVolume * volumeScale);
            src.clip = clip;
            src.Play();
        }

        private AudioClip GetClip(SfxType type)
        {
            switch (type)
            {
                case SfxType.Kick: return _kickClip;
                case SfxType.BallBounce: return _ballBounceClip;
                case SfxType.Jump: return _jumpClip;
                case SfxType.Landing: return _landingClip;
                case SfxType.Goal: return _goalClip;
                case SfxType.Countdown: return _countdownClip;
                case SfxType.Whistle: return _whistleClip;
                case SfxType.Victory: return _victoryClip;
                case SfxType.ButtonClick: return _buttonClickClip;
                default: return null;
            }
        }

        private static float GetMinCooldown(SfxType type)
        {
            switch (type)
            {
                case SfxType.BallBounce: return 0.07f;
                case SfxType.Kick: return 0.08f;
                case SfxType.Jump: return 0.10f;
                case SfxType.Landing: return 0.10f;
                case SfxType.Goal: return 0.50f;
                case SfxType.Whistle: return 0.40f;
                case SfxType.Victory: return 0.50f;
                default: return 0.05f;
            }
        }

        private static float GetDefaultPitch(SfxType type)
        {
            switch (type)
            {
                case SfxType.Kick:
                case SfxType.BallBounce:
                case SfxType.Jump:
                case SfxType.Landing:
                    return Random.Range(0.93f, 1.07f);
                default:
                    return 1f;
            }
        }
    }
}
