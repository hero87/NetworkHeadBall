using UnityEngine;

namespace HeadBall.UI
{
    /// <summary>Fades and scales a group of UI elements in and out. Hidden panels neither render nor take input.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class UiPanel : MonoBehaviour
    {
        [SerializeField] private bool _visibleAtStart;
        [SerializeField, Min(0.01f)] private float _duration = 0.22f;
        [SerializeField] private float _hiddenScale = 0.92f;

        private CanvasGroup _group;
        private Canvas _canvas;
        private float _progress;
        private bool _initialized;

        public bool IsVisible { get; private set; }

        private void Awake() => Initialize();

        private void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            _group = GetComponent<CanvasGroup>();
            _canvas = GetComponent<Canvas>();
            IsVisible = _visibleAtStart;
            _progress = IsVisible ? 1f : 0f;
            Apply();
        }

        public void SetVisible(bool visible)
        {
            Initialize();
            if (IsVisible == visible) return;
            IsVisible = visible;
            _group.interactable = visible;
            _group.blocksRaycasts = visible;
            enabled = true;
        }

        private void Update()
        {
            float target = IsVisible ? 1f : 0f;
            _progress = Mathf.MoveTowards(_progress, target, Time.unscaledDeltaTime / _duration);
            Apply();
            // Stop updating once the transition is over.
            if (Mathf.Approximately(_progress, target)) enabled = false;
        }

        private void Apply()
        {
            float eased = Mathf.SmoothStep(0f, 1f, _progress);
            _group.alpha = eased;
            _group.interactable = IsVisible;
            _group.blocksRaycasts = IsVisible;
            if (_canvas != null) _canvas.enabled = _progress > 0f;
            float scale = Mathf.Lerp(_hiddenScale, 1f, eased);
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
