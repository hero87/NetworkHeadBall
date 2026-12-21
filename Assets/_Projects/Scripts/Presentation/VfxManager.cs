using UnityEngine;
using UnityEngine.Rendering;

namespace NetworkHeadBall.Presentation
{
    /// <summary>
    /// Zero-GC pooled sprite VFX burst manager utilizing all provided Effect.png sprite slices.
    /// Automatically disabled on headless dedicated servers.
    /// </summary>
    public class VfxManager : MonoBehaviour
    {
        public static VfxManager Instance { get; private set; }

        [Header("Effect Sprites")]
        [SerializeField] private Sprite _impactStarburst;
        [SerializeField] private Sprite _impactRing;
        [SerializeField] private Sprite _speedSmoke;
        [SerializeField] private Sprite _landingDust;
        [SerializeField] private Sprite _flameBlue;
        [SerializeField] private Sprite _flameOrange;
        [SerializeField] private Sprite _confetti;
        [SerializeField] private Sprite _starShower;
        [SerializeField] private Sprite _kickSwoosh;

        [Header("Pool")]
        [SerializeField] private int _poolSize = 40;

        public Sprite FlameBlueSprite => _flameBlue;
        public Sprite FlameOrangeSprite => _flameOrange;

        private struct ActiveVfx
        {
            public GameObject Go;
            public Transform Transform;
            public SpriteRenderer Renderer;
            public bool InUse;
            public float Age;
            public float Duration;
            public Vector3 StartScale;
            public Vector3 EndScale;
            public Vector3 Velocity;
            public float AngularVelocity;
            public Color StartColor;
            public Color EndColor;
        }

        private ActiveVfx[] _pool;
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
            if (_isHeadless)
                return;

