using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NetworkHeadBall.Input
{
    /// <summary>
    /// Responsive touch/pointer button for mobile controls with immediate press/release events
    /// and subtle tactile scale feedback.
    /// </summary>
    public class MobileHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private float _pressedScale = 0.90f;
        [SerializeField] private float _scaleSpeed = 24f;

        public event Action<bool> OnStateChanged;
        public event Action OnPressed;

        private bool _isHeld;
        private Vector3 _baseScale = Vector3.one;

        private void Awake()
        {
            _baseScale = transform.localScale;
        }

        private void Update()
        {
            Vector3 target = _isHeld ? _baseScale * _pressedScale : _baseScale;
            transform.localScale = Vector3.Lerp(transform.localScale, target, Mathf.Clamp01(Time.unscaledDeltaTime * _scaleSpeed));
        }

        private void OnDisable()
        {
            if (_isHeld)
            {
                _isHeld = false;
                OnStateChanged?.Invoke(false);
            }
            transform.localScale = _baseScale;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!_isHeld)
            {
                _isHeld = true;
                OnStateChanged?.Invoke(true);
                OnPressed?.Invoke();
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_isHeld)
            {
                _isHeld = false;
                OnStateChanged?.Invoke(false);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_isHeld)
            {
                _isHeld = false;
                OnStateChanged?.Invoke(false);
            }
        }
    }
}
