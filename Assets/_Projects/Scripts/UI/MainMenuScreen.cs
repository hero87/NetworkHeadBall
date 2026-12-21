using System;
using HeadBall.Networking;
using HeadBall.Networking.Client;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HeadBall.UI
{
    /// <summary>Title screen with server address, port and connection status.</summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuScreen : MonoBehaviour
    {
        private const string AddressKey = "HeadBall.Address";
        private const string PortKey = "HeadBall.Port";

        [SerializeField] private UiPanel _panel;
        [SerializeField] private RectTransform _title;
        [SerializeField] private TMP_InputField _address;
        [SerializeField] private TMP_InputField _port;
        [SerializeField] private Button _connect;
        [SerializeField] private TMP_Text _connectLabel;
        [SerializeField] private TMP_Text _status;
        [SerializeField] private Color _infoColor = Color.white;
        [SerializeField] private Color _errorColor = new Color(1f, 0.55f, 0.45f);

        private bool _connecting;

        public event Action<string, ushort> ConnectRequested;
        public event Action CancelRequested;

        private void Awake()
        {
            _address.text = LaunchOptions.GetString("-connect", PlayerPrefs.GetString(AddressKey, LaunchOptions.DefaultAddress));
            _port.text = LaunchOptions.GetPort((ushort)PlayerPrefs.GetInt(PortKey, LaunchOptions.DefaultPort)).ToString();
            _status.text = string.Empty;
        }

        private void OnEnable()
        {
            _connect.onClick.AddListener(OnConnectClicked);
            _address.onSubmit.AddListener(OnSubmitted);
            _port.onSubmit.AddListener(OnSubmitted);
        }

        private void OnDisable()
        {
            _connect.onClick.RemoveListener(OnConnectClicked);
            _address.onSubmit.RemoveListener(OnSubmitted);
            _port.onSubmit.RemoveListener(OnSubmitted);
        }

        private void OnSubmitted(string text)
        {
            if (!_connecting) OnConnectClicked();
        }

        private void Update()
        {
            if (!_panel.IsVisible) return;
            float time = Time.unscaledTime;
            _title.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(time * 1.3f) * 1.2f);
            _title.localScale = Vector3.one * (1f + Mathf.Sin(time * 2.1f) * 0.012f);
        }

        public void SetVisible(bool visible) => _panel.SetVisible(visible);

        public void ShowSession(SessionState state, string message)
        {
            _connecting = state == SessionState.Connecting;
            _connectLabel.text = _connecting ? "CANCEL" : "PLAY";
            _address.interactable = _port.interactable = !_connecting;
            _status.text = message;
            _status.color = state == SessionState.Offline ? _errorColor : _infoColor;
        }

        private void OnConnectClicked()
        {
            if (_connecting)
            {
                CancelRequested?.Invoke();
                return;
            }

            string address = _address.text.Trim();
            if (address.Length == 0)
            {
                ShowSession(SessionState.Offline, "Enter the server address.");
                return;
            }

            if (!ushort.TryParse(_port.text.Trim(), out ushort port) || port == 0)
            {
                ShowSession(SessionState.Offline, "The port must be a number from 1 to 65535.");
                return;
            }

            PlayerPrefs.SetString(AddressKey, address);
            PlayerPrefs.SetInt(PortKey, port);
            ConnectRequested?.Invoke(address, port);
        }
    }
}
