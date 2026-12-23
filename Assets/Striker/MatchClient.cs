using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Striker
{
    [DefaultExecutionOrder(100)]
    public sealed class MatchClient : MonoBehaviour
    {
        public Session session;
        public StadiumView view;
        readonly Controls controls = new Controls();
        NetworkManager net;
        Prediction prediction;
        Interface ui;
        bool connecting, bot, trace, leaving;
        float lastContact, resultAt, started;
        int captureMask;
        string capture;
        public bool Connected => prediction != null && prediction.Ready;

        void Start()
        {
            started = Time.unscaledTime;
            capture = Launch.Value("-captureDir");
            bot = Launch.Has("-exercise");
            trace = Launch.Has("-traceMatch");
            net = session.Network;
            view.Setup(session.rules);
            ui = new Interface(view,controls,Connect,Leave,Vote,session.defaultPort);
            net.ClientManager.RegisterBroadcast<Snapshot>(Receive);
            net.ClientManager.OnClientConnectionState += Connection;
            net.TimeManager.OnTick += Tick;
            string address = Launch.Value("-connect");
            if (address != null) Connect(address,session.defaultPort);
        }

        void OnDestroy()
        {
            if (!net) return;
            net.TimeManager.OnTick -= Tick;
            if (net.ClientManager)
            {
                net.ClientManager.UnregisterBroadcast<Snapshot>(Receive);
                net.ClientManager.OnClientConnectionState -= Connection;
            }
        }

        void Connect(string address, ushort port)
        {
            if (connecting || Connected) return;
            leaving = false;
            connecting = true;
            lastContact = Time.unscaledTime;
            prediction = new Prediction(session.rules);
            ui.Status("Connecting…",true);
            if (!net.ClientManager.StartConnection(address,port)) ResetMenu("Could not connect");
        }

        void Connection(ClientConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Stopped)
                ResetMenu(leaving ? "Ready to play" : Connected ? "Connection lost" : "Server unavailable or full");
        }

        void ResetMenu(string status)
        {
            connecting = false;
            prediction = null;
            controls.Clear();
            ui.Status(status,false);
        }

        void Leave()
        {
            leaving = true;
            net.ClientManager.StopConnection();
            ResetMenu("Ready to play");
        }

        void Receive(Snapshot packet, Channel channel)
        {
            if (prediction == null) return;
            bool first = !Connected;
            var old = prediction.Confirmed;
            if (!prediction.Receive(packet)) return;
            lastContact = Time.unscaledTime;
            connecting = false;
            MatchState state = prediction.Confirmed;
            if (first || old.Phase != state.Phase || old.Round != state.Round)
            {
                controls.Clear();
                Diagnostics.Report("Side " + prediction.Side,state);
                if (state.Phase == Phase.Final) resultAt = Time.unscaledTime;
            }
            else if (trace && old.Tick/300 != state.Tick/300)
            {
                Diagnostics.Report("Side " + prediction.Side,state);
                Debug.Log($"RTT {net.TimeManager.RoundTripTime} ms");
            }
        }

        void Vote()
        {
            if (!Connected || prediction.Confirmed.Phase != Phase.Final) return;
            net.ClientManager.Broadcast(new ReplayVote { Round = prediction.Confirmed.Round });
            resultAt = float.PositiveInfinity;
        }

        void Tick()
        {
            if (!Connected || prediction.Confirmed.Phase != Phase.Live) return;
            Command command = bot ? Controls.Exercise(prediction) : controls.Read();
            net.ClientManager.Broadcast(prediction.Submit(command),Channel.Unreliable);
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) controls.Clear();
        }

        void Update()
        {
            if (prediction != null && Time.unscaledTime - lastContact > 10)
            {
                Leave();
                ui.Status("Connection timed out",false);
            }
            if (Connected)
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) { Leave(); return; }
                if (prediction.Confirmed.Phase == Phase.Live) controls.Poll();
                if (bot && prediction.Confirmed.Phase == Phase.Final && Time.unscaledTime-resultAt > 2) Vote();
            }
            var state = Connected ? prediction.Confirmed : default;
            var side = Connected ? prediction.Side : 0;
            var field = Connected ? prediction.Render((float)net.TimeManager.GetTickPercentAsDouble()) : default;
            view.Draw(field,state,side,!Connected);
            ui.Draw(state,side,Connected,net.TimeManager.RoundTripTime);
            if (capture != null && Time.unscaledTime-started > 1.5f)
            {
                int index = Connected ? (int)state.Phase+1 : 0;
                if (state.Phase == Phase.Live && state.TimeLeft < session.rules.seconds * MatchRules.Hz - 65)
                    index = 6;
                if ((captureMask & (1<<index)) == 0)
                {
                    captureMask |= 1<<index;
                    StartCoroutine(CaptureFrame(index));
                }
            }
        }
        System.Collections.IEnumerator CaptureFrame(int index)
        {
            yield return null;
            var camera = view.lens;
            var canvas = ui.Canvas;
            var target = RenderTexture.GetTemporary(Screen.width,Screen.height,24);
            var image = new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            var active = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(capture,index+".png"),image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = active;
                camera.targetTexture = null;
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                RenderTexture.ReleaseTemporary(target);
                Destroy(image);
            }
        }
    }
}
