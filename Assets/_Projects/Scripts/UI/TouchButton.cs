using HeadBall.Input;
using HeadBall.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;

namespace HeadBall.UI
{
    /// <summary>
    /// On-screen gameplay button. Reacts on touch-down, and also when a finger slides onto it, so the direction can be
    /// changed without lifting the thumb.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private PlayerInputCollector _input;
        [SerializeField] private CanvasGroup _group;
        [Tooltip("Reported for as long as the button is held.")]
        [SerializeField] private PlayerButtons _held;
        [Tooltip("Reported once per press.")]
        [SerializeField] private PlayerButtons _pressed;
        [SerializeField] private float _idleAlpha = 0.72f;

        private bool _isDown;
        private float _scale = 1f;

        private void OnDisable() => SetDown(false);

        private void Update()
        {
            float target = _isDown ? 0.88f : 1f;
            if (Mathf.Approximately(_scale, target)) return;
            _scale = Mathf.MoveTowards(_scale, target, Time.unscaledDeltaTime * 2.5f);
            transform.localScale = new Vector3(_scale, _scale, 1f);
        }

        public void OnPointerDown(PointerEventData eventData) => SetDown(true);
        public void OnPointerUp(PointerEventData eventData) => SetDown(false);
        public void OnPointerExit(PointerEventData eventData) => SetDown(false);

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (eventData.eligibleForClick || eventData.dragging) SetDown(true);
        }

        private void SetDown(bool down)
        {
            if (_isDown == down) return;
            _isDown = down;
            _group.alpha = down ? 1f : _idleAlpha;
            _input.SetTouchHeld(_held, down);
            if (down && _pressed != PlayerButtons.None) _input.Press(_pressed);
        }
    }
}
