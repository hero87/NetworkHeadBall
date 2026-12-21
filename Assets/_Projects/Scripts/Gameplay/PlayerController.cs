using System;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using FishNet.Utility.Template;
using NetworkHeadBall.Config;
using NetworkHeadBall.Input;
using NetworkHeadBall.Networking;
using UnityEngine;

namespace NetworkHeadBall.Gameplay
{
    /// <summary>
    /// Server-authoritative, client-predicted 2D Head Ball player controller using FishNet Prediction V2.
    /// Physics runs on the root Rigidbody2D during TimeManager ticks; visual animations run on a separate child object.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CapsuleCollider2D))]
    public class PlayerController : TickNetworkBehaviour
    {
        [Header("References")]
        [SerializeField] private GameConfig _config;
        [SerializeField] private LayerMask _groundMask;
        [SerializeField] private Transform _visualRoot;

        public readonly SyncVar<TeamSide> Team = new SyncVar<TeamSide>(TeamSide.Blue);

        // Visual / audio events (fired on non-replayed ticks only)
        public event Action OnJumpPerformed;
        public event Action<float> OnLanded;
        public event Action OnKickSwung;
        public event Action<Vector2, Vector2, bool> OnKickConnected;

        private Rigidbody2D _rb;
        private CapsuleCollider2D _collider;

        // Reconciled deterministic gameplay state
        private bool _isGrounded;
        private byte _coyoteTicks;
        private byte _jumpBufferTicks;
        private byte _kickBufferTicks;
        private byte _kickCooldownTicks;
        private byte _kickAnimTicks;
        private bool _kickHasConnectedThisSwing;

        // Visual-only state (not serialized, guarded against replay duplicates)
        private uint _lastJumpVfxTick = uint.MaxValue;
        private uint _lastLandVfxTick = uint.MaxValue;
        private uint _lastKickSwingVfxTick = uint.MaxValue;
        private uint _lastKickHitVfxTick = uint.MaxValue;
        private bool _wasGroundedLastFreshTick = true;
        private float _lastFreshVerticalSpeed;
        private Vector2 _lastVisualVelocity;

        // Cached tick conversions
        private byte _maxCoyoteTicks;
        private byte _maxJumpBufferTicks;
        private byte _maxKickBufferTicks;
        private byte _maxKickCooldownTicks;
        private byte _maxKickAnimTicks;

        public TeamSide PlayerTeam => Team.Value;
        public int FacingSign => Team.Value == TeamSide.Red ? -1 : 1;
        public bool IsGrounded => _isGrounded;
        public bool IsKicking => _kickAnimTicks > 0;
        public float KickAnimNormalized => _maxKickAnimTicks > 0 ? 1f - (_kickAnimTicks / (float)_maxKickAnimTicks) : 1f;
        public Vector2 CurrentVelocity => _lastVisualVelocity;
        public Transform VisualRoot => _visualRoot;
        public GameConfig Config => _config;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _collider = GetComponent<CapsuleCollider2D>();

            _rb.bodyType = RigidbodyType2D.Dynamic;
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation2D.None; // Smoothing handled by FishNet ChildTransformTickSmoother
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _rb.sleepMode = RigidbodySleepMode2D.NeverSleep;
        }

        public override void OnStartNetwork()
        {
            base.OnStartNetwork();
            CacheTickDurations();
            if (_groundMask.value == 0)
                _groundMask = LayerMask.GetMask("Ground", "GoalFrame");
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            MatchNetworkManager.Instance?.RegisterPlayer(this);
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            MatchNetworkManager.Instance?.UnregisterPlayer(this);
        }

        private void CacheTickDurations()
        {
            float tickRate = (IsNetworked && TimeManager != null) ? TimeManager.TickRate : 60f;
            if (_config == null)
                return;

            _maxCoyoteTicks = (byte)Mathf.Clamp(Mathf.RoundToInt(_config.CoyoteTime * tickRate), 1, 30);
            _maxJumpBufferTicks = (byte)Mathf.Clamp(Mathf.RoundToInt(_config.JumpBufferTime * tickRate), 1, 30);
            _maxKickBufferTicks = (byte)Mathf.Clamp(Mathf.RoundToInt(_config.KickBufferTime * tickRate), 1, 20);
            _maxKickCooldownTicks = (byte)Mathf.Clamp(Mathf.RoundToInt(_config.KickCooldown * tickRate), 2, 60);
            _maxKickAnimTicks = (byte)Mathf.Clamp(Mathf.RoundToInt(0.24f * tickRate), 4, 30);
        }

