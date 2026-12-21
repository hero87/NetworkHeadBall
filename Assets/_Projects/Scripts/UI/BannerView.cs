using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HeadBall.UI
{
    /// <summary>Large announcement in the middle of the screen: countdown, GO!, GOAL!</summary>
    [DisallowMultipleComponent]
    public sealed class BannerView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private RectTransform _content;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _subtitle;
        [SerializeField] private Image _ribbon;
        [SerializeField, Min(0.01f)] private float _popDuration = 0.2f;
        [SerializeField, Min(0.01f)] private float _fadeDuration = 0.18f;

        private float _age;
        private float _duration;
        private float _startScale;

        private void Awake() => Hide();

        public void Show(string title, string subtitle, Color color, float duration, bool withRibbon, float startScale = 1.7f)
        {
            _title.text = title;
            _title.color = color;
            _subtitle.text = subtitle;
            _subtitle.enabled = !string.IsNullOrEmpty(subtitle);
            _ribbon.enabled = withRibbon;
            _age = 0f;
            _duration = duration;
            _startScale = startScale;
            enabled = true;
            Apply();
        }

        public void Hide()
        {
            _group.alpha = 0f;
            enabled = false;
        }

        private void Update()
        {
            _age += Time.unscaledDeltaTime;
            if (_age >= _duration) Hide();
            else Apply();
        }

        private void Apply()
        {
            float pop = Mathf.Clamp01(_age / _popDuration);
            // Ease out with a slight overshoot.
            float inverse = pop - 1f;
            float eased = 1f + 2.2f * inverse * inverse * inverse + 1.2f * inverse * inverse;
            float scale = Mathf.LerpUnclamped(_startScale, 1f, eased);
            _content.localScale = new Vector3(scale, scale, 1f);
            _group.alpha = Mathf.Min(Mathf.Clamp01(_age / (_popDuration * 0.5f)), Mathf.Clamp01((_duration - _age) / _fadeDuration));
        }
    }
}
