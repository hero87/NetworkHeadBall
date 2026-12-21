using System;
using UnityEngine;

namespace HeadBall.Presentation
{
    public enum EffectType : byte
    {
        KickImpact,
        PowerImpact,
        HeaderRing,
        KickSwoosh,
        JumpDust,
        LandDust,
        RunSmoke,
        BallDust,
        WallRing,
        GoalStars,
        GoalConfetti
    }

    /// <summary>Plays short sprite effects from a fixed pool. Nothing is instantiated during a match.</summary>
    [DisallowMultipleComponent]
    public sealed class EffectPlayer : MonoBehaviour
    {
        [Serializable]
        public sealed class Definition
        {
            public EffectType Type;
            public Sprite Sprite;
            public Color Color = Color.white;
            [Min(0.05f)] public float Duration = 0.3f;
            public float StartScale = 0.1f;
            public float EndScale = 0.3f;
            [Tooltip("Fraction of the duration after which the effect starts to fade.")]
            [Range(0f, 1f)] public float FadeStart = 0.4f;
            public float Rise;
            public int SortingOrder = 40;
        }

        private struct Instance
        {
            public SpriteRenderer Renderer;
            public Definition Definition;
            public Vector3 Origin;
            public Vector2 Mirror;
            public float Scale;
            public float Age;
        }

        [SerializeField] private Definition[] _definitions;
        [SerializeField, Range(4, 64)] private int _poolSize = 24;
        [SerializeField] private Material _material;
        [SerializeField] private ParticleSystem _confetti;

        private Instance[] _instances;
        private Definition[] _lookup;
        private int _next;

        private void Awake()
        {
            _lookup = new Definition[Enum.GetValues(typeof(EffectType)).Length];
            foreach (Definition definition in _definitions) _lookup[(int)definition.Type] = definition;

            _instances = new Instance[_poolSize];
            for (int i = 0; i < _poolSize; i++)
            {
                var child = new GameObject("Effect");
                child.transform.SetParent(transform, false);
                var spriteRenderer = child.AddComponent<SpriteRenderer>();
                spriteRenderer.sharedMaterial = _material;
                spriteRenderer.enabled = false;
                _instances[i].Renderer = spriteRenderer;
            }
        }

        public void Play(EffectType type, Vector2 position, float angle = 0f, float scale = 1f, bool mirrorX = false)
        {
            Definition definition = _lookup[(int)type];
            if (definition == null) return;

            // The oldest effect is recycled when the pool is exhausted.
            ref Instance instance = ref _instances[_next];
            _next = (_next + 1) % _instances.Length;

            instance.Definition = definition;
            instance.Origin = position;
            instance.Scale = scale;
            instance.Mirror = new Vector2(mirrorX ? -1f : 1f, 1f);
            instance.Age = 0f;
            instance.Renderer.sprite = definition.Sprite;
            instance.Renderer.sortingOrder = definition.SortingOrder;
            instance.Renderer.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            instance.Renderer.enabled = true;
            Show(ref instance);
        }

        public void Confetti(Vector2 position, int count)
        {
            _confetti.transform.position = position;
            _confetti.Emit(count);
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            for (int i = 0; i < _instances.Length; i++)
            {
                ref Instance instance = ref _instances[i];
                if (instance.Definition == null) continue;

                instance.Age += deltaTime;
                if (instance.Age >= instance.Definition.Duration)
                {
                    instance.Definition = null;
                    instance.Renderer.enabled = false;
                    continue;
                }

                Show(ref instance);
            }
        }

        private static void Show(ref Instance instance)
        {
            Definition definition = instance.Definition;
            float progress = instance.Age / definition.Duration;
            float eased = 1f - (1f - progress) * (1f - progress) * (1f - progress);
            float size = Mathf.LerpUnclamped(definition.StartScale, definition.EndScale, eased) * instance.Scale;

            Transform target = instance.Renderer.transform;
            target.localScale = new Vector3(size * instance.Mirror.x, size * instance.Mirror.y, 1f);
            target.position = instance.Origin + new Vector3(0f, definition.Rise * eased, 0f);

            Color color = definition.Color;
            color.a *= 1f - Mathf.InverseLerp(definition.FadeStart, 1f, progress);
            instance.Renderer.color = color;
        }
    }
}
