using HeadBall.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace HeadBall.Tests
{
    public sealed class MatchSimulationTests
    {
        private GameplaySettings _settings;
        private MatchSimulation _server;
        private WorldState _state;

        [SetUp]
        public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance<GameplaySettings>();
            _server = new MatchSimulation(_settings, true);
            _state = _server.CreateInitialState();
            _server.SetConnected(ref _state, TeamSide.Blue, true);
            _server.SetConnected(ref _state, TeamSide.Red, true);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_settings);

        private void Run(int ticks, PlayerButtons blue = PlayerButtons.None, PlayerButtons red = PlayerButtons.None)
        {
            for (int i = 0; i < ticks; i++) _server.Step(ref _state, blue, red);
        }

        private void RunToKickoff()
        {
            for (int i = 0; i < 1000 && _state.Match.Phase != MatchPhase.Playing; i++) Run(1);
            Assert.AreEqual(MatchPhase.Playing, _state.Match.Phase);
        }

        private int CountEvents(SimulationEventType type)
        {
            int count = 0;
            for (int i = 0; i < _server.Events.Count; i++)
                if (_server.Events[i].Type == type) count++;
            return count;
        }

        /// <summary>Random but reproducible button mashing.</summary>
        private static PlayerButtons RandomInput(System.Random random, PlayerButtons previous)
        {
            PlayerButtons held = previous & PlayerButtons.HeldMask;
            if (random.Next(12) == 0) held = (PlayerButtons)random.Next(8);
            if (random.Next(25) == 0) held |= PlayerButtons.JumpPressed | PlayerButtons.JumpHeld;
            if (random.Next(18) == 0) held |= PlayerButtons.KickPressed;
            return held;
        }

        [Test]
        public void MatchStartsWithCountdownOnceBothPlayersAreConnected()
        {
            Assert.AreEqual(MatchPhase.Countdown, _state.Match.Phase);
            Assert.AreEqual(_settings.Match.StartCountdownSeconds * 60, _state.Match.PhaseTicks);
            Vector2 blue = _state.Blue.Position;
            Run(30, PlayerButtons.Right | PlayerButtons.JumpPressed);
            Assert.AreEqual(blue, _state.Blue.Position, "players must be locked during the countdown");
        }

        [Test]
        public void SameInputsAlwaysProduceTheSameWorld()
        {
            var replay = new MatchSimulation(_settings, true);
            WorldState copy = _state;
            var random = new System.Random(1234);
            PlayerButtons blue = 0, red = 0;
            for (int i = 0; i < 20000; i++)
            {
                blue = RandomInput(random, blue);
                red = RandomInput(random, red);
                _server.Step(ref _state, blue, red);
                replay.Step(ref copy, blue, red);
                Assert.AreEqual(_state, copy, $"diverged at step {i}");
            }
        }

        [Test]
        public void PredictingClientMatchesServerUntilAnOutcomeIsDecided()
        {
            var client = new MatchSimulation(_settings, false);
            WorldState predicted = _state;
            var random = new System.Random(99);
            PlayerButtons blue = 0, red = 0;
            for (int i = 0; i < 20000; i++)
            {
                blue = RandomInput(random, blue);
                red = RandomInput(random, red);
                MatchPhase before = _state.Match.Phase;
                _server.Step(ref _state, blue, red);
                client.Step(ref predicted, blue, red);
                if (_state.Match.Phase != before && _state.Match.Phase != MatchPhase.Playing) predicted = _state;
                Assert.AreEqual(_state, predicted, $"diverged at step {i}");
            }
        }

        [Test]
        public void GoalCountsExactlyOnceAndResetsTheKickoff()
        {
            RunToKickoff();
            byte resetId = _state.Match.ResetId;
            _state.Ball.Position = new Vector2(6.6f, 1f);
            _state.Ball.Velocity = new Vector2(14f, 0f);
            Run(90);
            Assert.AreEqual(1, _state.Match.BlueScore);
            Assert.AreEqual(0, _state.Match.RedScore);
            Assert.AreEqual(MatchPhase.GoalScored, _state.Match.Phase);
            Assert.AreEqual(TeamSide.Blue, _state.Match.LastScorer);

            Run(GameplaySettings.SecondsToTicks(_settings.Match.GoalCelebrationSeconds) - 85);
            Assert.AreEqual(MatchPhase.Countdown, _state.Match.Phase);
            Assert.AreNotEqual(resetId, _state.Match.ResetId);
            Assert.AreEqual(_settings.Match.BallSpawn, _state.Ball.Position);
            Assert.AreEqual(-_settings.Match.PlayerSpawn.x, _state.Blue.Position.x);
            Assert.AreEqual(1, _state.Match.BlueScore);
        }

        [Test]
        public void ClientNeverDecidesGoals()
        {
            RunToKickoff();
            var client = new MatchSimulation(_settings, false);
            WorldState predicted = _state;
            predicted.Ball.Position = new Vector2(6.6f, 1f);
            predicted.Ball.Velocity = new Vector2(14f, 0f);
            for (int i = 0; i < 60; i++) client.Step(ref predicted, 0, 0);
            Assert.AreEqual(0, predicted.Match.BlueScore);
            Assert.AreEqual(MatchPhase.Playing, predicted.Match.Phase);
        }

        [Test]
        public void ShotOverTheBarIsNotAGoal()
        {
            RunToKickoff();
            _state.Ball.Position = new Vector2(5f, 5f);
            _state.Ball.Velocity = new Vector2(16f, 0f);
            Run(120);
            Assert.AreEqual(0, _state.Match.BlueScore);
        }

        [TestCase(7f)]
        [TestCase(8f)]
        [TestCase(9.1f)]
        public void GoalRoofThrowsTheBallBackIntoPlay(float x)
        {
            RunToKickoff();
            _state.Ball = new BallState { Position = new Vector2(x, 6f) };
            int ticks = 0;
            while (_state.Ball.Position.x > _settings.Pitch.GoalLineX && ticks < 600)
            {
                Run(1);
                ticks++;
            }

            Assert.AreEqual(0, _state.Match.BlueScore);
            Assert.Less(ticks, 100, "The ball stayed on the goal roof.");
        }

        [Test]
        public void OneKickPressHitsTheBallOnce()
        {
            RunToKickoff();
            _state.Blue.Position = new Vector2(0f, 0f);
            _state.Ball.Position = new Vector2(0.9f, 0.42f);
            _state.Ball.Velocity = Vector2.zero;
            int hits = 0, swings = 0;
            for (int i = 0; i < 40; i++)
            {
                Run(1, i == 0 ? PlayerButtons.KickPressed : PlayerButtons.None);
                hits += CountEvents(SimulationEventType.KickHit);
                swings += CountEvents(SimulationEventType.KickSwing);
            }
            Assert.AreEqual(1, swings);
            Assert.AreEqual(1, hits);
        }

        [Test]
        public void HeldDirectionChangesTheShot()
        {
            Vector2 neutral = KickWith(PlayerButtons.None);
            Vector2 driven = KickWith(PlayerButtons.Right);
            Vector2 lob = KickWith(PlayerButtons.Left);
            Assert.Greater(driven.x, neutral.x);
            Assert.Greater(lob.y, neutral.y);
            Assert.Greater(lob.x, 0f, "a lob still travels towards the opponent");
        }

        private Vector2 KickWith(PlayerButtons direction)
        {
            SetUp();
            RunToKickoff();
            _state.Red.Position.x = 6f;
            _state.Blue.Position = Vector2.zero;
            _state.Ball.Position = new Vector2(0.9f, 0.42f);
            _state.Ball.Velocity = Vector2.zero;
            for (int i = 0; i < 10; i++)
            {
                Run(1, direction | (i == 0 ? PlayerButtons.KickPressed : 0));
                if (CountEvents(SimulationEventType.KickHit) > 0) return _state.Ball.Velocity;
            }
            Assert.Fail("kick missed");
            return default;
        }

        [Test]
        public void SimultaneousKicksAreFair()
        {
            RunToKickoff();
            _state.Blue.Position = new Vector2(-0.95f, 0f);
            _state.Red.Position = new Vector2(0.95f, 0f);
            _state.Ball.Position = new Vector2(0f, 0.42f);
            _state.Ball.Velocity = Vector2.zero;
            Run(2, PlayerButtons.KickPressed, PlayerButtons.KickPressed);
            Assert.AreEqual(0f, _state.Ball.Velocity.x, 0.01f);
            Assert.Greater(_state.Ball.Velocity.y, 8f);
        }

        [Test]
        public void JumpIsBufferedBeforeLandingAndAllowedJustAfterLeavingTheGround()
        {
            RunToKickoff();
            _state.Blue.Position.y = 0.25f;
            _state.Blue.Velocity.y = -5f;
            _state.Blue.Set(PlayerFlags.Grounded, false);
            Run(1, PlayerButtons.JumpPressed | PlayerButtons.JumpHeld);
            Run(6, PlayerButtons.JumpHeld);
            Assert.Greater(_state.Blue.Velocity.y, 5f, "buffered jump");

            SetUp();
            RunToKickoff();
            _state.Blue.Position.y = 0.4f;
            _state.Blue.Set(PlayerFlags.Grounded, false);
            _state.Blue.Coyote = 3;
            Run(1, PlayerButtons.JumpPressed | PlayerButtons.JumpHeld);
            Assert.Greater(_state.Blue.Velocity.y, 5f, "coyote jump");
        }

        [Test]
        public void ReleasingJumpEarlyJumpsLower()
        {
            Assert.Greater(JumpApex(30), JumpApex(3) + 0.5f);
        }

        private float JumpApex(int heldTicks)
        {
            SetUp();
            RunToKickoff();
            float apex = 0f;
            for (int i = 0; i < 60; i++)
            {
                PlayerButtons input = i < heldTicks ? PlayerButtons.JumpHeld : PlayerButtons.None;
                Run(1, i == 0 ? input | PlayerButtons.JumpPressed : input);
                apex = Mathf.Max(apex, _state.Blue.Position.y);
            }
            return apex;
        }

        [Test]
        public void MatchEndsAfterTheConfiguredTimeAndCanBeDrawn()
        {
            RunToKickoff();
            // Park the ball far away from both goals and let the clock run out.
            for (int i = 0; i < _settings.Match.DurationSeconds * 60 + 5; i++)
            {
                _state.Ball.Position = new Vector2(0f, 6f);
                _state.Ball.Velocity = Vector2.zero;
                Run(1);
            }
            Assert.AreEqual(MatchPhase.Finished, _state.Match.Phase);
            Assert.AreEqual(TeamSide.None, _state.Match.Winner);
        }

        [Test]
        public void RematchNeedsBothPlayers()
        {
            MatchEndsAfterTheConfiguredTimeAndCanBeDrawn();
            _state.Match.BlueScore = 3;
            Run(5, PlayerButtons.RematchPressed);
            Run(5);
            Assert.AreEqual(MatchPhase.Finished, _state.Match.Phase);
            Run(1, PlayerButtons.None, PlayerButtons.RematchPressed);
            Run(1);
            Assert.AreEqual(MatchPhase.Countdown, _state.Match.Phase);
            Assert.AreEqual(0, _state.Match.BlueScore);
            Assert.AreEqual(_settings.Match.DurationSeconds * 60, _state.Match.ClockTicks);
            Assert.IsFalse(_state.Blue.Has(PlayerFlags.WantsRematch));
        }

        [Test]
        public void LeavingPlayerSendsTheOtherBackToWarmup()
        {
            RunToKickoff();
            _server.SetConnected(ref _state, TeamSide.Red, false);
            Assert.AreEqual(MatchPhase.Warmup, _state.Match.Phase);
            Assert.AreEqual(0, _state.Match.BlueScore);
        }

        [Test]
        public void ThousandsOfRandomMatchesStayInsideThePitch()
        {
            var random = new System.Random(7);
            PlayerButtons blue = 0, red = 0;
            int goals = 0, stuckTicks = 0, longestStuck = 0;
            for (int i = 0; i < 400000; i++)
            {
                blue = RandomInput(random, blue);
                red = RandomInput(random, red);
                if (_state.Match.Phase == MatchPhase.Finished) { blue |= PlayerButtons.RematchPressed; red |= PlayerButtons.RematchPressed; }
                int before = _state.Match.BlueScore + _state.Match.RedScore;
                MatchPhase phaseBefore = _state.Match.Phase;
                _server.Step(ref _state, blue, red);
                int gained = _state.Match.BlueScore + _state.Match.RedScore - before;
                if (gained > 0)
                {
                    Assert.AreEqual(1, gained);
                    Assert.AreEqual(MatchPhase.Playing, phaseBefore);
                    goals++;
                }

                Vector2 ball = _state.Ball.Position;
                Assert.IsFalse(float.IsNaN(ball.x) || float.IsNaN(ball.y));
                Assert.LessOrEqual(Mathf.Abs(ball.x), _settings.Pitch.HalfWidth);
                Assert.GreaterOrEqual(ball.y, _settings.Ball.Radius - 0.001f);
                Assert.LessOrEqual(Mathf.Abs(_state.Blue.Position.x), _settings.Pitch.PlayerLimitX);
                Assert.GreaterOrEqual(_state.Red.Position.y, 0f);

                bool outOfReach = _state.Match.Phase == MatchPhase.Playing && Mathf.Abs(ball.x) > _settings.Pitch.PlayerLimitX && _state.Ball.Velocity.sqrMagnitude < 0.05f;
                stuckTicks = outOfReach ? stuckTicks + 1 : 0;
                longestStuck = Mathf.Max(longestStuck, stuckTicks);
            }
            Debug.Log($"random play: {goals} goals, longest unreachable ball {longestStuck} ticks");
            Assert.Greater(goals, 20);
            Assert.Less(longestStuck, 60 * 2);
        }

        [Test]
        public void SteppingDoesNotAllocate()
        {
            RunToKickoff();
            Run(10);
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 5000; i++) _server.Step(ref _state, PlayerButtons.Right, PlayerButtons.Left | PlayerButtons.KickPressed);
            Assert.LessOrEqual(System.GC.GetAllocatedBytesForCurrentThread() - before, 256);
        }
    }
}
