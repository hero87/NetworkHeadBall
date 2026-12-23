using UnityEngine;
using UnityEngine.InputSystem;

namespace Striker
{
    public sealed class Controls
    {
        public bool Left, Right;
        public byte Pending;
        Command current;

        public void Poll()
        {
            Keyboard k = Keyboard.current;
            bool left = Left, right = Right;
            if (k != null)
            {
                left |= k.aKey.isPressed || k.leftArrowKey.isPressed;
                right |= k.dKey.isPressed || k.rightArrowKey.isPressed;
                if (k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)
                    Pending |= Command.Jump;
                if (k.jKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.kKey.wasPressedThisFrame)
                    Pending |= Command.Kick;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) Pending |= Command.Low;
                if (k.kKey.isPressed) Pending |= Command.High;
            }
            current.Axis = (sbyte)((right?1:0)-(left?1:0));
        }

        public Command Read()
        {
            current.Buttons = Pending;
            Pending = 0;
            return current;
        }

        public void Clear()
        {
            Left = Right = false;
            Pending = 0;
            current = default;
        }

        // Optional unattended clients use the same command channel as a human.
        public static Command Exercise(Prediction game)
        {
            World w = game.Current;
            Runner p = w.Player(game.Side);
            Vector2 d = w.Ball.P - p.P;
            int dir = game.Side == 0 ? 1 : -1;
            float target = d.x - dir * .85f;
            Command c = default;
            c.Axis = Mathf.Abs(target)<.16f ? (sbyte)0 : (sbyte)Mathf.Sign(target);
            if (game.Side == 1 && game.Confirmed.TimeLeft % 420 < 140)
                c.Axis = p.P.x < 5 ? (sbyte)1 : (sbyte)0;
            if (d.y > 1.55f && Mathf.Abs(d.x) < 2.4f && p.P.y == 0)
                c.Buttons |= Command.Jump;
            if (d.y < 1.4f && Mathf.Abs(d.x) < 1.55f && p.Swing == 0)
                c.Buttons |= Command.Kick;
            return c;
        }
    }
}
