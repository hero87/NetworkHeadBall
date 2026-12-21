using HeadBall.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HeadBall.UI
{
    /// <summary>Gives a button a physical press and a click sound.</summary>
    [DisallowMultipleComponent]
    public sealed class PressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private AudioDirector _audio;
        [SerializeField] private Selectable _selectable;
        [SerializeField] private float _pressedScale = 0.93f;

        private float _scale = 1f;
        private float _target = 1f;

        private void Update()
        {
            if (Mathf.Approximately(_scale, _target)) return;
            _scale = Mathf.MoveTowards(_scale, _target, Time.unscaledDeltaTime * 1.4f);
            transform.localScale = new Vector3(_scale, _scale, 1f);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_selectable != null && !_selectable.IsInteractable()) return;
            _target = _pressedScale;
            _audio.Play(SoundId.ButtonClick, 0.8f);
        }

        public void OnPointerUp(PointerEventData eventData) => _target = 1f;
        public void OnPointerExit(PointerEventData eventData) => _target = 1f;
    }
}
