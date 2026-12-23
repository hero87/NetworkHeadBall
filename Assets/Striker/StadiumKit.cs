using UnityEngine;

namespace Striker
{
    public sealed class StadiumKit : ScriptableObject
    {
        public Sprite[] sprites;
        public AudioClip[] sounds;
        public Font font;
        public Sprite Find(string key)
        {
            foreach (var item in sprites) if (item.name == key) return item;
            throw new System.ArgumentException("Missing stadium sprite " + key);
        }
    }

    public enum Cue { BallBounce, ButtonClick, Countdown, Goal, Jump, Kick, Landing, Victory, Whistle }
}
