using HeadBall.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HeadBall.Input
{
    /// <summary>
    /// Merges keyboard, gamepad and on-screen buttons. Frames and network ticks are not aligned, so presses are
    /// latched until a tick consumes them: a tap that starts and ends between two ticks still counts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInputCollector : MonoBehaviour, IPlayerInputSource
    {
        private InputAction _move;
        private InputAction _jump;
        private InputAction _kick;

        private PlayerButtons _touchHeld;
        private PlayerButtons _latched;

        /// <summary>When false (menus, results) gameplay input is ignored.</summary>
        public bool GameplayEnabled { get; set; }

        private void Awake()
        {
            _move = new InputAction("Move", InputActionType.Value, expectedControlType: "Axis");
            _move.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/a").With("Positive", "<Keyboard>/d");
            _move.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/leftArrow").With("Positive", "<Keyboard>/rightArrow");
            _move.AddBinding("<Gamepad>/leftStick/x");
            _move.AddBinding("<Gamepad>/dpad/x");

            _jump = new InputAction("Jump", InputActionType.Button);
            _jump.AddBinding("<Keyboard>/w");
            _jump.AddBinding("<Keyboard>/upArrow");
            _jump.AddBinding("<Keyboard>/space");
            _jump.AddBinding("<Gamepad>/buttonSouth");

            _kick = new InputAction("Kick", InputActionType.Button);
            _kick.AddBinding("<Keyboard>/k");
            _kick.AddBinding("<Keyboard>/x");
            _kick.AddBinding("<Keyboard>/s");
            _kick.AddBinding("<Keyboard>/downArrow");
            _kick.AddBinding("<Gamepad>/buttonWest");
            _kick.AddBinding("<Gamepad>/buttonEast");
        }

        private void OnEnable()
        {
            _move.Enable();
            _jump.Enable();
            _kick.Enable();
        }

        private void OnDisable()
        {
            _move.Disable();
            _jump.Disable();
            _kick.Disable();
            ReleaseAll();
        }

        private void OnDestroy()
        {
            _move.Dispose();
            _jump.Dispose();
            _kick.Dispose();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ReleaseAll();
        }

        private void Update()
        {
            if (_jump.WasPressedThisFrame()) _latched |= PlayerButtons.JumpPressed;
            if (_kick.WasPressedThisFrame()) _latched |= PlayerButtons.KickPressed;
        }

        public void SetTouchHeld(PlayerButtons button, bool held)
        {
            if (held) _touchHeld |= button;
            else _touchHeld &= ~button;
        }

        /// <summary>Queues a one-shot button for the next tick.</summary>
        public void Press(PlayerButtons button) => _latched |= button;

        public PlayerButtons ConsumeTickInput()
        {
            PlayerButtons result = _latched;
            _latched = PlayerButtons.None;

            // A rematch vote is a menu action and has to pass even while gameplay is off.
            if (!GameplayEnabled) return result & PlayerButtons.RematchPressed;

            result |= _touchHeld;
            float axis = _move.ReadValue<float>();
            if (axis < -0.35f) result |= PlayerButtons.Left;
            else if (axis > 0.35f) result |= PlayerButtons.Right;
            if (_jump.IsPressed()) result |= PlayerButtons.JumpHeld;
            return result;
        }

        private void ReleaseAll()
        {
            _touchHeld = PlayerButtons.None;
            _latched = PlayerButtons.None;
        }
    }
}
