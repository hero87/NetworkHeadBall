using NetworkHeadBall.Input;
using UnityEngine;

namespace NetworkHeadBall.UI
{
    public class MobileControlsUI : MonoBehaviour
    {
        [SerializeField] private GameObject _rootPanel;
        [SerializeField] private MobileHoldButton _leftButton;
        [SerializeField] private MobileHoldButton _rightButton;
        [SerializeField] private MobileHoldButton _jumpButton;
        [SerializeField] private MobileHoldButton _kickButton;

        public void SetReferences(
            GameObject rootPanel,
            MobileHoldButton leftBtn,
            MobileHoldButton rightBtn,
            MobileHoldButton jumpBtn,
            MobileHoldButton kickBtn)
        {
            _rootPanel = rootPanel;
            _leftButton = leftBtn;
            _rightButton = rightBtn;
            _jumpButton = jumpBtn;
            _kickButton = kickBtn;
        }

        private void OnEnable()
        {
            if (_leftButton != null) _leftButton.OnStateChanged += HandleLeft;
            if (_rightButton != null) _rightButton.OnStateChanged += HandleRight;
            if (_jumpButton != null) _jumpButton.OnStateChanged += HandleJump;
            if (_kickButton != null) _kickButton.OnPressed += HandleKick;
        }

        private void OnDisable()
        {
            if (_leftButton != null) _leftButton.OnStateChanged -= HandleLeft;
            if (_rightButton != null) _rightButton.OnStateChanged -= HandleRight;
            if (_jumpButton != null) _jumpButton.OnStateChanged -= HandleJump;
            if (_kickButton != null) _kickButton.OnPressed -= HandleKick;
        }

        public void Show()
        {
            if (_rootPanel != null)
                _rootPanel.SetActive(true);
        }

        public void Hide()
        {
            if (_rootPanel != null)
                _rootPanel.SetActive(false);
            InputCollector.Instance?.ClearAll();
        }

        private void HandleLeft(bool pressed) => InputCollector.Instance?.SetMobileLeft(pressed);
        private void HandleRight(bool pressed) => InputCollector.Instance?.SetMobileRight(pressed);
        private void HandleJump(bool pressed) => InputCollector.Instance?.SetMobileJump(pressed);
        private void HandleKick() => InputCollector.Instance?.TriggerMobileKick();
    }
}
