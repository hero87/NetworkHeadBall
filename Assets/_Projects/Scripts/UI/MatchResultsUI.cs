using NetworkHeadBall.Gameplay;
using NetworkHeadBall.Networking;
using NetworkHeadBall.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace NetworkHeadBall.UI
{
    public class MatchResultsUI : MonoBehaviour
    {
        [SerializeField] private GameObject _rootPanel;
        [SerializeField] private Text _resultTitleText;
        [SerializeField] private Text _winnerSubtitleText;
        [SerializeField] private Text _finalScoreText;
        [SerializeField] private Button _rematchButton;
        [SerializeField] private Text _rematchButtonText;
        [SerializeField] private Button _menuButton;

        private bool _hasVotedRematch;

        public void SetReferences(
            GameObject rootPanel,
            Text resultTitle,
            Text winnerSubtitle,
            Text finalScore,
            Button rematchBtn,
            Text rematchBtnText,
            Button menuBtn)
        {
            _rootPanel = rootPanel;
            _resultTitleText = resultTitle;
            _winnerSubtitleText = winnerSubtitle;
            _finalScoreText = finalScore;
            _rematchButton = rematchBtn;
            _rematchButtonText = rematchBtnText;
            _menuButton = menuBtn;
        }

        private void Awake()
        {
            if (_rematchButton != null)
                _rematchButton.onClick.AddListener(HandleRematchClicked);
            if (_menuButton != null)
                _menuButton.onClick.AddListener(HandleMenuClicked);
        }

        private void OnDestroy()
        {
            if (_rematchButton != null)
                _rematchButton.onClick.RemoveListener(HandleRematchClicked);
            if (_menuButton != null)
                _menuButton.onClick.RemoveListener(HandleMenuClicked);
        }

        public void Show(TeamSide winner, TeamSide localTeam, int blueScore, int redScore, int rematchReadyCount)
        {
            _hasVotedRematch = false;

            if (_rootPanel != null)
                _rootPanel.SetActive(true);

            if (_resultTitleText != null)
            {
                if (winner == TeamSide.None)
                {
                    _resultTitleText.text = "DRAW!";
                    _resultTitleText.color = new Color(1f, 0.90f, 0.35f, 1f);
                }
                else if (localTeam != TeamSide.None && winner == localTeam)
                {
                    _resultTitleText.text = "VICTORY!";
                    _resultTitleText.color = new Color(0.35f, 1f, 0.50f, 1f);
                }
                else if (localTeam != TeamSide.None)
                {
                    _resultTitleText.text = "DEFEAT";
                    _resultTitleText.color = new Color(1f, 0.42f, 0.38f, 1f);
                }
                else
                {
                    _resultTitleText.text = winner == TeamSide.Blue ? "BLUE WINS!" : "RED WINS!";
                    _resultTitleText.color = Color.white;
                }
            }

            if (_winnerSubtitleText != null)
            {
                _winnerSubtitleText.text = winner == TeamSide.None
                    ? "IT'S A TIE MATCH!"
                    : (winner == TeamSide.Blue ? "BLUE PLAYER WINS THE MATCH!" : "RED PLAYER WINS THE MATCH!");
            }

            if (_finalScoreText != null)
                _finalScoreText.text = $"BLUE  {blueScore}  -  {redScore}  RED";

            if (_rematchButton != null)
                _rematchButton.interactable = true;

            UpdateRematchCount(rematchReadyCount);
        }

        public void UpdateRematchCount(int readyCount)
        {
            if (_rematchButtonText == null)
                return;

            if (_hasVotedRematch)
                _rematchButtonText.text = $"WAITING ({readyCount}/2)";
            else
                _rematchButtonText.text = readyCount > 0 ? $"REMATCH ({readyCount}/2)" : "REMATCH";
        }

        public void Hide()
        {
            _hasVotedRematch = false;
            if (_rootPanel != null)
                _rootPanel.SetActive(false);
        }

        private void HandleRematchClicked()
        {
            if (_hasVotedRematch)
                return;

            AudioManager.Instance?.Play(SfxType.ButtonClick);
            _hasVotedRematch = true;
            if (_rematchButton != null)
                _rematchButton.interactable = false;

            MatchNetworkManager.Instance?.ServerRequestRematch();
            UpdateRematchCount(MatchNetworkManager.Instance != null ? MatchNetworkManager.Instance.RematchReadyCount.Value : 1);
        }

        private void HandleMenuClicked()
        {
            AudioManager.Instance?.Play(SfxType.ButtonClick);
            Hide();
            NetworkSessionController.Instance?.Disconnect();
        }
    }
}