        public void SetConfig(GameConfig config)
        {
            _config = config;
            if (Application.isPlaying)
                CacheTickDurations();
        }

        public void SetGroundMask(LayerMask mask) => _groundMask = mask;
        public void SetVisualRoot(Transform visualRoot) => _visualRoot = visualRoot;

        protected override void TimeManager_OnTick()
        {
            RunInputs(CreateInputData());
        }

        protected override void TimeManager_OnPostTick()
        {
            CreateReconcile();
        }

        private PlayerReplicateData CreateInputData()
        {
            if (!IsOwner)
                return default;

            if (InputCollector.Instance == null)
                return default;

            PlayerInputSnapshot snap = InputCollector.Instance.ConsumeTickInput();
            return new PlayerReplicateData(snap.Horizontal, snap.JumpHeld, snap.JumpPressed, snap.KickPressed);
        }

        [Replicate]
        private void RunInputs(PlayerReplicateData data, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            if (_config == null)
                return;

            float dt = (float)TimeManager.TickDelta;
            bool isFresh = !state.IsReplayed();
            uint currentTick = data.GetTick();

            // Check match state movement lock
            MatchState matchState = MatchNetworkManager.Instance != null
                ? MatchNetworkManager.Instance.CurrentMatchState
                : MatchState.Playing;

            bool movementFrozen = matchState == MatchState.Countdown || matchState == MatchState.MatchEnded;
            if (movementFrozen)
            {
                _rb.linearVelocity = new Vector2(0f, Mathf.Min(_rb.linearVelocity.y, 0f));
                if (matchState == MatchState.Countdown)
                {
                    Vector2 kickoffPos = Team.Value == TeamSide.Blue
                        ? ArenaBounds.BlueSpawnPosition
                        : ArenaBounds.RedSpawnPosition;
                    _rb.position = new Vector2(kickoffPos.x, _rb.position.y);
                    _rb.linearVelocity = Vector2.zero;
                }
                _jumpBufferTicks = 0;
                _kickBufferTicks = 0;
                if (_kickAnimTicks > 0) _kickAnimTicks--;
                if (_kickCooldownTicks > 0) _kickCooldownTicks--;
                _isGrounded = CheckGrounded();
                if (isFresh)
                    _lastVisualVelocity = _rb.linearVelocity;
                return;
            }

            // For non-owned remote clients during future ticks, gently keep horizontal momentum damped rather than freezing abruptly
            if (state.IsFuture())
            {
                Vector2 futureVel = _rb.linearVelocity;
                futureVel.x = Mathf.MoveTowards(futureVel.x, 0f, _config.GroundDeceleration * 0.35f * dt);
                ApplyCustomGravity(ref futureVel, false, dt);
                _rb.linearVelocity = futureVel;
                if (isFresh)
                    _lastVisualVelocity = futureVel;
                return;
            }

            // 1. Ground check & Coyote time
            bool groundedNow = CheckGrounded();
            if (isFresh && groundedNow && !_wasGroundedLastFreshTick && _lastFreshVerticalSpeed < -2.2f)
            {
                if (_lastLandVfxTick != currentTick)
                {
                    _lastLandVfxTick = currentTick;
                    OnLanded?.Invoke(Mathf.Abs(_lastFreshVerticalSpeed));
                }
            }

            _isGrounded = groundedNow;
            if (_isGrounded)
                _coyoteTicks = _maxCoyoteTicks;
            else if (_coyoteTicks > 0)
                _coyoteTicks--;

            // 2. Input buffers & cooldowns
            if (data.JumpPressed)
                _jumpBufferTicks = _maxJumpBufferTicks;
            else if (_jumpBufferTicks > 0)
                _jumpBufferTicks--;

            if (data.KickPressed && _kickCooldownTicks == 0)
            {
                _kickBufferTicks = _maxKickBufferTicks;
                _kickCooldownTicks = _maxKickCooldownTicks;
                _kickAnimTicks = _maxKickAnimTicks;
                _kickHasConnectedThisSwing = false;

                if (isFresh && _lastKickSwingVfxTick != currentTick)
                {
                    _lastKickSwingVfxTick = currentTick;
                    OnKickSwung?.Invoke();
                }
            }
            else
            {
                if (_kickBufferTicks > 0) _kickBufferTicks--;
                if (_kickCooldownTicks > 0) _kickCooldownTicks--;
            }

            if (_kickAnimTicks > 0)
                _kickAnimTicks--;

            // 3. Responsive Horizontal Acceleration & Deceleration
            Vector2 vel = _rb.linearVelocity;
            float targetVx = data.Horizontal * _config.MoveSpeed;
            float accel;

            if (_isGrounded)
            {
                if (data.Horizontal == 0)
                    accel = _config.GroundDeceleration;
                else if (vel.x != 0f && Mathf.Sign(data.Horizontal) != Mathf.Sign(vel.x))
                    accel = _config.GroundTurnAcceleration;
                else
                    accel = _config.GroundAcceleration;
            }
            else
            {
                accel = data.Horizontal != 0 ? _config.AirAcceleration : _config.AirDeceleration;
            }

            vel.x = Mathf.MoveTowards(vel.x, targetVx, accel * dt);

            // 4. Jump Execution (with Coyote Time & Jump Buffering)
            if (_jumpBufferTicks > 0 && _coyoteTicks > 0)
            {
                vel.y = _config.JumpVelocity;
                _isGrounded = false;
                _coyoteTicks = 0;
                _jumpBufferTicks = 0;

                if (isFresh && _lastJumpVfxTick != currentTick)
                {
                    _lastJumpVfxTick = currentTick;
                    OnJumpPerformed?.Invoke();
                }
            }

            // 5. Variable Jump Height & Arcade Gravity
            ApplyCustomGravity(ref vel, data.JumpHeld, dt);

            // Clamp within arena safety walls
            if (_rb.position.x < ArenaBounds.LeftWallX + 0.55f && vel.x < 0f)
                vel.x = 0f;
            else if (_rb.position.x > ArenaBounds.RightWallX - 0.55f && vel.x > 0f)
                vel.x = 0f;

            _rb.linearVelocity = vel;

            // 6. Active Kick Window (Ground + Aerial Directional Kick)
            if (_kickBufferTicks > 0 && !_kickHasConnectedThisSwing)
            {
                TryExecuteKick(data.Horizontal, isFresh, currentTick);
            }

            if (isFresh)
            {
                _wasGroundedLastFreshTick = _isGrounded;
                _lastFreshVerticalSpeed = vel.y;
                _lastVisualVelocity = vel;
            }
        }

