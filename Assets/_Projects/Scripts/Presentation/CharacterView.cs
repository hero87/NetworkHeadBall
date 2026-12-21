using HeadBall.Simulation;
using UnityEngine;

namespace HeadBall.Presentation
{
    /// <summary>
    /// Procedural cut-out animation. Every pose is derived from simulation state plus local time, so it can never drift
    /// away from gameplay and needs no network traffic. Angles are in degrees for a character facing right;
    /// positive swings limbs forward.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharacterView : MonoBehaviour
    {
        private struct Pose
        {
            public float Lift, Lean, Torso, Head, NearArm, FarArm, NearLeg, FarLeg, NearLegLift, FarLegLift;

            public static Pose Lerp(in Pose a, in Pose b, float t)
            {
                Pose result;
                result.Lift = Mathf.LerpUnclamped(a.Lift, b.Lift, t);
                result.Lean = Mathf.LerpUnclamped(a.Lean, b.Lean, t);
                result.Torso = Mathf.LerpUnclamped(a.Torso, b.Torso, t);
                result.Head = Mathf.LerpUnclamped(a.Head, b.Head, t);
                result.NearArm = Mathf.LerpUnclamped(a.NearArm, b.NearArm, t);
                result.FarArm = Mathf.LerpUnclamped(a.FarArm, b.FarArm, t);
                result.NearLeg = Mathf.LerpUnclamped(a.NearLeg, b.NearLeg, t);
                result.FarLeg = Mathf.LerpUnclamped(a.FarLeg, b.FarLeg, t);
                result.NearLegLift = Mathf.LerpUnclamped(a.NearLegLift, b.NearLegLift, t);
                result.FarLegLift = Mathf.LerpUnclamped(a.FarLegLift, b.FarLegLift, t);
                return result;
            }
        }

        [SerializeField] private TeamSide _side;
        [SerializeField] private GameplaySettings _settings;

        [Header("Rig")]
        [SerializeField] private Transform _body;
        [SerializeField] private Transform _torso;
        [SerializeField] private Transform _head;
        [SerializeField] private Transform _nearArm;
        [SerializeField] private Transform _farArm;
        [SerializeField] private Transform _nearLeg;
        [SerializeField] private Transform _farLeg;
        [SerializeField] private Transform _shadow;

        [Header("Style")]
        [SerializeField] private float _strideLength = 2.3f;
        [SerializeField] private float _strideAngle = 42f;
        [Tooltip("How quickly the shown pose follows the target pose, per second.")]
        [SerializeField] private float _poseSpeed = 22f;
        [SerializeField] private Spring _squash = new Spring(420f, 20f);
        [SerializeField] private Spring _headBob = new Spring(300f, 14f);

        private Pose _pose;
        private Vector3 _nearLegRest, _farLegRest, _shadowScale;
        private float _stride;
        private float _timeOffset;
        private bool _visible = true;

        public TeamSide Side => _side;
        public Vector2 HeadPosition => _head.position;

        private void Awake()
        {
            _nearLegRest = _nearLeg.localPosition;
            _farLegRest = _farLeg.localPosition;
            _shadowScale = _shadow.localScale;
            _timeOffset = _side == TeamSide.Red ? 1.7f : 0f;
        }

        public void SetVisible(bool visible)
        {
            if (_visible == visible) return;
            _visible = visible;
            _body.gameObject.SetActive(visible);
            _shadow.gameObject.SetActive(visible);
        }

        /// <summary>Positive stretches vertically, negative squashes.</summary>
        public void KickSquash(float strength) => _squash.Kick(strength);

        public void BobHead(float strength) => _headBob.Kick(strength);

        public void Present(Vector2 position, in PlayerState player, in MatchState match, float tickAlpha, float deltaTime)
        {
            transform.position = position;
            _squash.Advance(deltaTime);
            _headBob.Advance(deltaTime);

            float facing = _side.Facing();
            float forwardSpeed = player.Velocity.x * facing;
            _stride += forwardSpeed * deltaTime / _strideLength * Mathf.PI * 2f;

            bool kicking = player.KickTick > 0;
            Pose target = SelectPose(player, match, forwardSpeed);
            if (kicking) ApplyKick(ref target, player.KickTick + tickAlpha);

            // A kick has to be readable at once, everything else is eased.
            float speed = kicking ? _poseSpeed * 2.6f : _poseSpeed;
            _pose = Pose.Lerp(_pose, target, 1f - Mathf.Exp(-speed * deltaTime));
            ApplyPose(_pose);
            UpdateShadow(position);
        }

        private Pose SelectPose(in PlayerState player, in MatchState match, float forwardSpeed)
        {
            float time = Time.time + _timeOffset;

            if (match.Phase == MatchPhase.Finished)
            {
                if (match.Winner == _side) return Victory(time);
                return match.Winner == TeamSide.None ? Idle(time) : Defeat(time);
            }

            if (match.Phase == MatchPhase.GoalScored && player.Has(PlayerFlags.Grounded))
                return match.LastScorer == _side ? Celebrate(time) : Defeat(time);

            if (!player.Has(PlayerFlags.Grounded))
                return player.Velocity.y > 0f ? Rise() : Fall();

            float speedRatio = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / _settings.Movement.MaxSpeed);
            return speedRatio < 0.06f ? Idle(time) : Run(speedRatio, forwardSpeed);
        }

