using System;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using FishNet.Utility.Template;
using NetworkHeadBall.Config;
using NetworkHeadBall.Networking;
using UnityEngine;

namespace NetworkHeadBall.Gameplay
{
    /// <summary>
    /// Server-authoritative, FishNet Prediction V2 synchronized football.
    /// Runs inside the exact same TimeManager Physics2D.Simulate loop as both players
    /// so predicted kicks, headers, and reconciliations stay coherent with zero competing controllers.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CircleCollider2D))]
    public class BallController : TickNetworkBehaviour
    {
        public static BallController Instance { get; private set; }

        [Header("References")]
        [SerializeField] private GameConfig _config;
        [SerializeField] private Transform _visualRoot;

        public event Action<Vector2, Vector2, TeamSide, bool> OnBallKicked;
        public event Action<Vector2, float> OnBallBounced;
        public event Action OnBallReset;

        private Rigidbody2D _rb;
        private CircleCollider2D _collider;

        // Reconciled deterministic state
        private TeamSide _lastKickTeam = TeamSide.None;
        private uint _lastKickTick;
        private byte _resetVersion;

        // Visual-only guards against duplicate SFX/VFX during replays
        private float _lastBounceFeedbackTime;
        private uint _lastKickFeedbackTick = uint.MaxValue;
        private Vector2 _lastFreshVelocity;

        public Vector2 PhysicsPosition => _rb != null ? _rb.position : (Vector2)transform.position;
        public Vector2 CurrentVelocity => _lastFreshVelocity;
        public float CurrentSpeed => _lastFreshVelocity.magnitude;
        public TeamSide LastKickTeam => _lastKickTeam;
        public Transform VisualRoot => _visualRoot;
        public GameConfig Config => _config;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _collider = GetComponent<CircleCollider2D>();

            _rb.bodyType = RigidbodyType2D.Dynamic;
            _rb.interpolation = RigidbodyInterpolation2D.None; // Smoothed by FishNet ChildTransformTickSmoother
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _rb.sleepMode = RigidbodySleepMode2D.NeverSleep;

            if (_config != null)
                ApplyConfigToRigidbody();
        }

        public override void OnStartNetwork()
        {
            base.OnStartNetwork();
            Instance = this;
            if (_config != null)
                ApplyConfigToRigidbody();
        }

        public override void OnStopNetwork()
        {
            base.OnStopNetwork();
            if (Instance == this)
                Instance = null;
        }

        public void SetConfig(GameConfig config)
        {
            _config = config;
            if (_rb != null && _config != null)
                ApplyConfigToRigidbody();
        }

        public void SetVisualRoot(Transform visualRoot) => _visualRoot = visualRoot;

        private void ApplyConfigToRigidbody()
        {
            _rb.gravityScale = _config.BallGravityScale;
            _rb.linearDamping = _config.BallLinearDamping;
            _rb.angularDamping = _config.BallAngularDamping;
        }

        protected override void TimeManager_OnTick()
        {
            MatchState matchState = MatchNetworkManager.Instance != null
                ? MatchNetworkManager.Instance.CurrentMatchState
                : MatchState.Playing;

            bool active = matchState != MatchState.Countdown && matchState != MatchState.MatchEnded;
            RunSimulation(new BallReplicateData(active, _resetVersion));
        }

        protected override void TimeManager_OnPostTick()
        {
            CreateReconcile();
        }

        [Replicate]
        private void RunSimulation(BallReplicateData data, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            if (_config == null)
                return;

            bool isFresh = !state.IsReplayed();

            if (data.Active == 0)
            {
                _rb.gravityScale = 0f;
                _rb.linearVelocity = Vector2.zero;
                _rb.angularVelocity = 0f;
                if (isFresh)
                    _lastFreshVelocity = Vector2.zero;
                return;
            }

            _rb.gravityScale = _config.BallGravityScale;

            // Clamp maximum velocity & spin for deterministic stability and zero tunneling
            Vector2 vel = _rb.linearVelocity;
            float speedSq = vel.sqrMagnitude;
            float maxSpeed = _config.BallMaxSpeed;
            if (speedSq > maxSpeed * maxSpeed)
                vel = vel.normalized * maxSpeed;

            // Prevent tiny endless micro-bouncing on the pitch floor
            if (_rb.position.y <= ArenaBounds.PitchFloorY + ArenaBounds.BallRadius + 0.04f &&
                Mathf.Abs(vel.y) < _config.BallBounceFloorThreshold)
            {
                vel.y = 0f;
            }

            _rb.linearVelocity = vel;
            _rb.angularVelocity = Mathf.Clamp(_rb.angularVelocity, -_config.BallMaxAngularSpeed, _config.BallMaxAngularSpeed);

            if (isFresh)
                _lastFreshVelocity = vel;

            // Authoritative server-side fallback goal boundary check in case a super-fast ball grazes the goal line
            if (IsServerInitialized && isFresh && MatchNetworkManager.Instance != null)
            {
                CheckAuthoritativeGoalBounds();
            }
        }

        private void CheckAuthoritativeGoalBounds()
        {
            if (MatchNetworkManager.Instance.CurrentMatchState != MatchState.Playing)
                return;

            Vector2 pos = _rb.position;
            if (pos.y < ArenaBounds.GoalCrossbarY - ArenaBounds.BallRadius * 0.5f)
            {
                if (pos.x < ArenaBounds.LeftGoalLineX - ArenaBounds.BallRadius)
                {
                    // Ball fully inside Blue's goal -> Red scores!
                    MatchNetworkManager.Instance.ServerRegisterGoal(TeamSide.Red);
                }
                else if (pos.x > ArenaBounds.RightGoalLineX + ArenaBounds.BallRadius)
                {
                    // Ball fully inside Red's goal -> Blue scores!
                    MatchNetworkManager.Instance.ServerRegisterGoal(TeamSide.Blue);
                }
            }
        }

