using NetworkHeadBall.Gameplay;
using NetworkHeadBall.Networking;
using UnityEngine;
using UnityEngine.Rendering;

namespace NetworkHeadBall.Presentation
{
    /// <summary>
    /// Visual-only procedural 2D character animator completely decoupled from authoritative physics.
    /// Drives a ground-anchored hierarchical rig (RigRoot -> BodyRoot -> Legs + TorsoPivot -> Arms & Head)
    /// with elastic second-order squash-and-stretch, overlapping head inertia, dynamic ground shadow,
    /// and expressive animations across Idle, Running (forward & backpedal), Jumping/Apex/Falling,
    /// Landing crouch recovery, Ground & Aerial Kicking, Goal Celebration, Victory, and Defeat.
    /// </summary>
    public class CharacterAnimator2D : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerController _player;
        [SerializeField] private Transform _rigRoot;
        [SerializeField] private Transform _bodyRoot;
        [SerializeField] private Transform _torsoPivot;
        [SerializeField] private Transform _headPivot;
        [SerializeField] private Transform _armBackPivot;
        [SerializeField] private Transform _armFrontPivot;
        [SerializeField] private Transform _legBackPivot;
        [SerializeField] private Transform _legFrontPivot;
        [SerializeField] private Transform _groundShadow;
        [SerializeField] private SpriteRenderer _groundShadowRenderer;

        [Header("Visual Scaling & Facing")]
        [SerializeField] private float _baseRigScale = 0.202f;
        [SerializeField] private int _defaultFacingSign = 1;

        // Ground shadow defaults matched to enlarged character footprint
        private static readonly Vector2 ShadowBaseScale = new Vector2(1.42f, 0.28f);
        private const float ShadowBaseAlpha = 0.36f;
        private const float ShadowFloorOffsetY = 0.03f;

        // Effective hip-to-cleat length in RigRoot units (used for grounded stance trigonometry)
        private const float LegLengthRigUnits = 4.22f;

        private const float KickVisualDuration = 0.30f;
        private const float LandRecoveryDuration = 0.20f;

        // Animation state timers & accumulators
        private float _animTime;
        private float _runCycle;
        private float _runBlend;
        private float _runDustTimer;
        private float _kickVisualTimer;
        private float _kickStrength = 1f;
        private bool _kickWasAerial;
        private bool _wasPlayerKicking;
        private float _landTimer;
        private float _landStrength;
        private float _smoothedVelX;
        private float _smoothedVelY;

        // Elastic second-order squash & stretch spring (anchored at ground plane via RigRoot)
        private Vector2 _squash = Vector2.one;
        private Vector2 _squashVel;

        // Secondary head inertia state for overlapping action
        private float _headAngleCurrent;
        private float _headAngleVel;

        // Current smoothed rig state
        private Vector3 _bodyBasePos;
        private Vector3 _torsoBasePos;
        private Vector3 _headBasePos;
        private Vector3 _armBackBasePos;
        private Vector3 _armFrontBasePos;
        private Vector3 _legBackBasePos;
        private Vector3 _legFrontBasePos;
        private bool _cachedBasePos;
        private bool _isHeadless;

        private struct RigPose
        {
            public float BodyBobY;
            public float BodyShiftX;
            public float TorsoAngle;
            public float HeadAngle;
            public float HeadBobY;
            public float ArmBackAngle;
            public float ArmFrontAngle;
            public float LegBackAngle;
            public float LegFrontAngle;
            public float LegBackOffY;
            public float LegFrontOffY;
        }

        private void Awake()
        {
            _isHeadless = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;
            if (_player == null)
                _player = GetComponentInParent<PlayerController>();

            CacheBasePositions();
        }

        private void CacheBasePositions()
        {
            if (_cachedBasePos)
                return;

            if (_bodyRoot != null) _bodyBasePos = _bodyRoot.localPosition;
            if (_torsoPivot != null) _torsoBasePos = _torsoPivot.localPosition;
            if (_headPivot != null) _headBasePos = _headPivot.localPosition;
            if (_armBackPivot != null) _armBackBasePos = _armBackPivot.localPosition;
            if (_armFrontPivot != null) _armFrontBasePos = _armFrontPivot.localPosition;
            if (_legBackPivot != null) _legBackBasePos = _legBackPivot.localPosition;
            if (_legFrontPivot != null) _legFrontBasePos = _legFrontPivot.localPosition;
            _cachedBasePos = true;
        }