        private static Pose Idle(float time)
        {
            float breath = Mathf.Sin(time * 3.4f);
            return new Pose
            {
                Lift = breath * 0.012f,
                Head = breath * 1.6f,
                Torso = -1.5f,
                NearArm = 6f + breath * 4f,
                FarArm = 4f - breath * 4f,
                NearLeg = -3f,
                FarLeg = 5f
            };
        }

        private Pose Run(float speedRatio, float forwardSpeed)
        {
            float swing = Mathf.Sin(_stride);
            float bounce = Mathf.Abs(Mathf.Cos(_stride));
            float lean = -Mathf.Sign(forwardSpeed) * 9f * speedRatio;
            return new Pose
            {
                Lift = bounce * 0.07f * speedRatio,
                Lean = lean,
                Torso = lean * 0.3f,
                Head = -lean * 0.7f + bounce * 2f,
                NearArm = -swing * 48f * speedRatio + 8f,
                FarArm = swing * 48f * speedRatio + 8f,
                NearLeg = swing * _strideAngle * speedRatio,
                FarLeg = -swing * _strideAngle * speedRatio,
                NearLegLift = Mathf.Max(0f, Mathf.Cos(_stride)) * 0.13f * speedRatio,
                FarLegLift = Mathf.Max(0f, -Mathf.Cos(_stride)) * 0.13f * speedRatio
            };
        }

        private static Pose Rise() => new Pose
        {
            Lean = -4f, Head = 7f, NearArm = -38f, FarArm = 62f, NearLeg = 30f, FarLeg = -26f, NearLegLift = 0.1f, FarLegLift = 0.02f
        };

        private static Pose Fall() => new Pose
        {
            Lean = 3f, Head = -7f, NearArm = -84f, FarArm = 96f, NearLeg = 14f, FarLeg = -14f, NearLegLift = 0.03f, FarLegLift = 0.05f
        };

        private static Pose Celebrate(float time)
        {
            float hop = Mathf.Abs(Mathf.Sin(time * 8.5f));
            float wave = Mathf.Sin(time * 17f) * 12f;
            return new Pose
            {
                Lift = hop * 0.42f, Head = 9f + wave * 0.2f, NearArm = -150f + wave, FarArm = 150f + wave,
                NearLeg = hop * 18f, FarLeg = -hop * 18f, NearLegLift = hop * 0.06f
            };
        }

        private static Pose Victory(float time)
        {
            float hop = Mathf.Max(0f, Mathf.Sin(time * 6.5f));
            float pump = Mathf.Sin(time * 13f);
            return new Pose
            {
                Lift = hop * 0.55f, Lean = pump * 3f, Head = 8f, NearArm = -155f + pump * 10f, FarArm = 130f + pump * 24f,
                NearLeg = hop * 28f, FarLeg = -hop * 24f, NearLegLift = hop * 0.1f
            };
        }

        private static Pose Defeat(float time)
        {
            float sigh = Mathf.Sin(time * 2.2f);
            return new Pose
            {
                Lift = -0.03f, Lean = -5f, Torso = -5f, Head = -17f + sigh * 2.5f, NearArm = 14f + sigh * 2f, FarArm = -10f, NearLeg = -4f, FarLeg = 6f
            };
        }

        private void ApplyKick(ref Pose pose, float tick)
        {
            KickSettings kick = _settings.Kick;
            float strikeEnd = kick.StartupTicks + 4f;
            float leg;
            if (tick < kick.StartupTicks + 1f)
                leg = -48f;
            else if (tick < strikeEnd + 3f)
                leg = Mathf.Lerp(-30f, 98f, Mathf.InverseLerp(kick.StartupTicks, strikeEnd, tick));
            else
                leg = Mathf.Lerp(98f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(strikeEnd + 3f, kick.TotalTicks, tick)));

            float follow = Mathf.Clamp01(leg / 98f);
            pose.NearLeg = leg;
            pose.NearLegLift = 0.05f * follow;
            pose.FarLeg = -14f * follow;
            pose.Lean = 13f * follow;
            pose.Torso = 5f * follow;
            pose.Head = -10f * follow;
            pose.NearArm = -64f * follow;
            pose.FarArm = 58f * follow;
        }

        private void ApplyPose(in Pose pose)
        {
            float squash = Mathf.Clamp(_squash.Value, -0.32f, 0.32f);
            _body.localScale = new Vector3(1f - squash * 0.7f, 1f + squash, 1f);
            _body.localPosition = new Vector3(0f, Mathf.Max(pose.Lift, -0.05f), 0f);
            SetAngle(_body, pose.Lean);
            SetAngle(_torso, pose.Torso);
            SetAngle(_head, pose.Head + _headBob.Value * 60f);
            SetAngle(_nearArm, pose.NearArm);
            SetAngle(_farArm, pose.FarArm);
            SetAngle(_nearLeg, pose.NearLeg);
            SetAngle(_farLeg, pose.FarLeg);
            _nearLeg.localPosition = _nearLegRest + new Vector3(0f, pose.NearLegLift, 0f);
            _farLeg.localPosition = _farLegRest + new Vector3(0f, pose.FarLegLift, 0f);
        }

        private void UpdateShadow(Vector2 position)
        {
            float height = Mathf.Clamp01(position.y / 4f);
            _shadow.position = new Vector3(position.x, 0f, 0f);
            _shadow.localScale = _shadowScale * Mathf.Lerp(1f, 0.55f, height);
        }

        private static void SetAngle(Transform target, float degrees) => target.localRotation = Quaternion.Euler(0f, 0f, degrees);
    }
}