        private void ApplyCustomGravity(ref Vector2 vel, bool jumpHeld, float dt)
        {
            if (_isGrounded && vel.y <= 0f)
                return;

            // Physics2D gravity is -9.81 * gravityScale (1.0). Add extra gravity for snappy arcade arc.
            float extraMult;
            if (vel.y < 0f)
                extraMult = _config.FallGravityMultiplier - 1f;
            else if (!jumpHeld)
                extraMult = _config.LowJumpGravityMultiplier - 1f;
            else
                extraMult = _config.RiseGravityMultiplier - 1f;

            vel.y += Physics2D.gravity.y * extraMult * dt;
            if (vel.y < -_config.MaxFallSpeed)
                vel.y = -_config.MaxFallSpeed;
        }

        private bool CheckGrounded()
        {
            Vector2 pos = _rb.position;
            float footY = pos.y - ArenaBounds.PlayerHalfHeight;

            // Fast deterministic floor check plus BoxCast for any ground collider
            if (footY <= ArenaBounds.PitchFloorY + 0.08f && _rb.linearVelocity.y <= 0.15f)
                return true;

            Vector2 origin = new Vector2(pos.x, footY + 0.06f);
            Vector2 boxSize = new Vector2(0.76f, 0.12f);
            RaycastHit2D hit = Physics2D.BoxCast(origin, boxSize, 0f, Vector2.down, 0.08f, _groundMask);
            return hit.collider != null && _rb.linearVelocity.y <= 0.15f;
        }

