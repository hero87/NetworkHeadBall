using UnityEngine;
using UnityEngine.InputSystem;

namespace NetworkHeadBall.Input
{
    public struct PlayerInputSnapshot
    {
        public sbyte Horizontal;
        public bool JumpHeld;
        public bool JumpPressed;
        public bool KickPressed;
    }

    /// <summary>
    /// Aggregates New Input System keyboard controls and mobile on-screen buttons.
    /// Latches edge-triggered Jump and Kick presses until consumed by a network tick
    /// so fast taps are never dropped between variable render frames and 60Hz ticks.
    /// </summary>
    public class InputCollector : MonoBehaviour
    {
        public static InputCollector Instance { get; private set; }

        private bool _mobileLeft;
        private bool _mobileRight;
        private bool _mobileJumpHeld;
        private bool _jumpPressedLatch;
        private bool _kickPressedLatch;

        private bool _previousKeyboardJump;
        private bool _previousKeyboardKick;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null)
            {
                _previousKeyboardJump = false;
                _previousKeyboardKick = false;
                return;
            }

            bool jumpDownNow = kb.wKey.isPressed || kb.upArrowKey.isPressed;
            bool kickDownNow = kb.spaceKey.isPressed || kb.jKey.isPressed || kb.kKey.isPressed || kb.enterKey.isPressed;

            if (jumpDownNow && !_previousKeyboardJump)
                _jumpPressedLatch = true;

            if (kickDownNow && !_previousKeyboardKick)
                _kickPressedLatch = true;

            _previousKeyboardJump = jumpDownNow;
            _previousKeyboardKick = kickDownNow;
        }

        public void SetMobileLeft(bool pressed) => _mobileLeft = pressed;
        public void SetMobileRight(bool pressed) => _mobileRight = pressed;

        public void SetMobileJump(bool pressed)
        {
            if (pressed && !_mobileJumpHeld)
                _jumpPressedLatch = true;
            _mobileJumpHeld = pressed;
        }

        public void TriggerMobileKick()
        {
            _kickPressedLatch = true;
        }

        public void ClearAll()
        {
            _mobileLeft = false;
            _mobileRight = false;
            _mobileJumpHeld = false;
            _jumpPressedLatch = false;
            _kickPressedLatch = false;
        }

        /// <summary>
        /// Consumes the current input state for one simulation tick.
        /// Edge-triggered latches are cleared after reading.
        /// </summary>
        public PlayerInputSnapshot ConsumeTickInput()
        {
            int horiz = 0;

            if (_mobileLeft) horiz -= 1;
            if (_mobileRight) horiz += 1;

            bool jumpHeld = _mobileJumpHeld;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)
                    horiz -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed)
                    horiz += 1;

                if (kb.wKey.isPressed || kb.upArrowKey.isPressed)
                    jumpHeld = true;
            }

            horiz = Mathf.Clamp(horiz, -1, 1);

            var snapshot = new PlayerInputSnapshot
            {
                Horizontal = (sbyte)horiz,
                JumpHeld = jumpHeld,
                JumpPressed = _jumpPressedLatch,
                KickPressed = _kickPressedLatch
            };

            _jumpPressedLatch = false;
            _kickPressedLatch = false;
            return snapshot;
        }
    }
}
