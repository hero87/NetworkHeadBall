using NetworkHeadBall.Gameplay;
using NetworkHeadBall.Networking;
using NetworkHeadBall.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace NetworkHeadBall.UI
{
    /// <summary>
    /// Coordinates MainMenuUI, GameplayHudUI, MatchResultsUI, MobileControlsUI,
    /// and match-level audio/VFX/camera feedback events.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        [SerializeField] private MainMenuUI _mainMenu;
        [SerializeField] private GameplayHudUI _gameplayHud;
        [SerializeField] private MatchResultsUI _matchResults;
        [SerializeField] private MobileControlsUI _mobileControls;

        private bool _isHeadless;
        private bool _subscribedToMatch;

        public void SetReferences(
            MainMenuUI mainMenu,
            GameplayHudUI gameplayHud,
            MatchResultsUI matchResults,
            MobileControlsUI mobileControls)
        {
            _mainMenu = mainMenu;
            _gameplayHud = gameplayHud;
            _matchResults = matchResults;
            _mobileControls = mobileControls;
        }

        private void Awake()
        {
            _isHeadless = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;
        }

        private void Start()
        {
            if (_isHeadless || (NetworkSessionController.Instance != null && NetworkSessionController.Instance.IsDedicatedServerMode))
            {
                gameObject.SetActive(false);
                return;
            }

            if (NetworkSessionController.Instance != null)
            {
                NetworkSessionController.Instance.OnStatusChanged += HandleConnectionStatusChanged;
                NetworkSessionController.Instance.OnClientConnectedChanged += HandleClientConnectedChanged;
            }

            TrySubscribeToMatchManager();
            ShowMainMenu();
        }

        private void Update()
        {
            if (!_subscribedToMatch && !_isHeadless)
                TrySubscribeToMatchManager();
        }

        private void OnDestroy()
        {
            if (NetworkSessionController.Instance != null)
            {
                NetworkSessionController.Instance.OnStatusChanged -= HandleConnectionStatusChanged;
                NetworkSessionController.Instance.OnClientConnectedChanged -= HandleClientConnectedChanged;
            }

            UnsubscribeFromMatchManager();
        }

        private void TrySubscribeToMatchManager()
        {
            MatchNetworkManager match = MatchNetworkManager.Instance;
            if (match == null || _subscribedToMatch)
                return;

            match.OnMatchStateChanged += HandleMatchStateChanged;
            match.OnScoreChanged += HandleScoreChanged;
            match.OnTimerChanged += HandleTimerChanged;
            match.OnCountdownTicked += HandleCountdownTicked;
            match.OnGoalScoredEvent += HandleGoalScored;
            match.OnMatchEndedEvent += HandleMatchEnded;
            match.OnWhistleBlown += HandleWhistleBlown;
            match.OnRematchCountChanged += HandleRematchCountChanged;
            match.OnStatusBannerChanged += HandleStatusBannerChanged;
            _subscribedToMatch = true;
        }

        private void UnsubscribeFromMatchManager()
        {
            MatchNetworkManager match = MatchNetworkManager.Instance;
            if (match == null || !_subscribedToMatch)
                return;

            match.OnMatchStateChanged -= HandleMatchStateChanged;
            match.OnScoreChanged -= HandleScoreChanged;
            match.OnTimerChanged -= HandleTimerChanged;
            match.OnCountdownTicked -= HandleCountdownTicked;
            match.OnGoalScoredEvent -= HandleGoalScored;
            match.OnMatchEndedEvent -= HandleMatchEnded;
            match.OnWhistleBlown -= HandleWhistleBlown;
            match.OnRematchCountChanged -= HandleRematchCountChanged;
            match.OnStatusBannerChanged -= HandleStatusBannerChanged;
            _subscribedToMatch = false;
        }

        private void ShowMainMenu()
        {
            _mainMenu?.Show();
            _gameplayHud?.Hide();
            _matchResults?.Hide();
            _mobileControls?.Hide();
        }

        private void ShowGameplay()
        {
            _mainMenu?.Hide();
            _gameplayHud?.Show();
            _matchResults?.Hide();
            _mobileControls?.Show();
        }

        private void HandleConnectionStatusChanged(string status)
        {
            _mainMenu?.SetStatus(status);
        }

        private void HandleClientConnectedChanged(bool connected)
        {
            if (connected)
            {
                TrySubscribeToMatchManager();
                ShowGameplay();

                var match = MatchNetworkManager.Instance;
                if (match != null)
                {
                    _gameplayHud?.SetScores(match.BlueScore.Value, match.RedScore.Value);
                    _gameplayHud?.SetTimer(match.MatchTimeRemaining.Value);
                    _gameplayHud?.SetStatusBanner(match.StatusBanner.Value);
                }
            }
            else
            {
                ShowMainMenu();
            }
        }

        private void HandleMatchStateChanged(MatchState state)
        {
            if (NetworkSessionController.Instance == null || !NetworkSessionController.Instance.IsClientConnected)
                return;

            switch (state)
            {
                case MatchState.WaitingForPlayers:
                    ShowGameplay();
                    _gameplayHud?.HideGoalBanner();
                    _gameplayHud?.HideCountdown();
                    break;
                case MatchState.Countdown:
                    ShowGameplay();
                    _gameplayHud?.HideGoalBanner();
                    break;
                case MatchState.Playing:
                    ShowGameplay();
                    _gameplayHud?.HideGoalBanner();
                    break;
                case MatchState.GoalScored:
                    ShowGameplay();
                    break;
                case MatchState.MatchEnded:
                    _mobileControls?.Hide();
                    break;
            }
        }

        private void HandleScoreChanged(int blue, int red)
        {
            _gameplayHud?.SetScores(blue, red);
        }

        private void HandleTimerChanged(float secondsRemaining)
        {
            _gameplayHud?.SetTimer(secondsRemaining);
        }

        private void HandleCountdownTicked(int number)
        {
            if (number > 0)
            {
                _gameplayHud?.ShowCountdown(number);
                AudioManager.Instance?.Play(SfxType.Countdown, 0.9f, 0.95f + (3 - number) * 0.06f);
            }
        }

        private void HandleWhistleBlown()
        {
            _gameplayHud?.ShowCountdown(0); // Shows "GO!"
            AudioManager.Instance?.Play(SfxType.Whistle, 0.95f);
        }

        private void HandleGoalScored(TeamSide scoringTeam, int blueScore, int redScore)
        {
            _gameplayHud?.SetScores(blueScore, redScore);
            _gameplayHud?.ShowGoalBanner(scoringTeam);
            AudioManager.Instance?.Play(SfxType.Goal, 1.0f);
            CameraFeedbackController.Instance?.TriggerGoalPunch();

            Vector2 goalPos = scoringTeam == TeamSide.Blue
                ? new Vector2(ArenaBounds.RightGoalLineX, -2.0f)
                : new Vector2(ArenaBounds.LeftGoalLineX, -2.0f);
            Color teamColor = scoringTeam == TeamSide.Blue
                ? new Color(0.25f, 0.72f, 1f, 1f)
                : new Color(1f, 0.35f, 0.32f, 1f);
            VfxManager.Instance?.SpawnGoalCelebration(goalPos, teamColor);
        }

        private void HandleMatchEnded(TeamSide winner, int blueScore, int redScore)
        {
            _gameplayHud?.SetScores(blueScore, redScore);
            _gameplayHud?.HideGoalBanner();
            _gameplayHud?.HideCountdown();
            _mobileControls?.Hide();

            TeamSide localTeam = MatchNetworkManager.Instance != null
                ? MatchNetworkManager.Instance.GetLocalPlayerTeam()
                : TeamSide.None;

            int rematchCount = MatchNetworkManager.Instance != null
                ? MatchNetworkManager.Instance.RematchReadyCount.Value
                : 0;

            _matchResults?.Show(winner, localTeam, blueScore, redScore, rematchCount);
            AudioManager.Instance?.Play(SfxType.Whistle, 0.9f);
            AudioManager.Instance?.Play(SfxType.Victory, 0.95f);

            if (winner == TeamSide.None || winner == localTeam)
                VfxManager.Instance?.SpawnVictoryShower();
        }

        private void HandleRematchCountChanged(int count)
        {
            _matchResults?.UpdateRematchCount(count);
        }

        private void HandleStatusBannerChanged(string status)
        {
            _gameplayHud?.SetStatusBanner(status);
        }
    }
}
