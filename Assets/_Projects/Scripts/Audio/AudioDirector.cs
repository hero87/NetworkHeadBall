using System;
using UnityEngine;

namespace HeadBall.Audio
{
    public enum SoundId : byte
    {
        BallBounce,
        ButtonClick,
        Countdown,
        Goal,
        Jump,
        Kick,
        Land,
        Victory,
        Whistle
    }

    /// <summary>Plays sound effects through a small, fixed set of voices.</summary>
    [DisallowMultipleComponent]
    public sealed class AudioDirector : MonoBehaviour
    {
        [Serializable]
        public struct Entry
        {
            public SoundId Id;
            public AudioClip Clip;
            [Range(0f, 1f)] public float Volume;
            [Tooltip("The same sound is not repeated within this many seconds.")]
            public float MinimumInterval;
        }

        [SerializeField] private Entry[] _sounds;
        [SerializeField, Range(4, 32)] private int _voices = 12;

        private AudioSource[] _sources;
        private Entry[] _lookup;
        private float[] _lastPlayed;
        private int _next;

        private void Awake()
        {
            int count = Enum.GetValues(typeof(SoundId)).Length;
            _lookup = new Entry[count];
            _lastPlayed = new float[count];
            foreach (Entry entry in _sounds) _lookup[(int)entry.Id] = entry;
            for (int i = 0; i < count; i++) _lastPlayed[i] = float.NegativeInfinity;

            _sources = new AudioSource[_voices];
            for (int i = 0; i < _voices; i++)
            {
                AudioSource source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                _sources[i] = source;
            }
        }

        public void Play(SoundId id, float volume = 1f, float pitchVariation = 0f, float pitch = 1f)
            => PlayDelayed(id, 0f, volume, pitchVariation, pitch);

        public void PlayDelayed(SoundId id, float delay, float volume = 1f, float pitchVariation = 0f, float pitch = 1f)
        {
            Entry entry = _lookup[(int)id];
            if (entry.Clip == null || Time.unscaledTime - _lastPlayed[(int)id] < entry.MinimumInterval) return;
            _lastPlayed[(int)id] = Time.unscaledTime;

            AudioSource source = NextVoice();
            source.clip = entry.Clip;
            source.volume = entry.Volume * volume;
            source.pitch = pitch + UnityEngine.Random.Range(-pitchVariation, pitchVariation);
            if (delay > 0f) source.PlayDelayed(delay);
            else source.Play();
        }

        private AudioSource NextVoice()
        {
            // Prefer a silent voice, otherwise replace the oldest one.
            for (int i = 0; i < _sources.Length; i++)
            {
                AudioSource candidate = _sources[(_next + i) % _sources.Length];
                if (candidate.isPlaying) continue;
                _next = (_next + i + 1) % _sources.Length;
                return candidate;
            }

            AudioSource oldest = _sources[_next];
            _next = (_next + 1) % _sources.Length;
            return oldest;
        }
    }
}
