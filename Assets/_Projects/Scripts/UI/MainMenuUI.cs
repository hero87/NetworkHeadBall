using NetworkHeadBall.Networking;
using NetworkHeadBall.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace NetworkHeadBall.UI
{
    public class MainMenuUI : MonoBehaviour
    {
        [SerializeField] private GameObject _rootPanel;
        [SerializeField] private InputField _ipInputField;
        [SerializeField] private InputField _portInputField;
        [SerializeField] private Button _connectButton;
        [SerializeField] private Button _hostButton;
        [SerializeField] private Text _statusText;

        public void SetReferences(
            GameObject rootPanel,
            InputField ipInput,
            InputField portInput,
            Button connectBtn,
            Button hostBtn,
            Text statusText)
        {
            _rootPanel = rootPanel;
            _ipInputField = ipInput;
            _portInputField = portInput;
            _connectButton = connectBtn;
            _hostButton = hostBtn;
            _statusText = statusText;
        }

        private void Awake()
        {
            if (_connectButton != null)
                _connectButton.onClick.AddListener(HandleConnectClicked);
            if (_hostButton != null)
                _hostButton.onClick.AddListener(HandleHostClicked);
        }

        private void OnDestroy()
        {
            if (_connectButton != null)
                _connectButton.onClick.RemoveListener(HandleConnectClicked);
            if (_hostButton != null)
                _hostButton.onClick.RemoveListener(HandleHostClicked);
        }

        public void Show()
        {
            if (_rootPanel != null)
                _rootPanel.SetActive(true);

            var session = NetworkSessionController.Instance;
            if (session != null)
            {
                if (_ipInputField != null && string.IsNullOrEmpty(_ipInputField.text))
                    _ipInputField.text = session.CurrentAddress;
                if (_portInputField != null && string.IsNullOrEmpty(_portInputField.text))
                    _portInputField.text = session.CurrentPort.ToString();
                SetStatus(session.StatusMessage);
            }
        }

        public void Hide()
        {
            if (_rootPanel != null)
                _rootPanel.SetActive(false);
        }

        public void SetStatus(string message)
        {
            if (_statusText != null)
                _statusText.text = message;
        }

        private ushort ParsePort()
        {
            if (_portInputField != null && ushort.TryParse(_portInputField.text.Trim(), out ushort port) && port > 0)
                return port;
            return 7770;
        }

        private void HandleConnectClicked()
        {
            AudioManager.Instance?.Play(SfxType.ButtonClick);
            string ip = _ipInputField != null ? _ipInputField.text.Trim() : "127.0.0.1";
            if (string.IsNullOrEmpty(ip))
                ip = "127.0.0.1";

            ushort port = ParsePort();
            NetworkSessionController.Instance?.ConnectClient(ip, port);
        }

        private void HandleHostClicked()
        {
            AudioManager.Instance?.Play(SfxType.ButtonClick);
            ushort port = ParsePort();
            NetworkSessionController.Instance?.StartLocalHost(port);
        }
    }
}