            _pool = new ActiveVfx[_poolSize];
            for (int i = 0; i < _poolSize; i++)
            {
                var go = new GameObject($"PooledVfx_{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 25;
                go.SetActive(false);

                _pool[i] = new ActiveVfx
                {
                    Go = go,
                    Transform = go.transform,
                    Renderer = sr,
                    InUse = false
                };
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void SetSprites(
            Sprite starburst,
            Sprite ring,
            Sprite speedSmoke,
            Sprite landingDust,
            Sprite flameBlue,
            Sprite flameOrange,
            Sprite confetti,
            Sprite starShower,
            Sprite kickSwoosh)
        {
            _impactStarburst = starburst;
            _impactRing = ring;
            _speedSmoke = speedSmoke;
            _landingDust = landingDust;
            _flameBlue = flameBlue;
            _flameOrange = flameOrange;
            _confetti = confetti;
            _starShower = starShower;
            _kickSwoosh = kickSwoosh;
        }

        private void Update()
        {
            if (_isHeadless || _pool == null)
                return;

            float dt = Time.deltaTime;
            for (int i = 0; i < _pool.Length; i++)
            {
                if (!_pool[i].InUse)
                    continue;

                ref ActiveVfx item = ref _pool[i];
                item.Age += dt;
                float t = Mathf.Clamp01(item.Age / item.Duration);
                if (t >= 1f)
                {
                    item.InUse = false;
                    item.Go.SetActive(false);
                    continue;
                }

                // Ease-out quad for snappy arcade feel
                float easeOut = 1f - (1f - t) * (1f - t);
                item.Transform.position += item.Velocity * dt;
                item.Velocity *= Mathf.Max(0f, 1f - 3.5f * dt);
                item.Transform.Rotate(0f, 0f, item.AngularVelocity * dt);
                item.Transform.localScale = Vector3.LerpUnclamped(item.StartScale, item.EndScale, easeOut);
                item.Renderer.color = Color.Lerp(item.StartColor, item.EndColor, t);
            }
        }

        private void SpawnSprite(
            Sprite sprite,
            Vector3 position,
            float rotationZ,
            Vector3 startScale,
            Vector3 endScale,
            Vector3 velocity,
            float angularVel,
            float duration,
            Color startColor,
            Color endColor,
            int sortingOrder = 25,
            bool flipX = false)
        {
            if (_isHeadless || _pool == null || sprite == null)
                return;

            int index = -1;
            for (int i = 0; i < _pool.Length; i++)
            {
                if (!_pool[i].InUse)
                {
                    index = i;
                    break;
                }
            }

            // Steal oldest if full
            if (index == -1)
            {
                float maxAge = -1f;
                for (int i = 0; i < _pool.Length; i++)
                {
                    if (_pool[i].Age > maxAge)
                    {
                        maxAge = _pool[i].Age;
                        index = i;
                    }
                }
            }

            if (index == -1)
                return;

            ref ActiveVfx item = ref _pool[index];
            item.InUse = true;
            item.Age = 0f;
            item.Duration = Mathf.Max(0.05f, duration);
            item.StartScale = startScale;
            item.EndScale = endScale;
            item.Velocity = velocity;
            item.AngularVelocity = angularVel;
            item.StartColor = startColor;
            item.EndColor = endColor;

            item.Transform.position = position;
            item.Transform.rotation = Quaternion.Euler(0f, 0f, rotationZ);
            item.Transform.localScale = startScale;
            item.Renderer.sprite = sprite;
            item.Renderer.flipX = flipX;
            item.Renderer.sortingOrder = sortingOrder;
            item.Renderer.color = startColor;
            item.Go.SetActive(true);
        }

        public void SpawnKickImpact(Vector2 position, bool isPowerShot)
        {
            float scaleMult = isPowerShot ? 1.35f : 0.95f;
            SpawnSprite(
                _impactStarburst,
                new Vector3(position.x, position.y, 0f),
                Random.Range(0f, 360f),
                Vector3.one * (0.08f * scaleMult),
                Vector3.one * (0.28f * scaleMult),
                Vector3.zero,
                isPowerShot ? 180f : 90f,
                0.24f,
                Color.white,
                new Color(1f, 1f, 1f, 0f),
                28);

            if (isPowerShot)
            {
                SpawnSprite(
                    _impactRing,
                    new Vector3(position.x, position.y, 0f),
                    Random.Range(0f, 360f),
                    Vector3.one * 0.10f,
                    Vector3.one * 0.42f,
                    Vector3.zero,
                    -60f,
                    0.30f,
                    new Color(1f, 1f, 1f, 0.9f),
                    new Color(1f, 1f, 1f, 0f),
                    27);
            }
        }

        public void SpawnBallBounce(Vector2 position, float impactSpeed)
        {
            float strength = Mathf.Clamp01(impactSpeed / 14f);
            SpawnSprite(
                _impactRing,
                new Vector3(position.x, position.y, 0f),
                Random.Range(0f, 360f),
                Vector3.one * (0.06f + 0.04f * strength),
                Vector3.one * (0.16f + 0.10f * strength),
                Vector3.zero,
                40f,
                0.20f,
                new Color(1f, 1f, 1f, 0.55f + 0.35f * strength),
                new Color(1f, 1f, 1f, 0f),
                24);
        }

        public void SpawnKickSwoosh(Vector2 position, int facingSign)
        {
            Vector3 offset = new Vector3(facingSign * 0.55f, -0.15f, 0f);
            SpawnSprite(
                _kickSwoosh,
                new Vector3(position.x, position.y, 0f) + offset,
                facingSign > 0 ? -10f : 10f,
                new Vector3(0.18f, 0.18f, 1f),
                new Vector3(0.32f, 0.32f, 1f),
                new Vector3(facingSign * 1.4f, 0.5f, 0f),
                facingSign * 85f,
                0.18f,
                new Color(1f, 1f, 1f, 0.92f),
                new Color(1f, 1f, 1f, 0f),
                26,
                flipX: facingSign < 0);
        }

        public void SpawnLandingDust(Vector2 feetPosition, float intensity = 1f)
        {
            float s = Mathf.Clamp(intensity, 0.6f, 1.4f);
            SpawnSprite(
                _landingDust,
                new Vector3(feetPosition.x, feetPosition.y + 0.15f, 0f),
                0f,
                new Vector3(0.14f * s, 0.10f * s, 1f),
                new Vector3(0.32f * s, 0.22f * s, 1f),
                new Vector3(0f, 0.25f, 0f),
                0f,
                0.32f,
                new Color(1f, 1f, 1f, 0.85f),
                new Color(1f, 1f, 1f, 0f),
                22);
        }

        public void SpawnRunDust(Vector2 feetPosition, int moveDir)
        {
            SpawnSprite(
                _speedSmoke,
                new Vector3(feetPosition.x - moveDir * 0.35f, feetPosition.y + 0.12f, 0f),
                0f,
                new Vector3(0.10f, 0.10f, 1f),
                new Vector3(0.20f, 0.18f, 1f),
                new Vector3(-moveDir * 1.2f, 0.35f, 0f),
                0f,
                0.28f,
                new Color(1f, 1f, 1f, 0.68f),
                new Color(1f, 1f, 1f, 0f),
                21,
                flipX: moveDir < 0);
        }

        public void SpawnGoalCelebration(Vector2 goalPosition, Color teamAccent)
        {
            // Big starburst & ring at goal mouth
            SpawnSprite(
                _impactStarburst,
                new Vector3(goalPosition.x, goalPosition.y, 0f),
                0f,
                Vector3.one * 0.15f,
                Vector3.one * 0.72f,
                Vector3.zero,
                120f,
                0.55f,
                Color.white,
                new Color(1f, 1f, 1f, 0f),
                32);

            SpawnSprite(
                _impactRing,
                new Vector3(goalPosition.x, goalPosition.y, 0f),
                0f,
                Vector3.one * 0.15f,
                Vector3.one * 0.90f,
                Vector3.zero,
                -45f,
                0.55f,
                teamAccent,
                new Color(teamAccent.r, teamAccent.g, teamAccent.b, 0f),
                31);

            // Multi-burst confetti across the pitch!
            Vector3[] confettiSpots =
            {
                new Vector3(goalPosition.x * 0.75f, 0.8f, 0f),
                new Vector3(0f, 1.5f, 0f),
                new Vector3(-3.2f, 1.1f, 0f),
                new Vector3(3.2f, 1.1f, 0f)
            };

            for (int i = 0; i < confettiSpots.Length; i++)
            {
                SpawnSprite(
                    _confetti,
                    confettiSpots[i],
                    Random.Range(-15f, 15f),
                    Vector3.one * 0.25f,
                    Vector3.one * 0.85f,
                    new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.5f, 1.6f), 0f),
                    Random.Range(-25f, 25f),
                    1.35f,
                    Color.white,
                    new Color(1f, 1f, 1f, 0f),
                    33);
            }

            // Golden star shower
            SpawnSprite(
                _starShower,
                new Vector3(0f, 0.4f, 0f),
                0f,
                Vector3.one * 0.22f,
                Vector3.one * 0.78f,
                new Vector3(0f, 1.1f, 0f),
                0f,
                1.1f,
                Color.white,
                new Color(1f, 1f, 1f, 0f),
                34);
        }

        public void SpawnVictoryShower()
        {
            for (int i = -2; i <= 2; i++)
            {
                SpawnSprite(
                    _confetti,
                    new Vector3(i * 2.8f, 1.8f, 0f),
                    Random.Range(-20f, 20f),
                    Vector3.one * 0.30f,
                    Vector3.one * 0.95f,
                    new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(-0.4f, 0.6f), 0f),
                    Random.Range(-20f, 20f),
                    1.8f,
                    Color.white,
                    new Color(1f, 1f, 1f, 0f),
                    35);

                SpawnSprite(
                    _starShower,
                    new Vector3(i * 2.4f, 0.2f, 0f),
                    0f,
                    Vector3.one * 0.20f,
                    Vector3.one * 0.65f,
                    new Vector3(0f, 1.2f, 0f),
                    0f,
                    1.4f,
                    Color.white,
                    new Color(1f, 1f, 1f, 0f),
                    34);
            }
        }
    }
}
