using HeadBall.Audio;
using HeadBall.Input;
using HeadBall.Networking.Client;
using HeadBall.Presentation;
using HeadBall.Simulation;
using HeadBall.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace HeadBall.Editor
{
    /// <summary>Lays out all screens of the client.</summary>
    internal sealed class UiBuilder
    {
        private static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 Top = new Vector2(0.5f, 1f);
        private static readonly Color Gold = new Color(1f, 0.83f, 0.28f);
        private static readonly Color Soft = new Color(0.78f, 0.87f, 1f);

        private readonly UiFactory _ui;
        private readonly PlayerInputCollector _input;

        public UiBuilder(AudioDirector audio, PlayerInputCollector input)
        {
            _ui = new UiFactory(audio);
            _input = input;
        }

        public UiFlow Build(ClientSession session, ClientMatchRunner runner, MatchEventTracker match)
        {
            var root = new GameObject("UI", typeof(RectTransform)) { layer = LayerMask.NameToLayer("UI") };
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();

            RectTransform safeArea = _ui.Stretch(root.transform, "Safe Area");
            safeArea.gameObject.AddComponent<SafeAreaFitter>();

            HudScreen hud = BuildHud(safeArea);
            UiPanel touch = BuildTouchControls(safeArea);
            BannerView banner = BuildBanner(safeArea);
            ResultScreen result = BuildResult(safeArea);
            MainMenuScreen menu = BuildMenu(safeArea);

            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

            var flow = root.AddComponent<UiFlow>();
            flow.Set("_session", session).Set("_runner", runner).Set("_match", match).Set("_input", _input);
            flow.Set("_menu", menu).Set("_hud", hud).Set("_result", result).Set("_touchControls", touch).Set("_banner", banner);
            return flow;
        }

        private HudScreen BuildHud(Transform parent)
        {
            UiPanel panel = _ui.Screen(parent, "HUD", false, 1f);
            Transform root = panel.transform;

            TMP_Text blueScore = BuildPlayerBar(root, "Blue", -1f, out TMP_Text blueName);
            TMP_Text redScore = BuildPlayerBar(root, "Red", 1f, out TMP_Text redName);

            Image board = _ui.Image(root, "Scoreboard", UiFactory.UiSprite("UI_Scoreboard_Timer"), Top, new Vector2(0f, -98f), new Vector2(440f, 177f));
            TMP_Text clock = _ui.Text(board.transform, "Clock", "1:30", 70f, Color.white, new Vector2(0.5f, 0.42f), new Vector2(0f, -2f), new Vector2(300f, 80f));

            Button leave = _ui.Button(root, "Leave", "UI_Button_Red", "LEAVE", 34f, new Vector2(0f, 1f), new Vector2(110f, -62f), new Vector2(164f, 88f), out _);

            Image pingBox = _ui.Image(root, "Connection", ContentPaths.Sprite(ArtPreparation.RoundedBox), Vector2.one, new Vector2(-104f, -56f), new Vector2(158f, 50f));
            pingBox.color = new Color(0.04f, 0.09f, 0.18f, 0.72f);
            Image dot = _ui.Image(pingBox.transform, "Dot", ContentPaths.Sprite(ArtPreparation.Dot), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(18f, 18f));
            TMP_Text ping = _ui.Text(pingBox.transform, "Ping", "0 ms", 28f, Color.white, Centre, new Vector2(14f, 0f), new Vector2(110f, 40f), headline: false);

            TMP_Text waiting = _ui.Text(root, "Waiting", "WAITING FOR A RIVAL...", 52f, Gold, Top, new Vector2(0f, -250f), new Vector2(900f, 70f));

            var hud = panel.gameObject.AddComponent<HudScreen>();
            hud.Set("_panel", panel).Set("_blueScore", blueScore).Set("_redScore", redScore).Set("_blueName", blueName).Set("_redName", redName);
            hud.Set("_clock", clock).Set("_ping", ping).Set("_pingDot", dot).Set("_waiting", waiting).Set("_leave", leave);
            return hud;
        }

        /// <param name="direction">-1 for the left bar, 1 for the mirrored right bar.</param>
        private TMP_Text BuildPlayerBar(Transform root, string team, float direction, out TMP_Text name)
        {
            Image bar = _ui.Image(root, $"{team} Bar", UiFactory.UiSprite($"UI_PlayerBar_{team}"), Top, new Vector2(direction * 408f, -92f), new Vector2(400f, 171f));
            float Mirror(float x) => direction < 0f ? x : 1f - x;

            Image portrait = _ui.Image(bar.transform, "Portrait", ContentPaths.Sprite($"{team}Player.png", $"{team}Player_Head"), new Vector2(Mirror(0.207f), 0.5f), new Vector2(0f, 2f), new Vector2(98f, 116f));
            portrait.rectTransform.localScale = new Vector3(-direction, 1f, 1f);
            name = _ui.Text(bar.transform, "Name", "YOU", 26f, Color.white, new Vector2(Mirror(0.55f), 0.79f), Vector2.zero, new Vector2(140f, 34f), headline: false);
            return _ui.Text(bar.transform, "Score", "0", 64f, Color.white, new Vector2(Mirror(0.665f), 0.45f), new Vector2(0f, -1f), new Vector2(150f, 70f));
        }

        private UiPanel BuildTouchControls(Transform parent)
        {
            UiPanel panel = _ui.Screen(parent, "Touch Controls", false, 1f);
            Transform root = panel.transform;
            Vector2 left = Vector2.zero, right = new Vector2(1f, 0f);
            TouchButton(root, "Move Left", "UI_MoveLeft", left, new Vector2(128f, 106f), new Vector2(196f, 172f), PlayerButtons.Left, PlayerButtons.None);
            TouchButton(root, "Move Right", "UI_MoveRight", left, new Vector2(342f, 106f), new Vector2(196f, 172f), PlayerButtons.Right, PlayerButtons.None);
            TouchButton(root, "Jump", "UI_Jump", right, new Vector2(-336f, 106f), new Vector2(178f, 178f), PlayerButtons.JumpHeld, PlayerButtons.JumpPressed);
            TouchButton(root, "Kick", "UI_Kick", right, new Vector2(-124f, 120f), new Vector2(204f, 204f), PlayerButtons.None, PlayerButtons.KickPressed);
            return panel;
        }

        private void TouchButton(Transform root, string name, string sprite, Vector2 anchor, Vector2 position, Vector2 size, PlayerButtons held, PlayerButtons pressed)
        {
            Image image = _ui.Image(root, name, UiFactory.UiSprite(sprite), anchor, position, size);
            image.raycastTarget = true;
            // Thumbs are imprecise: accept touches a bit outside of the artwork.
            image.raycastPadding = new Vector4(-8f, -30f, -8f, -24f);
            var group = image.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0.72f;
            image.gameObject.AddComponent<TouchButton>().Set("_input", _input).Set("_group", group).Set("_held", held).Set("_pressed", pressed);
        }

        private BannerView BuildBanner(Transform parent)
        {
            RectTransform root = _ui.Stretch(parent, "Banner");
            root.gameObject.AddComponent<Canvas>();
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            RectTransform content = _ui.Node(root, "Content", Centre, new Vector2(0f, 205f), new Vector2(1000f, 320f));
            Image ribbon = _ui.Image(content, "Ribbon", UiFactory.UiSprite("UI_Banner_Gold"), Centre, new Vector2(0f, -6f), new Vector2(940f, 300f));
            TMP_Text title = _ui.Text(content, "Title", "GOAL!", 170f, Color.white, Centre, new Vector2(0f, 24f), new Vector2(1200f, 200f));
            TMP_Text subtitle = _ui.Text(content, "Subtitle", "You scored!", 54f, Color.white, Centre, new Vector2(0f, -150f), new Vector2(900f, 70f));

            var banner = root.gameObject.AddComponent<BannerView>();
            banner.Set("_group", group).Set("_content", content).Set("_title", title).Set("_subtitle", subtitle).Set("_ribbon", ribbon);
            return banner;
        }

        private ResultScreen BuildResult(Transform parent)
        {
            UiPanel panel = _ui.Screen(parent, "Result", false, 0.8f);
            Transform root = panel.transform;
            Image frame = _ui.Image(root, "Frame", UiFactory.UiSprite("UI_Panel_Header"), Centre, new Vector2(0f, 10f), new Vector2(740f, 640f));
            frame.raycastTarget = true;
            _ui.Text(frame.transform, "Header", "FULL TIME", 40f, Soft, Top, new Vector2(0f, -54f), new Vector2(400f, 60f), headline: false);

            _ui.Image(frame.transform, "Ribbon", UiFactory.UiSprite("UI_Banner_Gold"), Centre, new Vector2(0f, 128f), new Vector2(700f, 206f));
            TMP_Text outcome = _ui.Text(frame.transform, "Outcome", "VICTORY!", 104f, Gold, Centre, new Vector2(0f, 146f), new Vector2(700f, 130f));

            Portrait(frame.transform, "Blue", -1f);
            Portrait(frame.transform, "Red", 1f);
            TMP_Text blueScore = _ui.Text(frame.transform, "Blue Score", "0", 112f, new Color(0.45f, 0.76f, 1f), Centre, new Vector2(-88f, -28f), new Vector2(160f, 130f));
            _ui.Text(frame.transform, "Dash", "-", 90f, Color.white, Centre, new Vector2(0f, -28f), new Vector2(60f, 130f));
            TMP_Text redScore = _ui.Text(frame.transform, "Red Score", "0", 112f, new Color(1f, 0.5f, 0.42f), Centre, new Vector2(88f, -28f), new Vector2(160f, 130f));
            TMP_Text winner = _ui.Text(frame.transform, "Winner", "Blue wins the match", 38f, Color.white, Centre, new Vector2(0f, -112f), new Vector2(640f, 50f), headline: false);

            Button rematch = _ui.Button(frame.transform, "Rematch", "UI_Button_Green", "REMATCH", 46f, Centre, new Vector2(-152f, -200f), new Vector2(276f, 134f), out _);
            Button menu = _ui.Button(frame.transform, "Menu", "UI_Button_Blue", "MENU", 46f, Centre, new Vector2(152f, -200f), new Vector2(276f, 134f), out _);
            TMP_Text status = _ui.Text(root, "Rematch Status", string.Empty, 44f, Gold, Centre, new Vector2(0f, -352f), new Vector2(900f, 60f));

            var result = panel.gameObject.AddComponent<ResultScreen>();
            result.Set("_panel", panel).Set("_outcome", outcome).Set("_winner", winner).Set("_blueScore", blueScore).Set("_redScore", redScore);
            result.Set("_rematchStatus", status).Set("_rematch", rematch).Set("_menu", menu);
            return result;
        }

        private void Portrait(Transform parent, string team, float direction)
        {
            Image portrait = _ui.Image(parent, $"{team} Portrait", ContentPaths.Sprite($"{team}Player.png", $"{team}Player_Head"), Centre, new Vector2(direction * 234f, -26f), new Vector2(134f, 159f));
            portrait.rectTransform.localScale = new Vector3(-direction, 1f, 1f);
        }

        private MainMenuScreen BuildMenu(Transform parent)
        {
            UiPanel panel = _ui.Screen(parent, "Main Menu", true, 1.04f);
            Transform root = panel.transform;

            RectTransform title = _ui.Node(root, "Title", Top, new Vector2(0f, -150f), new Vector2(1200f, 260f));
            _ui.Text(title, "Name", "HEAD BALL", 210f, Gold, Centre, new Vector2(0f, 22f), new Vector2(1300f, 230f));
            _ui.Text(title, "Tagline", "ONE VS ONE. NINETY SECONDS.", 50f, Color.white, Centre, new Vector2(0f, -104f), new Vector2(1000f, 60f));

            Image frame = _ui.Image(root, "Frame", UiFactory.UiSprite("UI_Panel_Header"), Centre, new Vector2(0f, -118f), new Vector2(620f, 590f));
            frame.raycastTarget = true;
            Transform box = frame.transform;
            _ui.Text(box, "Header", "JOIN A MATCH", 40f, Soft, Top, new Vector2(0f, -50f), new Vector2(400f, 60f), headline: false);

            _ui.Text(box, "Address Label", "SERVER ADDRESS", 30f, Soft, Top, new Vector2(0f, -122f), new Vector2(500f, 40f), headline: false);
            TMP_InputField address = _ui.InputField(box, "Address", "127.0.0.1", Top, new Vector2(0f, -180f), new Vector2(490f, 74f), 64, TMP_InputField.ContentType.Standard);
            _ui.Text(box, "Port Label", "PORT", 30f, Soft, Top, new Vector2(0f, -244f), new Vector2(500f, 40f), headline: false);
            TMP_InputField port = _ui.InputField(box, "Port", "7770", Top, new Vector2(0f, -302f), new Vector2(240f, 74f), 5, TMP_InputField.ContentType.IntegerNumber);

            Button connect = _ui.Button(box, "Connect", "UI_Button_Green", "PLAY", 60f, Top, new Vector2(0f, -424f), new Vector2(320f, 154f), out TextMeshProUGUI label);
            TMP_Text status = _ui.Text(box, "Status", string.Empty, 32f, Color.white, Top, new Vector2(0f, -526f), new Vector2(560f, 50f), headline: false);
            status.textWrappingMode = TextWrappingModes.Normal;
            status.enableAutoSizing = true;
            status.fontSizeMin = 22f;
            status.fontSizeMax = 32f;

            _ui.Text(root, "Help", "A / D  MOVE      W / SPACE  JUMP      K / S  KICK      HOLD A DIRECTION TO AIM", 32f, Color.white, new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(1500f, 44f));

            var menu = panel.gameObject.AddComponent<MainMenuScreen>();
            menu.Set("_panel", panel).Set("_title", title).Set("_address", address).Set("_port", port);
            menu.Set("_connect", connect).Set("_connectLabel", label).Set("_status", status);
            return menu;
        }
    }
}
