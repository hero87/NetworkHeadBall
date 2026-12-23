using UnityEngine;

namespace Striker
{
    [CreateAssetMenu(menuName = "Striker/Match Rules")]
    public sealed class MatchRules : ScriptableObject
    {
        public const int Hz = 60;
        public const float Dt = 1f / Hz;

        [Header("Match")]
        [Min(5)] public int seconds = 90;
        [Min(1)] public int countdown = 3;
        [Min(1)] public float celebration = 2.1f;
        [Min(6)] public float goalLine = 7.6f;
        [Range(2,4)] public float crossbar = 2.85f;
        [Min(5)] public float ceiling = 7.3f;

        [Header("Runner")]
        [Min(1)] public float speed = 6.9f;
        [Min(1)] public float acceleration = 53, braking = 65;
        [Range(.1f,1)] public float airControl = .78f;
        [Min(1)] public float jumpSpeed = 11.4f, gravity = 32;
        [Range(0,15)] public int jumpBuffer = 7;
        [Range(8,60)] public int kickCooldown = 21;
        [Range(2,10)] public int contactTicks = 6;
        [Min(.5f)] public float reach = 1.49f;
        [Min(1)] public float shotSpeed = 15.8f;
        [Range(15,65)] public float loft = 34;

        [Header("Football")]
        [Range(.22f,.6f)] public float radius = .375f;
        [Min(1)] public float ballGravity = 19.5f;
        [Range(0,1)] public float bounce = .74f;
        [Range(0,1)] public float headerBounce = .8f;
        [Min(10)] public float maxSpeed = 23;
    }
}