        public void SetRigReferences(
            PlayerController player,
            Transform rigRoot,
            Transform bodyRoot,
            Transform torso,
            Transform head,
            Transform armBack,
            Transform armFront,
            Transform legBack,
            Transform legFront,
            Transform groundShadow,
            SpriteRenderer groundShadowRenderer,
            float baseRigScale,
            int defaultFacingSign)
        {
            _player = player;
            _rigRoot = rigRoot;
            _bodyRoot = bodyRoot;
            _torsoPivot = torso;
            _headPivot = head;
            _armBackPivot = armBack;
            _armFrontPivot = armFront;
            _legBackPivot = legBack;
            _legFrontPivot = legFront;
            _groundShadow = groundShadow;
            _groundShadowRenderer = groundShadowRenderer;
            _baseRigScale = baseRigScale;
            _defaultFacingSign = defaultFacingSign >= 0 ? 1 : -1;
            _cachedBasePos = false;
            CacheBasePositions();
        }

        private void OnEnable()
        {
            if (_player == null)
                return;

            _player.OnJumpPerformed += HandleJump;
            _player.OnLanded += HandleLand;
            _player.OnKickSwung += HandleKickSwing;
            _player.OnKickConnected += HandleKickConnected;
        }

        private void OnDisable()
        {
            if (_player == null)
                return;

            _player.OnJumpPerformed -= HandleJump;
            _player.OnLanded -= HandleLand;
            _player.OnKickSwung -= HandleKickSwing;
            _player.OnKickConnected -= HandleKickConnected;
        }

        private int ResolveFacingSign()
        {
            if (_player != null && _player.IsSpawned)
                return _player.FacingSign;
            return _defaultFacingSign >= 0 ? 1 : -1;
        }

        private void HandleJump()
        {
            if (_isHeadless)
                return;

            _landTimer = 0f;
            ImpulseSquash(0.84f, 1.18f, new Vector2(-0.5f, 1.4f));
            AudioManager.Instance?.Play(SfxType.Jump, _player.IsOwner ? 0.90f : 0.65f);
            Vector2 feetPos = (Vector2)_player.transform.position + Vector2.down * ArenaBounds.PlayerHalfHeight;
            VfxManager.Instance?.SpawnLandingDust(feetPos, 0.72f);
        }

        private void HandleLand(float impactSpeed)
        {
            if (_isHeadless)
                return;

            float strength = Mathf.Clamp(impactSpeed / 12.5f, 0.38f, 1.25f);
            _landStrength = strength;
            _landTimer = LandRecoveryDuration;

            ImpulseSquash(
                1f + 0.21f * strength,
                1f - 0.18f * strength,
                new Vector2(0.8f * strength, -1.2f * strength));

            AudioManager.Instance?.Play(SfxType.Landing, (_player.IsOwner ? 0.85f : 0.55f) * Mathf.Clamp01(0.45f + 0.55f * strength));
            Vector2 feetPos = (Vector2)_player.transform.position + Vector2.down * ArenaBounds.PlayerHalfHeight;
            VfxManager.Instance?.SpawnLandingDust(feetPos, strength);
        }

        private void HandleKickSwing()
        {
            if (_isHeadless)
                return;

            _kickVisualTimer = KickVisualDuration;
            _kickStrength = 1.0f;
            _kickWasAerial = _player != null && !_player.IsGrounded;
            ImpulseSquash(1.09f, 0.93f, new Vector2(0.6f, -0.4f));
            VfxManager.Instance?.SpawnKickSwoosh(_player.transform.position, ResolveFacingSign());
        }

        private void HandleKickConnected(Vector2 ballPos, Vector2 kickVel, bool isPowerShot)
        {
            if (_isHeadless)
                return;

            _kickStrength = isPowerShot ? 1.22f : 1.08f;
            ImpulseSquash(
                isPowerShot ? 1.20f : 1.14f,
                isPowerShot ? 0.84f : 0.89f,
                new Vector2(1.1f, -0.9f));

            if (_player.IsOwner)
                CameraFeedbackController.Instance?.TriggerKickShake(isPowerShot);
        }

        private void ImpulseSquash(float x, float y, Vector2 velImpulse)
        {
            _squash = new Vector2(Mathf.Clamp(x, 0.74f, 1.28f), Mathf.Clamp(y, 0.74f, 1.28f));
            _squashVel = velImpulse;
        }