        private void TryExecuteKick(sbyte moveInput, bool isFresh, uint currentTick)
        {
            BallController ball = BallController.Instance;
            if (ball == null)
                return;

            int facing = FacingSign;
            Vector2 playerPos = _rb.position;
            Vector2 kickCenter = new Vector2(
                playerPos.x + facing * _config.KickOffsetX,
                playerPos.y + _config.KickOffsetY);

            Vector2 ballPos = ball.PhysicsPosition;
            Vector2 delta = ballPos - kickCenter;

            // Elliptical kick hitbox check (generous in front, tight behind)
            float nx = delta.x / _config.KickReachX;
            float ny = delta.y / _config.KickReachY;
            if ((nx * nx + ny * ny) > 1.0f)
                return;

            // Prevent kicking a ball that is completely behind the player's back
            if (delta.x * facing < -0.85f)
                return;

            // Compute directional kick velocity
            bool isAerial = !_isGrounded;
            bool isBackingUp = moveInput != 0 && (moveInput * facing < 0);

            Vector2 kickVel;
            bool isPowerShot = false;

            if (isAerial)
            {
                // Aerial volley: fierce forward drive; if ball is below player, smash downward/flat, if above, drive high
                float verticalBias = Mathf.Clamp((ballPos.y - playerPos.y) * 3.2f, -3.5f, 5.5f);
                kickVel = new Vector2(
                    facing * _config.AerialKickSpeed,
                    _config.AerialKickLift + verticalBias);
                isPowerShot = true;
            }
            else if (isBackingUp)
            {
                // High lob / chip shot over the opponent
                kickVel = new Vector2(
                    facing * _config.LobKickSpeed,
                    _config.LobKickLift);
            }
            else
            {
                // Standard driven kick, boosted if charging forward
                float forwardBonus = (moveInput * facing > 0) ? 1.8f : 0f;
                float heightAdjust = Mathf.Clamp((ballPos.y - (playerPos.y - 0.35f)) * 2.5f, -1.0f, 3.2f);
                kickVel = new Vector2(
                    facing * (_config.GroundKickSpeed + forwardBonus),
                    _config.GroundKickLift + heightAdjust);
                isPowerShot = forwardBonus > 0f;
            }

            float spin = -facing * _config.KickSpinSpeed;

            if (ball.TryApplyKick(kickVel, spin, Team.Value, currentTick, isPowerShot, isFresh))
            {
                _kickHasConnectedThisSwing = true;
                _kickBufferTicks = 0;

                if (isFresh && _lastKickHitVfxTick != currentTick)
                {
                    _lastKickHitVfxTick = currentTick;
                    OnKickConnected?.Invoke(ballPos, kickVel, isPowerShot);
                }
            }
        }

        public override void CreateReconcile()
        {
            var data = new PlayerReconcileData(
                _rb.position,
                _rb.linearVelocity,
                _isGrounded,
                _coyoteTicks,
                _jumpBufferTicks,
                _kickBufferTicks,
                _kickCooldownTicks,
                _kickAnimTicks);
            ReconcileState(data);
        }

        [Reconcile]
        private void ReconcileState(PlayerReconcileData data, Channel channel = Channel.Unreliable)
        {
            _rb.position = data.Position;
            transform.position = new Vector3(data.Position.x, data.Position.y, transform.position.z);
            _rb.linearVelocity = data.Velocity;
            _isGrounded = data.Grounded != 0;
            _coyoteTicks = data.CoyoteTicks;
            _jumpBufferTicks = data.JumpBufferTicks;
            _kickBufferTicks = data.KickBufferTicks;
            _kickCooldownTicks = data.KickCooldownTicks;
            _kickAnimTicks = data.KickAnimTicks;
        }

        /// <summary>
        /// Server-authoritative teleport reset (e.g. kickoff, goal reset, rematch).
        /// </summary>
        [Server]
        public void ServerResetToPosition(Vector2 position)
        {
            ApplyTeleportReset(position);
            RpcTeleportReset(position);
        }

        [ObserversRpc(BufferLast = false)]
        private void RpcTeleportReset(Vector2 position)
        {
            if (IsServerInitialized)
                return;
            ApplyTeleportReset(position);
        }

        private void ApplyTeleportReset(Vector2 position)
        {
            ClearReplicateCache();
            _rb.position = position;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            _rb.linearVelocity = Vector2.zero;
            _rb.angularVelocity = 0f;
            _isGrounded = false;
            _coyoteTicks = 0;
            _jumpBufferTicks = 0;
            _kickBufferTicks = 0;
            _kickCooldownTicks = 0;
            _kickAnimTicks = 0;
            _kickHasConnectedThisSwing = false;
            _lastVisualVelocity = Vector2.zero;

            if (_visualRoot != null)
                _visualRoot.localPosition = Vector3.zero;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            // Responsive upward header boost when jumping upward into the ball
            if (_config == null)
                return;

            if (!collision.gameObject.TryGetComponent(out BallController ball))
                return;

            if (_rb.linearVelocity.y > 1.5f && ball.PhysicsPosition.y > _rb.position.y + 0.35f)
            {
                Vector2 dir = (ball.PhysicsPosition - _rb.position).normalized;
                Vector2 boost = new Vector2(
                    dir.x * _config.HeaderImpulseBoost * 1.15f + FacingSign * 1.6f,
                    _config.HeaderImpulseBoost);
                ball.ApplyHeaderBoost(boost, Team.Value);
            }
        }
    }
}
