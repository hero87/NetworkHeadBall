using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using HeadBall.Networking.Client;
using HeadBall.Simulation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace HeadBall.Tests
{
    /// <summary>
    /// Operates the real client scene through its buttons and a virtual keyboard, against the built dedicated server.
    /// Build the server first (menu HeadBall > Build Dedicated Server), otherwise the tests are skipped.
    /// </summary>
    public sealed class ClientFlowTests
    {
        private const int Port = 7860;

        private Process _server;
        private Keyboard _keyboard;
        private ClientSession _session;
        private ClientMatchRunner _runner;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync("Client");
            yield return null;
            _session = UnityEngine.Object.FindAnyObjectByType<ClientSession>();
            _runner = UnityEngine.Object.FindAnyObjectByType<ClientMatchRunner>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _session.Disconnect();
            yield return null;
            StopServer();
            InputSystem.RemoveDevice(_keyboard);
        }

        [UnityTest]
        public IEnumerator MissingServerIsReportedAndTheMenuStaysUsable()
        {
            Click("Connect", Port + 9);
            Assert.AreEqual(SessionState.Connecting, _session.State);
            yield return WaitFor(() => _session.State == SessionState.Offline, 12f, "connecting never gave up");
            Assert.IsNotEmpty(Text("Status"));

            // Cancelling half way works as well.
            Click("Connect", Port + 9);
            yield return new WaitForSecondsRealtime(0.5f);
            Click("Connect");
            yield return WaitFor(() => _session.State == SessionState.Offline, 2f, "cancel did not work");
        }

        [UnityTest]
        public IEnumerator InvalidPortIsRejectedWithoutConnecting()
        {
            Find<TMP_InputField>("Port").text = "99999";
            Find<Button>("Connect").onClick.Invoke();
            yield return null;
            Assert.AreEqual(SessionState.Offline, _session.State);
            StringAssert.Contains("port", Text("Status"));
        }

        [UnityTest]
        public IEnumerator KeyboardAndTouchControlThePlayerAndLeavingAllowsToRejoin()
        {
            yield return StartServer();
            Click("Connect", Port);
            yield return WaitFor(() => _runner.IsRunning, 10f, "did not join");
            Assert.AreEqual(TeamSide.Blue, _runner.LocalSide);

            float x = _runner.Current.Blue.Position.x;
            yield return Hold(0.4f, Key.D);
            Assert.Greater(_runner.Current.Blue.Position.x, x + 1f, "D moves right");

            x = _runner.Current.Blue.Position.x;
            yield return Hold(0.4f, Key.LeftArrow);
            Assert.Less(_runner.Current.Blue.Position.x, x - 1f, "left arrow moves left");

            yield return Hold(0.12f, Key.Space);
            Assert.Greater(_runner.Current.Blue.Position.y, 0.3f, "space jumps");
            Assert.AreEqual(SessionState.Connected, _session.State, "game keys must not operate buttons");
            yield return new WaitForSecondsRealtime(1f);

            yield return Hold(0.05f, Key.K);
            Assert.Greater(_runner.Current.Blue.KickTick, 0, "K kicks");

            // The server agrees after a moment, so the inputs really arrived there.
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(_runner.Current.Blue.Position.x, _runner.AuthoritativeState.Blue.Position.x, 0.01f);

            var pointer = new PointerEventData(EventSystem.current);
            GameObject moveRight = GameObject.Find("Move Right");
            x = _runner.Current.Blue.Position.x;
            ExecuteEvents.Execute(moveRight, pointer, ExecuteEvents.pointerDownHandler);
            yield return new WaitForSecondsRealtime(0.4f);
            ExecuteEvents.Execute(moveRight, pointer, ExecuteEvents.pointerUpHandler);
            Assert.Greater(_runner.Current.Blue.Position.x, x + 1f, "touch button moves right");
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(0f, _runner.Current.Blue.Velocity.x, 0.01f, "releasing the touch button stops");

            Click("Leave");
            yield return WaitFor(() => _session.State == SessionState.Offline, 3f, "leave did not disconnect");
            yield return new WaitForSecondsRealtime(0.5f);

            Click("Connect", Port);
            yield return WaitFor(() => _runner.IsRunning, 10f, "could not join again after leaving");

            StopServer();
            yield return WaitFor(() => _session.State == SessionState.Offline, 12f, "lost server was not noticed");
            StringAssert.Contains("lost", Text("Status"));
        }

        private IEnumerator Hold(float seconds, Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return new WaitForSecondsRealtime(seconds);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        private static IEnumerator WaitFor(Func<bool> condition, float seconds, string failure)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(condition(), failure);
        }

        private static void Click(string button, int port = 0)
        {
            if (port > 0)
            {
                Find<TMP_InputField>("Address").text = "127.0.0.1";
                Find<TMP_InputField>("Port").text = port.ToString();
            }

            Find<Button>(button).onClick.Invoke();
        }

        private static string Text(string name) => Find<TMP_Text>(name).text;

        private static T Find<T>(string name) where T : Component
        {
            foreach (T candidate in UnityEngine.Object.FindObjectsByType<T>())
                if (candidate.name == name) return candidate;
            throw new AssertionException($"No active {typeof(T).Name} named '{name}'.");
        }

        private IEnumerator StartServer()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/HeadBall/Server/HeadBallServer.exe"));
            if (!File.Exists(path)) Assert.Ignore("The dedicated server has not been built.");
            string log = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/playmode-server.log"));
            File.Delete(log);
            _server = Process.Start(new ProcessStartInfo(path, $"-batchmode -nographics -port {Port} -logFile \"{log}\"") { UseShellExecute = false });
            yield return WaitFor(() => File.Exists(log) && ReadShared(log).Contains("READY"), 20f, "server did not start");
        }

        private void StopServer()
        {
            if (_server == null) return;
            if (!_server.HasExited) _server.Kill();
            _server.Dispose();
            _server = null;
        }

        private static string ReadShared(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd();
        }
    }
}