        private void UpdateElasticSpring(float dt)
        {
            // Underdamped harmonic spring for lively arcade bounce-back without instability
            const float stiffness = 260f;
            const float damping = 18.5f;

            Vector2 accel = (Vector2.one - _squash) * stiffness - _squashVel * damping;
            _squashVel += accel * dt;
            _squash += _squashVel * dt;

            _squash.x = Mathf.Clamp(_squash.x, 0.74f, 1.28f);
            _squash.y = Mathf.Clamp(_squash.y, 0.74f, 1.28f);
        }

        private void LateUpdate()
        {
            if (_isHeadless || _player == null || _rigRoot == null)
                return;

            CacheBasePositions();
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f)
                return;

            _animTime += dt;

            // Mirror remote player kick state if event wasn't locally fired on a reconciled tick
            bool playerKickingNow = _player.IsKicking;
            if (playerKickingNow && !_wasPlayerKicking && _kickVisualTimer <= 0.02f)
            {
                _kickVisualTimer = KickVisualDuration;
                _kickStrength = 1.0f;
                _kickWasAerial = !_player.IsGrounded;
                ImpulseSquash(1.08f, 0.94f, new Vector2(0.5f, -0.3f));
            }
            _wasPlayerKicking = playerKickingNow;

            if (_kickVisualTimer > 0f)
                _kickVisualTimer = Mathf.Max(0f, _kickVisualTimer - dt);

            if (_landTimer > 0f)
                _landTimer = Mathf.Max(0f, _landTimer - dt);

            UpdateElasticSpring(dt);

            int facing = ResolveFacingSign();

            // Subtle airborne stretch proportional to vertical velocity
            float airStretchY = 1f;
            float airStretchX = 1f;
            if (!_player.IsGrounded)
            {
                float vyNorm = Mathf.Clamp(_smoothedVelY / 15f, -0.7f, 0.9f);
                airStretchY = 1f + Mathf.Abs(vyNorm) * 0.07f;
                airStretchX = 1f / Mathf.Sqrt(airStretchY);
            }

            _rigRoot.localScale = new Vector3(
                facing * _baseRigScale * _squash.x * airStretchX,
                _baseRigScale * _squash.y * airStretchY,
                1f);

            UpdateGroundShadow();

            // Determine high-level presentation state
            MatchNetworkManager match = MatchNetworkManager.Instance;
            MatchState matchState = match != null ? match.CurrentMatchState : MatchState.Playing;

            if (matchState == MatchState.MatchEnded && match != null)
            {
                TeamSide winner = match.WinnerTeam.Value;
                if (winner == _player.PlayerTeam || winner == TeamSide.None)
                    AnimateVictory(dt);
                else
                    AnimateDefeat(dt);
                return;
            }

            if (matchState == MatchState.GoalScored && match != null && match.LastScoringTeam.Value == _player.PlayerTeam)
            {
                AnimateGoalCelebration(dt);
                return;
            }