        /// <summary>
        /// Deterministic kick impulse called from PlayerController.RunInputs during both prediction and server tick.
        /// Guarded against duplicate kicks within a 4-tick window from the same team.
        /// </summary>
        public bool TryApplyKick(Vector2 kickVelocity, float spinDegPerSec, TeamSide kickerTeam, uint tick, bool isPowerShot, bool isFresh)
        {
            if (_rb == null || _config == null)
                return false;

            // Anti-duplicate-kick guard: prevent same team from double-applying within 4 ticks
            if (_lastKickTeam == kickerTeam && tick >= _lastKickTick && (tick - _lastKickTick) < 4)
                return false;

            if (kickVelocity.magnitude > _config.BallMaxSpeed)
                kickVelocity = kickVelocity.normalized * _config.BallMaxSpeed;

            _rb.linearVelocity = kickVelocity;
            _rb.angularVelocity = Mathf.Clamp(spinDegPerSec, -_config.BallMaxAngularSpeed, _config.BallMaxAngularSpeed);
            _lastKickTeam = kickerTeam;
            _lastKickTick = tick;

            if (isFresh)
            {
                _lastFreshVelocity = kickVelocity;
                if (_lastKickFeedbackTick != tick)
                {
                    _lastKickFeedbackTick = tick;
                    OnBallKicked?.Invoke(_rb.position, kickVelocity, kickerTeam, isPowerShot);
                }
            }

            // Server notifies all clients of confirmed authoritative kick for crisp synchronized remote feedback
            if (IsServerInitialized && isFresh)
            {
                RpcNotifyAuthoritativeKick(_rb.position, kickVelocity, (byte)kickerTeam, isPowerShot, tick);
            }

            return true;
        }

        [ObserversRpc(BufferLast = false)]
        private void RpcNotifyAuthoritativeKick(Vector2 pos, Vector2 vel, byte teamByte, bool isPowerShot, uint serverTick)
        {
            // Deduplicate if local client already played immediate feedback for this kick
            if (_lastKickFeedbackTick == serverTick)
                return;
            if (Time.unscaledTime - _lastBounceFeedbackTime < 0.04f && _lastKickTeam == (TeamSide)teamByte)
                return;

            _lastKickFeedbackTick = serverTick;
            OnBallKicked?.Invoke(pos, vel, (TeamSide)teamByte, isPowerShot);
        }

        public void ApplyHeaderBoost(Vector2 boost, TeamSide team)
        {
            if (_rb == null || _config == null)
                return;

            Vector2 vel = _rb.linearVelocity + boost;
            if (vel.magnitude > _config.BallMaxSpeed)
                vel = vel.normalized * _config.BallMaxSpeed;
            _rb.linearVelocity = vel;
            _lastKickTeam = team;
        }

        public override void CreateReconcile()
        {
            var data = new BallReconcileData(
                _rb.position,
                _rb.linearVelocity,
                _rb.rotation,
                _rb.angularVelocity,
                (byte)_lastKickTeam,
                _resetVersion,
                _lastKickTick);
            ReconcileState(data);
        }

        [Reconcile]
        private void ReconcileState(BallReconcileData data, Channel channel = Channel.Unreliable)
        {
            _rb.position = data.Position;
            transform.position = new Vector3(data.Position.x, data.Position.y, transform.position.z);
            _rb.rotation = data.Rotation;
            transform.rotation = Quaternion.Euler(0f, 0f, data.Rotation);
            _rb.linearVelocity = data.Velocity;
            _rb.angularVelocity = data.AngularVelocity;
            _lastKickTeam = (TeamSide)data.LastKickTeam;
            _resetVersion = data.ResetVersion;
            _lastKickTick = data.LastKickTick;
        }

        [Server]
        public void ServerResetToKickoff(Vector2 position, bool freeze)
        {
            _resetVersion++;
            ApplyTeleportReset(position, freeze);
            RpcTeleportReset(position, freeze, _resetVersion);
        }

        [ObserversRpc(BufferLast = false)]
        private void RpcTeleportReset(Vector2 position, bool freeze, byte resetVersion)
        {
            if (IsServerInitialized)
                return;
            _resetVersion = resetVersion;
            ApplyTeleportReset(position, freeze);
        }

        private void ApplyTeleportReset(Vector2 position, bool freeze)
        {
            ClearReplicateCache();
            _rb.position = position;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            _rb.rotation = 0f;
            transform.rotation = Quaternion.identity;
            _rb.linearVelocity = Vector2.zero;
            _rb.angularVelocity = 0f;
            _rb.gravityScale = freeze ? 0f : (_config != null ? _config.BallGravityScale : 2.15f);
            _lastKickTeam = TeamSide.None;
            _lastKickTick = 0;
            _lastFreshVelocity = Vector2.zero;

            if (_visualRoot != null)
            {
                _visualRoot.localPosition = Vector3.zero;
                _visualRoot.localRotation = Quaternion.identity;
            }

            OnBallReset?.Invoke();
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            // Never trigger bounce audio/VFX during reconciliation replays or on dedicated headless server
            if (IsManagerReconciling || IsServerOnlyInitialized)
                return;

            float impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed < 2.2f)
                return;

            if (Time.unscaledTime - _lastBounceFeedbackTime < 0.08f)
                return;

            _lastBounceFeedbackTime = Time.unscaledTime;
            Vector2 contact = collision.contactCount > 0 ? collision.GetContact(0).point : _rb.position;
            OnBallBounced?.Invoke(contact, impactSpeed);
        }
    }
}
