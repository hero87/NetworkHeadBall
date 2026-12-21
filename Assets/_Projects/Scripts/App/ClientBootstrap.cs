using HeadBall.Input;
using HeadBall.Networking;
using HeadBall.Networking.Client;
using UnityEngine;

namespace HeadBall.App
{
    /// <summary>
    /// Entry point of the client. Arguments: -connect &lt;address&gt; -port &lt;number&gt; joins right away,
    /// -bot plays automatically, -netlog prints prediction quality, -shots &lt;folder&gt; saves screenshots.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ClientBootstrap : MonoBehaviour
    {
        [SerializeField] private ClientSession _session;
        [SerializeField] private ClientMatchRunner _runner;
        [SerializeField] private PlayerInputCollector _input;
        [SerializeField, Range(30, 240)] private int _mobileFrameRate = 60;

        private void Start()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            if (Application.isMobilePlatform)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = _mobileFrameRate;
            }
            else
            {
                QualitySettings.vSyncCount = 1;
            }

            if (LaunchOptions.Has("-bot"))
            {
                var bot = gameObject.AddComponent<BotInput>();
                bot.Initialize(_runner);
                _runner.SetInputSource(bot);
            }
            else
            {
                _runner.SetInputSource(_input);
            }

            if (LaunchOptions.Has("-netlog")) gameObject.AddComponent<NetworkQualityLog>().Initialize(_runner);

            string shotFolder = LaunchOptions.GetString("-shots", null);
            if (!string.IsNullOrEmpty(shotFolder)) gameObject.AddComponent<ScreenshotRecorder>().Initialize(shotFolder, LaunchOptions.GetFloat("-shotinterval", 1f));

            string address = LaunchOptions.GetString("-connect", null);
            if (!string.IsNullOrEmpty(address)) _session.Connect(address, LaunchOptions.GetPort(LaunchOptions.DefaultPort));
        }
    }
}
