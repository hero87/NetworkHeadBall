using HeadBall.Input;
using HeadBall.Networking;
using HeadBall.Networking.Client;
using HeadBall.Presentation;
using HeadBall.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace HeadBall.UI
{
    /// <summary>Decides which screen is visible and connects buttons to the session and the match.</summary>
    [DisallowMultipleComponent]
    public sealed class UiFlow : MonoBehaviour
    {
        private const float ResultDelay = 1.5f;

        [SerializeField] private ClientSession _session;
        [SerializeField] private ClientMatchRunner _runner;
        [SerializeField] private MatchEventTracker _match;
        [SerializeField] private PlayerInputCollector _input;

        [Header("Screens")]
        [SerializeField] private MainMenuScreen _menu;
        [SerializeField] private HudScreen _hud;
        [SerializeField] private ResultScreen _result;
        [SerializeField] private UiPanel _touchControls;
        [SerializeField] private BannerView _banner;

        [Header("Colors")]
        [SerializeField] private Color _neutral = Color.white;
        [SerializeField] private Color _gold = new Color(1f, 0.85f, 0.3f);
        [SerializeField] private Color _blue = new Color(0.35f, 0.7f, 1f);
        [SerializeField] private Color _red = new Color(1f, 0.42f, 0.35f);

        private float _showResultAt = float.PositiveInfinity;

        private void OnEnable()
        {
            _session.StateChanged += OnSessionChanged;
            _menu.ConnectRequested += _session.Connect;
            _menu.CancelRequested += _session.Disconnect;
            _hud.LeaveButton.onClick.AddListener(_session.Disconnect);
            _result.RematchRequested += OnRematchRequested;
            _result.MenuRequested += _session.Disconnect;
            _match.MatchStarted += OnMatchStarted;
            _match.CountdownTicked += OnCountdown;
            _match.PlayStarted += OnPlayStarted;
            _match.GoalScored += OnGoal;
            _match.MatchFinished += OnFinished;
            _match.OpponentLeft += OnOpponentLeft;
        }

        private void OnDisable()
        {
            _session.StateChanged -= OnSessionChanged;
            _menu.ConnectRequested -= _session.Connect;
            _menu.CancelRequested -= _session.Disconnect;
            _hud.LeaveButton.onClick.RemoveListener(_session.Disconnect);
            _result.RematchRequested -= OnRematchRequested;
            _result.MenuRequested -= _session.Disconnect;
            _match.MatchStarted -= OnMatchStarted;
            _match.CountdownTicked -= OnCountdown;
            _match.PlayStarted -= OnPlayStarted;
            _match.GoalScored -= OnGoal;
            _match.MatchFinished -= OnFinished;
            _match.OpponentLeft -= OnOpponentLeft;
        }

        private void Start() => ShowMenu(true);

        private void Update()
        {
            bool inMatch = _session.State == SessionState.Connected && _runner.IsRunning;
            _input.GameplayEnabled = inMatch;
            if (!inMatch) return;

            _hud.Refresh(_runner);
            _result.Refresh(_runner);

            if (Time.unscaledTime < _showResultAt) return;
            _showResultAt = float.PositiveInfinity;
            _result.Show(_runner.AuthoritativeState.Match, _runner.LocalSide);
            SetTouchControls(false);
        }

        private void OnSessionChanged(SessionState state, string message)
        {
            _menu.ShowSession(state, message);
            ShowMenu(state != SessionState.Connected);
        }

        private void ShowMenu(bool visible)
        {
            _menu.SetVisible(visible);
            _hud.SetVisible(!visible);
            SetTouchControls(!visible);
            HideResult();
            if (visible) _banner.Hide();
            else if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        /// <summary>On-screen buttons only appear on devices with a touchscreen, or with the argument -touch.</summary>
        private void SetTouchControls(bool visible)
        {
            bool hasTouch = Application.isMobilePlatform || Touchscreen.current != null || LaunchOptions.Has("-touch");
            _touchControls.SetVisible(visible && hasTouch);
        }

        private void HideResult()
        {
            _showResultAt = float.PositiveInfinity;
            _result.Hide();
        }

        private void OnMatchStarted()
        {
            HideResult();
            SetTouchControls(true);
        }

        private void OnRematchRequested() => _input.Press(PlayerButtons.RematchPressed);

        private void OnCountdown(int seconds)
        {
            // Kickoffs after a goal use a short countdown that starts below three.
            bool kickoff = _runner.Current.Match.ClockTicks < _runner.Settings.Match.DurationSeconds * GameplaySettings.TickRate;
            _banner.Show(kickoff ? "READY" : seconds.ToString(), null, _neutral, 0.9f, false);
        }

        private void OnPlayStarted() => _banner.Show("GO!", null, _gold, 0.75f, false, 0.4f);

        private void OnGoal(TeamSide scorer)
        {
            string subtitle = scorer == _runner.LocalSide ? "You scored!" : "Your rival scored";
            _banner.Show("GOAL!", subtitle, scorer == TeamSide.Blue ? _blue : _red, 2.1f, true, 0.3f);
        }

        private void OnFinished(TeamSide winner)
        {
            _banner.Show("FULL TIME", null, _gold, ResultDelay, false, 0.4f);
            _showResultAt = Time.unscaledTime + ResultDelay;
        }

        private void OnOpponentLeft()
        {
            HideResult();
            SetTouchControls(true);
            _banner.Show("RIVAL LEFT", "Warm up while you wait", _neutral, 2.2f, false, 0.6f);
        }
    }
}
