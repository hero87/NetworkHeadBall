using NetworkHeadBall.Gameplay;
using NetworkHeadBall.Input;
using UnityEngine;

namespace NetworkHeadBall.Networking
{
    /// <summary>
    /// Dormant unless launched with the '-autotest' command-line flag.
    /// Used exclusively for automated 3-process multiplayer smoke testing to verify
    /// movement, jumping, kicking, physics synchronization, and match flow end-to-end.
    /// </summary>
    public class AutoTestDriver : MonoBehaviour
    {
        private float _timer;
        private float _nextKickTime = 1.0f;
        private float _nextJumpTime = 1.4f;
        private float _nextLogTime = 1.0f;
        private bool _active;
        private bool _votedRematchThisEnd;

        private void Start()
        {
            _active = NetworkSessionController.Instance != null && NetworkSessionController.Instance.IsAutoTestClient;
            if (!_active)
            {
                enabled = false;
                return;
            }
            Debug.Log("[AutoTest] Automated client input driver enabled.");
        }

        private void Update()
        {
            if (!_active || InputCollector.Instance == null || MatchNetworkManager.Instance == null)
                return;

            MatchState state = MatchNetworkManager.Instance.CurrentMatchState;
            if (state == MatchState.MatchEnded)
            {
                InputCollector.Instance.ClearAll();
                if (!_votedRematchThisEnd)
                {
                    _votedRematchThisEnd = true;
                    Debug.Log($"[AutoTest] MATCH_ENDED observed score={MatchNetworkManager.Instance.BlueScore.Value}-{MatchNetworkManager.Instance.RedScore.Value} winner={MatchNetworkManager.Instance.WinnerTeam.Value}; requesting rematch.");
                    MatchNetworkManager.Instance.ServerRequestRematch();
                }
                return;
            }

            _votedRematchThisEnd = false;

            if (state != MatchState.Playing && state != MatchState.WaitingForPlayers)
            {
                InputCollector.Instance.ClearAll();
                return;
            }

            _timer += Time.deltaTime;
            TeamSide myTeam = MatchNetworkManager.Instance.GetLocalPlayerTeam();
            if (myTeam == TeamSide.None)
                return;

            // Chase toward the ball's X position with periodic jumps and kicks
            BallController ball = BallController.Instance;
            PlayerController myPlayer = FindLocalPlayer();

            if (myPlayer != null && ball != null)
            {
                float dx = ball.PhysicsPosition.x - myPlayer.transform.position.x;
                bool moveLeft = dx < -0.4f;
                bool moveRight = dx > 0.4f;
                InputCollector.Instance.SetMobileLeft(moveLeft);
                InputCollector.Instance.SetMobileRight(moveRight);

                if (_timer >= _nextJumpTime)
                {
                    _nextJumpTime = _timer + 1.6f;
                    InputCollector.Instance.SetMobileJump(true);
                }
                else
                {
                    InputCollector.Instance.SetMobileJump(false);
                }

                if (_timer >= _nextKickTime || Mathf.Abs(dx) < 1.65f)
                {
                    if (_timer >= _nextKickTime)
                    {
                        _nextKickTime = _timer + 0.45f;
                        InputCollector.Instance.TriggerMobileKick();
                    }
                }

                if (_timer >= _nextLogTime)
                {
                    _nextLogTime = _timer + 2.0f;
                    Debug.Log($"[AutoTest] state={state} team={myTeam} playerPos=({myPlayer.transform.position.x:F2},{myPlayer.transform.position.y:F2}) ballPos=({ball.PhysicsPosition.x:F2},{ball.PhysicsPosition.y:F2}) score={MatchNetworkManager.Instance.BlueScore.Value}-{MatchNetworkManager.Instance.RedScore.Value} time={MatchNetworkManager.Instance.MatchTimeRemaining.Value:F1} rtt={NetworkSessionController.Instance.CurrentPingMs}ms");
                }
            }
        }

        private PlayerController FindLocalPlayer()
        {
            foreach (var p in FindObjectsByType<PlayerController>())
            {
                if (p.IsOwner)
                    return p;
            }
            return null;
        }
    }
}
