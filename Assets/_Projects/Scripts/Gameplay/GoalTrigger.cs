using NetworkHeadBall.Networking;
using UnityEngine;

namespace NetworkHeadBall.Gameplay
{
    /// <summary>
    /// Server-authoritative 2D goal trigger zone.
    /// Clients never trigger scoring; only the server evaluates and registers goals.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class GoalTrigger : MonoBehaviour
    {
        [Tooltip("Which team defends this goal. When the ball enters, the OPPOSITE team scores.")]
        [SerializeField] private TeamSide _defendingTeam = TeamSide.Blue;

        public void SetDefendingTeam(TeamSide team) => _defendingTeam = team;

        private void Awake()
        {
            var col = GetComponent<BoxCollider2D>();
            col.isTrigger = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryScore(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryScore(other);
        }

        private void TryScore(Collider2D other)
        {
            MatchNetworkManager manager = MatchNetworkManager.Instance;
            if (manager == null || !manager.IsServerInitialized)
                return;

            if (manager.CurrentMatchState != MatchState.Playing)
                return;

            if (!other.TryGetComponent(out BallController ball))
                return;

            // Verify ball center has genuinely crossed the goal line
            Vector2 pos = ball.PhysicsPosition;
            if (_defendingTeam == TeamSide.Blue && pos.x > ArenaBounds.LeftGoalLineX - 0.25f)
                return;
            if (_defendingTeam == TeamSide.Red && pos.x < ArenaBounds.RightGoalLineX + 0.25f)
                return;

            TeamSide scoringTeam = _defendingTeam == TeamSide.Blue ? TeamSide.Red : TeamSide.Blue;
            manager.ServerRegisterGoal(scoringTeam);
        }
    }
}