            AnimateGameplayPose(dt, facing);
        }

        private void UpdateGroundShadow()
        {
            if (_groundShadow == null)
                return;

            // Anchor shadow cleanly to the pitch floor regardless of jump height
            float visualY = transform.position.y;
            float feetWorldY = visualY - ArenaBounds.PlayerHalfHeight;
            float heightAbovePitch = Mathf.Max(0f, feetWorldY - ArenaBounds.PitchFloorY);

            Vector3 worldPos = _groundShadow.position;
            worldPos.x = transform.position.x;
            worldPos.y = ArenaBounds.PitchFloorY + ShadowFloorOffsetY;
            _groundShadow.position = worldPos;

            float heightScale = Mathf.Clamp(1f - heightAbovePitch * 0.13f, 0.42f, 1f);
            float squashWidth = Mathf.Lerp(1f, _squash.x, 0.45f);
            _groundShadow.localScale = new Vector3(
                ShadowBaseScale.x * heightScale * squashWidth,
                ShadowBaseScale.y * heightScale,
                1f);

            if (_groundShadowRenderer != null)
            {
                Color c = _groundShadowRenderer.color;
                c.a = ShadowBaseAlpha * Mathf.Clamp(1f - heightAbovePitch * 0.17f, 0.25f, 1f);
                _groundShadowRenderer.color = c;
            }
        }

        private void AnimateGameplayPose(float dt, int facing)
        {
            Vector2 rawVel = _player.CurrentVelocity;
            float velLerp = 1f - Mathf.Exp(-24f * dt);
            _smoothedVelX = Mathf.Lerp(_smoothedVelX, rawVel.x, velLerp);
            _smoothedVelY = Mathf.Lerp(_smoothedVelY, rawVel.y, velLerp);

            bool grounded = _player.IsGrounded;
            float speedX = Mathf.Abs(_smoothedVelX);
            float forwardSpeed = _smoothedVelX * facing;

            // Smooth run blend weight so start/stop transitions are silky
            float targetRunBlend = (grounded && speedX > 0.35f) ? Mathf.Clamp01((speedX - 0.35f) / 4.2f) : 0f;
            _runBlend = Mathf.MoveTowards(_runBlend, targetRunBlend, dt * 7.5f);

            RigPose pose = default;

            if (!grounded)
            {
                pose = EvaluateAirbornePose(_smoothedVelY, forwardSpeed);
            }
            else
            {
                RigPose idlePose = EvaluateIdlePose();
                if (_runBlend > 0.001f)
                {
                    RigPose runPose = EvaluateRunPose(dt, speedX, forwardSpeed, _smoothedVelX);
                    pose = LerpPose(idlePose, runPose, _runBlend);
                }
                else
                {
                    pose = idlePose;
                }

                // Overlay juicy grounded landing crouch recovery
                if (_landTimer > 0f)
                {
                    ApplyLandingOverlay(ref pose);
                }
            }

            // Overlay expressive kicking animation (ground driven or aerial volley)
            if (_kickVisualTimer > 0f)
            {
                ApplyKickOverlay(ref pose, grounded);
            }

            float poseSharpness = _kickVisualTimer > 0f ? 28f : (grounded ? 20f : 15f);
            ApplyRigPose(pose, dt, poseSharpness);
        }

        private RigPose EvaluateIdlePose()
        {
            // Energetic athletic striker ready-bounce (subtle double-harmonic breathing, feet glued to ground)
            float t = _animTime * 3.8f;
            float breathe = Mathf.Sin(t);
            float microBounce = Mathf.Sin(t * 2f) * 0.25f;

            // Slight stance spread with exact trigonometric hip height so cleats stay locked at y = 0
            float stanceAngle = 3.5f + breathe * 1.2f;
            float hipDrop = -LegLengthRigUnits * (1f - Mathf.Cos(stanceAngle * Mathf.Deg2Rad));

            return new RigPose
            {
                BodyBobY = hipDrop + (breathe * 0.06f + microBounce * 0.03f),
                BodyShiftX = breathe * 0.04f,
                TorsoAngle = -2.5f + breathe * 1.8f,
                HeadAngle = 2.5f + Mathf.Sin(t - 0.55f) * 2.6f,
                HeadBobY = Mathf.Sin(t - 0.45f) * 0.07f,
                ArmBackAngle = 10f + breathe * 5.5f,
                ArmFrontAngle = -8f - breathe * 4.5f,
                LegBackAngle = stanceAngle,
                LegFrontAngle = -stanceAngle,
                LegBackOffY = 0f,
                LegFrontOffY = 0f
            };
        }

        private RigPose EvaluateRunPose(float dt, float speedX, float forwardSpeed, float velX)
        {
            bool isForward = forwardSpeed >= -0.25f;
            float runDir = isForward ? 1f : -1f;
            float normSpeed = Mathf.Clamp01(speedX / 8.5f);

            // Crisp arcade stride cadence scaled to ground speed
            float cycleRate = (10.5f + 7.5f * normSpeed) * runDir;
            _runCycle += dt * cycleRate;

            float s = Mathf.Sin(_runCycle);
            float c = Mathf.Cos(_runCycle);
            // Flight bounce peaks when legs are widest apart (|s| near 1), lowest at passing contact (|s| near 0)
            float flight = Mathf.Abs(s);

            float strideAmp = (isForward ? 44f : 34f) * (0.45f + 0.55f * normSpeed);
            float legBackAngle = s * strideAmp;
            float legFrontAngle = -s * strideAmp * 0.94f;

            // Lift only the swinging leg smoothly so cleats graze the grass cleanly instead of clipping below it
            float backLift = Mathf.Max(0f, s) * 0.24f + Mathf.Max(0f, -s) * 0.14f;
            float frontLift = Mathf.Max(0f, -s) * 0.24f + Mathf.Max(0f, s) * 0.14f;

            // Athletic forward lean when charging, upright/defensive tilt when backpedaling
            float torsoLean = isForward
                ? -(6f + 6.5f * normSpeed) + c * 2.2f
                : (3.5f + 2.5f * normSpeed) + c * 1.8f;

            // Counter-rotate head to keep eyes locked onto opponent and ball
            float headCounter = isForward
                ? (5.5f + 4.5f * normSpeed) + Mathf.Sin(_runCycle - 0.5f) * 3.5f
                : -3.0f + Mathf.Sin(_runCycle - 0.5f) * 2.8f;

            float armAmp = (isForward ? 44f : 30f) * (0.45f + 0.55f * normSpeed);

            // Spawn subtle grass dust puffs on strong foot-plant push-offs
            _runDustTimer -= dt;
            if (_runDustTimer <= 0f && normSpeed > 0.45f)
            {
                _runDustTimer = 0.22f;
                Vector2 feetPos = (Vector2)_player.transform.position + Vector2.down * ArenaBounds.PlayerHalfHeight;
                VfxManager.Instance?.SpawnRunDust(feetPos, velX > 0f ? 1 : -1);
            }

            return new RigPose
            {
                BodyBobY = flight * (0.26f * (0.5f + 0.5f * normSpeed)) - 0.04f,
                BodyShiftX = isForward ? 0.14f * normSpeed : -0.08f * normSpeed,
                TorsoAngle = torsoLean,
                HeadAngle = headCounter,
                HeadBobY = Mathf.Abs(Mathf.Sin(_runCycle - 0.35f)) * 0.14f,
                ArmBackAngle = -s * armAmp + (isForward ? 8f : 14f),
                ArmFrontAngle = s * armAmp + (isForward ? -4f : -12f),
                LegBackAngle = legBackAngle,
                LegFrontAngle = legFrontAngle,
                LegBackOffY = backLift * normSpeed,
                LegFrontOffY = frontLift * normSpeed
            };
        }

        private RigPose EvaluateAirbornePose(float velY, float forwardSpeed)
        {
            // Continuous 0..1 blend from Falling (0) through Apex (0.5) to Rising (1)
            float riseFactor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-8.5f, 8.5f, velY));
            float horizTilt = Mathf.Clamp(forwardSpeed / 10f, -1f, 1f);

            // Rising pose: energetic athletic tuck & lead arm raised
            // Falling pose: open balanced landing anticipation
            return new RigPose
            {
                BodyBobY = Mathf.Lerp(-0.04f, 0.22f, riseFactor),
                BodyShiftX = horizTilt * 0.14f,
                TorsoAngle = Mathf.Lerp(6f, -8f, riseFactor) - horizTilt * 4f,
                HeadAngle = Mathf.Lerp(-7f, 10f, riseFactor) + horizTilt * 3f,
                HeadBobY = Mathf.Lerp(-0.08f, 0.12f, riseFactor),
                ArmBackAngle = Mathf.Lerp(74f, 98f, riseFactor),
                ArmFrontAngle = Mathf.Lerp(-60f, -44f, riseFactor),
                LegBackAngle = Mathf.Lerp(-10f, 34f, riseFactor) + horizTilt * 6f,
                LegFrontAngle = Mathf.Lerp(14f, -24f, riseFactor) + horizTilt * 4f,
                LegBackOffY = Mathf.Lerp(0.06f, 0.32f, riseFactor),
                LegFrontOffY = Mathf.Lerp(0.04f, 0.18f, riseFactor)
            };
        }

        private void ApplyLandingOverlay(ref RigPose pose)
        {
            // Normalized progress 0 -> 1 over LandRecoveryDuration
            float p = 1f - (_landTimer / LandRecoveryDuration);
            // Quick drop in first 30%, smooth elastic rise in remaining 70%
            float weight = p < 0.30f
                ? Mathf.SmoothStep(0f, 1f, p / 0.30f)
                : 1f - Mathf.SmoothStep(0f, 1f, (p - 0.30f) / 0.70f);
            weight *= Mathf.Clamp(_landStrength, 0.4f, 1.2f);

            float crouchSpread = 15f * weight;
            // Keep cleats firmly anchored on the pitch during crouch via leg cosine projection
            float hipDrop = -LegLengthRigUnits * (1f - Mathf.Cos(crouchSpread * Mathf.Deg2Rad));

            pose.BodyBobY = Mathf.Min(pose.BodyBobY, hipDrop);
            pose.TorsoAngle = Mathf.Lerp(pose.TorsoAngle, -10f * Mathf.Clamp01(weight), weight * 0.85f);
            pose.HeadAngle += 6f * weight;
            pose.HeadBobY -= 0.14f * weight;
            pose.ArmBackAngle = Mathf.Lerp(pose.ArmBackAngle, -22f, weight * 0.75f);
            pose.ArmFrontAngle = Mathf.Lerp(pose.ArmFrontAngle, -24f, weight * 0.75f);
            pose.LegBackAngle = Mathf.Lerp(pose.LegBackAngle, crouchSpread, weight * 0.85f);
            pose.LegFrontAngle = Mathf.Lerp(pose.LegFrontAngle, -crouchSpread, weight * 0.85f);
            pose.LegBackOffY *= (1f - weight * 0.9f);
            pose.LegFrontOffY *= (1f - weight * 0.9f);
        }

        private void ApplyKickOverlay(ref RigPose pose, bool grounded)
        {
            // 3-phase arcade kick: Anticipation wind-up -> Explosive whip -> Elastic follow-through
            float p = 1f - (_kickVisualTimer / KickVisualDuration); // 0 -> 1
            bool aerial = _kickWasAerial || !grounded;
            float peakLegAngle = (aerial ? 84f : 74f) * Mathf.Clamp(_kickStrength, 0.95f, 1.15f);

            float kickLegAngle;
            float kickLegLift;
            float plantLegAngle;
            float torsoBias;
            float armBackBias;
            float armFrontBias;
            float bodyShiftX;
            float blendWeight;

            if (p < 0.20f)
            {
                // Phase 1: Snappy anticipation wind-up
                float t = p / 0.20f;
                float easeIn = t * t;
                kickLegAngle = Mathf.Lerp(0f, -48f, easeIn);
                kickLegLift = Mathf.Lerp(0f, 0.22f, easeIn);
                plantLegAngle = Mathf.Lerp(pose.LegFrontAngle, 6f, easeIn);
                torsoBias = Mathf.Lerp(0f, 11f, easeIn);
                armBackBias = Mathf.Lerp(0f, 44f, easeIn);
                armFrontBias = Mathf.Lerp(0f, -38f, easeIn);
                bodyShiftX = Mathf.Lerp(0f, -0.14f, easeIn);
                blendWeight = easeIn;
            }
            else if (p < 0.56f)
            {
                // Phase 2: Explosive forward whip! (Leg_SideView drives straight toward the ball!)
                float t = (p - 0.20f) / 0.36f;
                float easeOut = 1f - (1f - t) * (1f - t) * (1f - t);
                kickLegAngle = Mathf.Lerp(-48f, peakLegAngle, easeOut);
                kickLegLift = Mathf.Lerp(0.22f, 0.34f, easeOut);
                plantLegAngle = Mathf.Lerp(6f, aerial ? -26f : -12f, easeOut);
                // Counter-lean torso slightly back on high kick follow-through for iconic arcade silhouette
                torsoBias = Mathf.Lerp(11f, aerial ? 14f : 5f, easeOut);
                armBackBias = Mathf.Lerp(44f, -44f, easeOut);
                armFrontBias = Mathf.Lerp(-38f, 52f, easeOut);
                bodyShiftX = Mathf.Lerp(-0.14f, 0.24f, easeOut);
                blendWeight = 1f;
            }
            else
            {
                // Phase 3: Smooth elastic follow-through recovery
                float t = (p - 0.56f) / 0.44f;
                float ease = Mathf.SmoothStep(0f, 1f, t);
                kickLegAngle = Mathf.Lerp(peakLegAngle, pose.LegBackAngle, ease);
                kickLegLift = Mathf.Lerp(0.34f, pose.LegBackOffY, ease);
                plantLegAngle = Mathf.Lerp(aerial ? -26f : -12f, pose.LegFrontAngle, ease);
                torsoBias = Mathf.Lerp(aerial ? 14f : 5f, 0f, ease);
                armBackBias = Mathf.Lerp(-44f, 0f, ease);
                armFrontBias = Mathf.Lerp(52f, 0f, ease);
                bodyShiftX = Mathf.Lerp(0.24f, 0f, ease);
                blendWeight = 1f - ease;
            }

            // LegBack is the lead/side-view kicking boot!
            pose.LegBackAngle = Mathf.Lerp(pose.LegBackAngle, kickLegAngle, Mathf.Max(blendWeight, 0.25f));
            pose.LegBackOffY = Mathf.Max(pose.LegBackOffY, kickLegLift);

            if (grounded)
            {
                // Keep plant foot firmly grounded during kick
                pose.LegFrontAngle = Mathf.Lerp(pose.LegFrontAngle, plantLegAngle, blendWeight);
                pose.LegFrontOffY *= (1f - blendWeight);
                float plantDrop = -LegLengthRigUnits * (1f - Mathf.Cos(pose.LegFrontAngle * Mathf.Deg2Rad));
                pose.BodyBobY = Mathf.Lerp(pose.BodyBobY, plantDrop, blendWeight);
            }
            else
            {
                pose.LegFrontAngle = Mathf.Lerp(pose.LegFrontAngle, plantLegAngle, blendWeight);
            }

            pose.BodyShiftX += bodyShiftX;
            pose.TorsoAngle = Mathf.Lerp(pose.TorsoAngle, torsoBias, blendWeight * 0.85f);
            pose.HeadAngle = Mathf.Lerp(pose.HeadAngle, -torsoBias * 0.45f + 4f, blendWeight * 0.75f);
            pose.ArmBackAngle = Mathf.Lerp(pose.ArmBackAngle, armBackBias, blendWeight * 0.9f);
            pose.ArmFrontAngle = Mathf.Lerp(pose.ArmFrontAngle, armFrontBias, blendWeight * 0.9f);
        }

        private void AnimateGoalCelebration(float dt)
        {
            float hopPhase = _animTime * 9.5f;
            float hop = Mathf.Abs(Mathf.Sin(hopPhase));
            float wave = Mathf.Sin(_animTime * 13f);

            // Subtle joyful stretch at hop peak
            float hopStretch = 1f + (hop - 0.35f) * 0.08f;
            _squash = Vector2.Lerp(_squash, new Vector2(1f / Mathf.Sqrt(hopStretch), hopStretch), 1f - Mathf.Exp(-14f * dt));

            RigPose pose = new RigPose
            {
                BodyBobY = hop * 0.72f,
                BodyShiftX = wave * 0.08f,
                TorsoAngle = wave * 7f,
                HeadAngle = 8f - wave * 8f,
                HeadBobY = hop * 0.16f,
                ArmBackAngle = 128f + wave * 18f,
                ArmFrontAngle = -132f - wave * 18f,
                LegBackAngle = 22f * hop + 4f,
                LegFrontAngle = -18f * hop - 4f,
                LegBackOffY = hop * 0.20f,
                LegFrontOffY = hop * 0.16f
            };

            ApplyRigPose(pose, dt, 18f);
        }

        private void AnimateVictory(float dt)
        {
            float hop = Mathf.Abs(Mathf.Sin(_animTime * 6.8f));
            float cheer = Mathf.Sin(_animTime * 8.5f);

            RigPose pose = new RigPose
            {
                BodyBobY = hop * 0.52f,
                BodyShiftX = cheer * 0.06f,
                TorsoAngle = cheer * 5.5f,
                HeadAngle = 6f + cheer * 6f,
                HeadBobY = hop * 0.14f,
                ArmBackAngle = 132f + cheer * 16f,
                ArmFrontAngle = -134f - cheer * 16f,
                LegBackAngle = 14f * hop + 4f,
                LegFrontAngle = -12f * hop - 4f,
                LegBackOffY = hop * 0.14f,
                LegFrontOffY = hop * 0.12f
            };

            ApplyRigPose(pose, dt, 14f);
        }

        private void AnimateDefeat(float dt)
        {
            float sigh = Mathf.Sin(_animTime * 2.1f);
            float stanceAngle = 5f;
            float hipDrop = -LegLengthRigUnits * (1f - Mathf.Cos(stanceAngle * Mathf.Deg2Rad));

            RigPose pose = new RigPose
            {
                BodyBobY = hipDrop - 0.06f + sigh * 0.05f,
                BodyShiftX = 0.06f,
                TorsoAngle = -14f + sigh * 2.2f,
                HeadAngle = -18f + Mathf.Sin(_animTime * 2.1f - 0.6f) * 3.0f,
                HeadBobY = -0.10f + sigh * 0.05f,
                ArmBackAngle = -14f + sigh * 2f,
                ArmFrontAngle = 16f - sigh * 2f,
                LegBackAngle = stanceAngle,
                LegFrontAngle = -stanceAngle,
                LegBackOffY = 0f,
                LegFrontOffY = 0f
            };

            ApplyRigPose(pose, dt, 8f);
        }

        private static RigPose LerpPose(in RigPose a, in RigPose b, float t)
        {
            return new RigPose
            {
                BodyBobY = Mathf.Lerp(a.BodyBobY, b.BodyBobY, t),
                BodyShiftX = Mathf.Lerp(a.BodyShiftX, b.BodyShiftX, t),
                TorsoAngle = Mathf.Lerp(a.TorsoAngle, b.TorsoAngle, t),
                HeadAngle = Mathf.Lerp(a.HeadAngle, b.HeadAngle, t),
                HeadBobY = Mathf.Lerp(a.HeadBobY, b.HeadBobY, t),
                ArmBackAngle = Mathf.Lerp(a.ArmBackAngle, b.ArmBackAngle, t),
                ArmFrontAngle = Mathf.Lerp(a.ArmFrontAngle, b.ArmFrontAngle, t),
                LegBackAngle = Mathf.Lerp(a.LegBackAngle, b.LegBackAngle, t),
                LegFrontAngle = Mathf.Lerp(a.LegFrontAngle, b.LegFrontAngle, t),
                LegBackOffY = Mathf.Lerp(a.LegBackOffY, b.LegBackOffY, t),
                LegFrontOffY = Mathf.Lerp(a.LegFrontOffY, b.LegFrontOffY, t)
            };
        }

        private void ApplyRigPose(in RigPose target, float dt, float sharpness)
        {
            // Frame-rate independent exponential smoothing
            float t = 1f - Mathf.Exp(-sharpness * dt);
            float limbT = 1f - Mathf.Exp(-(sharpness * 1.15f) * dt);

            if (_bodyRoot != null)
            {
                Vector3 bodyTarget = _bodyBasePos + new Vector3(target.BodyShiftX, target.BodyBobY, 0f);
                _bodyRoot.localPosition = Vector3.Lerp(_bodyRoot.localPosition, bodyTarget, t);
            }

            if (_torsoPivot != null)
            {
                _torsoPivot.localPosition = Vector3.Lerp(_torsoPivot.localPosition, _torsoBasePos, t);
                _torsoPivot.localRotation = Quaternion.Slerp(
                    _torsoPivot.localRotation,
                    Quaternion.Euler(0f, 0f, target.TorsoAngle),
                    t);
            }

            if (_headPivot != null)
            {
                // Slight spring lag on the oversized head gives expressive secondary motion
                _headAngleCurrent = Mathf.SmoothDampAngle(_headAngleCurrent, target.HeadAngle, ref _headAngleVel, 0.065f, 540f, dt);
                Vector3 headTarget = _headBasePos + new Vector3(0f, target.HeadBobY, 0f);
                _headPivot.localPosition = Vector3.Lerp(_headPivot.localPosition, headTarget, t);
                _headPivot.localRotation = Quaternion.Euler(0f, 0f, _headAngleCurrent);
            }

            if (_armBackPivot != null)
            {
                _armBackPivot.localPosition = Vector3.Lerp(_armBackPivot.localPosition, _armBackBasePos, limbT);
                _armBackPivot.localRotation = Quaternion.Slerp(
                    _armBackPivot.localRotation,
                    Quaternion.Euler(0f, 0f, target.ArmBackAngle),
                    limbT);
            }

            if (_armFrontPivot != null)
            {
                _armFrontPivot.localPosition = Vector3.Lerp(_armFrontPivot.localPosition, _armFrontBasePos, limbT);
                _armFrontPivot.localRotation = Quaternion.Slerp(
                    _armFrontPivot.localRotation,
                    Quaternion.Euler(0f, 0f, target.ArmFrontAngle),
                    limbT);
            }

            if (_legBackPivot != null)
            {
                Vector3 legBackTarget = _legBackBasePos + new Vector3(0f, target.LegBackOffY, 0f);
                _legBackPivot.localPosition = Vector3.Lerp(_legBackPivot.localPosition, legBackTarget, limbT);
                _legBackPivot.localRotation = Quaternion.Slerp(
                    _legBackPivot.localRotation,
                    Quaternion.Euler(0f, 0f, target.LegBackAngle),
                    limbT);
            }

            if (_legFrontPivot != null)
            {
                Vector3 legFrontTarget = _legFrontBasePos + new Vector3(0f, target.LegFrontOffY, 0f);
                _legFrontPivot.localPosition = Vector3.Lerp(_legFrontPivot.localPosition, legFrontTarget, limbT);
                _legFrontPivot.localRotation = Quaternion.Slerp(
                    _legFrontPivot.localRotation,
                    Quaternion.Euler(0f, 0f, target.LegFrontAngle),
                    limbT);
            }
        }
    }
}
