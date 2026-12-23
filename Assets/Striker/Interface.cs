using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Striker
{
    // Coordinates are in a 1600 x 900 reference canvas. Safe area anchors track the device.
    public sealed class Interface
    {
        static readonly Color Navy = new Color32(9,25,49,255);
        static readonly Color Gold = new Color32(255,212,75,255);
        static readonly Color Ice = new Color32(161,219,255,255);
        static readonly Vector2 Center = new Vector2(.5f,.5f);
        public Canvas Canvas { get; }
        readonly StadiumView view;
        readonly RectTransform root, menu, hud, pad, final, notice;
        readonly Text status, clock, left, right, banner, identity, latency, outcome, result, voteLabel;
        readonly Button connect, rematch;
        readonly InputField host, port;
        readonly Image ribbon;
        
        Rect safe;
        int lastSeconds = -1, lastBlue = -1, lastRed = -1, lastDelay = -1;
        Phase phase;
        bool busy;
        float changedAt, pingTime;

        static RectTransform Box(Transform parent, string name, float x, float y, float w, float h,
            Vector2? anchor = null)
        {
            var box = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(parent,false);
            box.anchorMin = box.anchorMax = anchor ?? Center;
            box.sizeDelta = new Vector2(w,h);
            box.anchoredPosition = new Vector2(x,y);
            return box;
        }

        static RectTransform Layer(Transform parent, string name)
        {
            var layer = Box(parent,name,0,0,0,0);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            return layer;
        }

        Image Art(Transform parent,string key,float x,float y,float w,float h,Vector2? anchor = null)
        {
            var image = Box(parent,key ?? "Fill",x,y,w,h,anchor).gameObject.AddComponent<Image>();
            if (key != null) image.sprite = view.kit.Find(key);
            image.raycastTarget = false;
            return image;
        }

        Text Label(Transform parent,string value,float x,float y,float w,float h,int size,
            Color color,bool outline = false,Vector2? anchor = null)
        {
            var label = Box(parent,"Label",x,y,w,h,anchor).gameObject.AddComponent<Text>();
            label.font = view.kit.font;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.fontSize = size;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.color = color;
            label.raycastTarget = false;
            label.text = value;
            if (outline)
            {
                var edge = label.gameObject.AddComponent<Outline>();
                edge.effectColor = Navy;
                edge.effectDistance = Vector2.one * Mathf.Max(2,size*.054f);
            }
            return label;
        }

        Button ActionButton(Transform parent,string key,string value,float x,float y,float w,float h,
            Action action,Vector2? anchor = null)
        {
            Image art = Art(parent,"UI_"+key,x,y,w,h,anchor);
            art.raycastTarget = true;
            var button = art.gameObject.AddComponent<Button>();
            button.targetGraphic = art;
            button.navigation = new Navigation {mode = Navigation.Mode.None};
            button.onClick.AddListener(() => { view.Sound(Cue.ButtonClick); action(); });
            Label(art.transform,value,0,2,w,h,Mathf.RoundToInt(h*.36f),Color.white,true);
            return button;
        }

        InputField Field(Transform parent,string title,string value,float x,float w,bool numeric)
        {
            Label(parent,title,x,51,w,38,22,Ice);
            var rim = Art(parent,null,x,-6,w,66);
            rim.color = new Color32(73,119,156,255);
            var area = Art(rim.transform,null,0,0,w-5,61);
            area.color = Navy;
            area.raycastTarget = true;
            var label = Label(area.transform,"",0,0,w-24,53,29,Color.white);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            var field = area.gameObject.AddComponent<InputField>();
            field.targetGraphic = area;
            field.textComponent = label;
            field.characterLimit = numeric ? 5 : 63;
            field.contentType = numeric ? InputField.ContentType.IntegerNumber : InputField.ContentType.Standard;
            field.text = value;
            return field;
        }

        void Key(string name,float x,float y,float w,float h,Action<bool> change)
        {
            var image = Art(pad,"UI_"+name,x,y,w,h,new Vector2(x>0?0:1,0));
            image.color = new Color(1,1,1,.92f);
            image.raycastTarget = true;
            image.gameObject.AddComponent<TouchKey>().Changed = change;
        }

        public Interface(StadiumView view, Controls controls, Action<string,ushort> join,
            Action leave,Action vote,ushort defaultPort)
        {
            this.view = view;
            
            var canvas = new GameObject("Stadium UI",typeof(RectTransform),typeof(Canvas),
                typeof(CanvasScaler),typeof(GraphicRaycaster)).GetComponent<Canvas>();
            Canvas = canvas;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600,900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            new GameObject("Event System",typeof(EventSystem),typeof(InputSystemUIInputModule));
            root = Layer(canvas.transform,"Safe Area");
            menu = Layer(root,"Connect");
            var card = Art(menu,"UI_Panel_Header",0,-66,565,492).transform;
            Label(card,"ONLINE   /   1v1",0,205,400,52,28,Ice);
            Label(card,"JOIN A MATCH",0,117,480,70,51,Color.white,true);
            host = Field(card,"SERVER ADDRESS","127.0.0.1",-70,304,false);
            port = Field(card,"PORT",defaultPort.ToString(),162,125,true);
            connect = ActionButton(card,"Button_Green","CONNECT",0,-119,305,105,() =>
            {
                if (busy) { leave(); return; }
                string address = host.text.Trim();
                if (address.Length == 0 || Uri.CheckHostName(address) == UriHostNameType.Unknown ||
                    !ushort.TryParse(port.text,out ushort number) || number == 0)
                {
                    Status("Check the address and port",false);
                    return;
                }
                join(address,number);
            });
            status = Label(card,"Ready to play",0,-188,490,46,24,Ice);
            var logo = Box(menu,"Logo",0,297,700,190);
            logo.localRotation = Quaternion.Euler(0,0,3);
            Art(logo,"Ball",0,75,106,106);
            var title = Label(logo,"HEAD <color=#FFD349>BALL</color>",0,-4,740,160,113,Color.white,true);
            title.fontStyle = FontStyle.BoldAndItalic;
            Label(logo,"N  E  T  W  O  R  K",0,-82,550,55,30,Color.white,true);
            if (!Application.isMobilePlatform)
                Label(menu,"A / D    MOVE          SPACE    JUMP          J    KICK          K    LOB",0,-385,1100,53,25,Color.white,true);

            hud = Layer(root,"Score and time");
            var top = Box(hud,"Scoreboard",0,-76,800,155,new Vector2(.5f,1));
            Art(top,"UI_PlayerBar_Blue",-234,-8,320,123);
            Art(top,"UI_PlayerBar_Red",234,-8,320,123);
            Art(top,"BluePlayer_Head",-332,-6,73,87);
            Art(top,"RedPlayer_Head",332,-6,73,87).rectTransform.localScale = new Vector3(-1,1,1);
            left = Label(top,"0",-213,-12,150,95,59,Color.white,true);
            right = Label(top,"0",213,-12,150,95,59,Color.white,true);
            Art(top,"UI_Scoreboard_Timer",0,-2,339,140);
            clock = Label(top,"1:30",0,-15,220,70,45,Color.white);
            identity = Label(hud,"",140,-48,258,55,26,Color.white,true,Vector2.up);
            latency = Label(hud,"",140,-87,210,40,21,Ice,true,Vector2.up);
            ActionButton(hud,"Button_Red","EXIT",-97,-53,147,68,leave,Vector2.one);
            pad = Layer(hud,"Touch controls");
            Key("MoveLeft",105,88,158,138,p => controls.Left = p);
            Key("MoveRight",290,88,158,138,p => controls.Right = p);
            Key("Jump",-295,92,152,152,p => { if(p) controls.Pending |= Command.Jump; });
            Key("Kick",-105,97,168,168,p => { if(p) controls.Pending |= Command.Kick; });

            notice = Box(hud,"Announcement",0,150,690,180);
            ribbon = Art(notice,"UI_Banner_Gold",0,0,704,187);
            banner = Label(notice,"",0,15,660,120,51,Navy);

            final = Layer(root,"Full time");
            var panel = Art(final,"UI_Panel_Header",0,0,612,636).transform;
            Label(panel,"FULL TIME",0,263,400,55,33,Ice);
            outcome = Label(panel,"",0,143,512,118,72,Gold,true);
            result = Label(panel,"",0,34,523,96,42,Color.white,true);
            rematch = ActionButton(panel,"Button_Green","REMATCH",0,-97,332,105,vote);
            voteLabel = rematch.GetComponentInChildren<Text>();
            ActionButton(panel,"Button_Blue","MENU",0,-215,278,94,leave);
        }

        public void Status(string message,bool connecting)
        {
            busy = connecting;
            host.interactable = port.interactable = !busy;
            connect.GetComponentInChildren<Text>().text = connecting ? "CANCEL" : "CONNECT";
            status.text = message;
        }

        public void Draw(MatchState state, int side, bool online, long ping)
        {
            if (safe != Screen.safeArea)
            {
                safe = Screen.safeArea;
                Vector2 screen = new Vector2(Screen.width,Screen.height);
                root.anchorMin = safe.min / screen;
                root.anchorMax = safe.max / screen;
            }
            menu.gameObject.SetActive(!online);
            hud.gameObject.SetActive(online && state.Phase != Phase.Final);
            final.gameObject.SetActive(online && state.Phase == Phase.Final);
            if (!online) { phase = Phase.Waiting; return; }

            identity.text = side == 0 ? "YOU   /   BLUE" : "YOU   /   RED";
            if (Time.time > pingTime) { latency.text = ping + " ms"; pingTime = Time.time + .6f; }
            int seconds = (state.TimeLeft+59)/60;
            if (lastSeconds != seconds)
            {
                clock.text = $"{seconds/60}:{seconds%60:00}";
                clock.color = seconds <= 10 ? Gold : Color.white;
                lastSeconds = seconds;
            }
            if (lastBlue != state.Blue) left.text = (lastBlue = state.Blue).ToString();
            if (lastRed != state.Red) right.text = (lastRed = state.Red).ToString();
            if (phase != state.Phase)
            {
                phase = state.Phase;
                changedAt = Time.time;
                lastDelay = -1;
                if (phase == Phase.Final)
                {
                    int difference = (state.Blue-state.Red)*(side==0?1:-1);
                    outcome.text = difference > 0 ? "VICTORY" : difference < 0 ? "DEFEAT" : "DRAW";
                    result.text = $"<color=#6EC8FF>BLUE  {state.Blue}</color>   –   <color=#FF8076>{state.Red}  RED</color>";
                }
            }
            if (phase == Phase.Final)
            {
                bool voted = (state.Votes & (1 << side)) != 0;
                rematch.interactable = !voted;
                voteLabel.text = voted ? "WAITING…" : state.Votes==0 ? "REMATCH" : "ACCEPT";
                return;
            }
            pad.gameObject.SetActive(phase == Phase.Live || phase == Phase.Countdown);
            int count = (state.Delay+59)/60;
            if (phase == Phase.Countdown && count != lastDelay)
            {
                lastDelay = count;
                changedAt = Time.time;
                banner.text = count.ToString();
            }
            float elapsed = Time.time - changedAt;
            notice.gameObject.SetActive(phase != Phase.Live || elapsed < .56f);
            if (!notice.gameObject.activeSelf) return;
            bool large = phase == Phase.Countdown || phase == Phase.Live;
            ribbon.enabled = !large;
            banner.fontSize = large ? 106 : phase == Phase.Waiting ? 34 : 52;
            banner.color = large ? Color.white : Navy;
            if (large && !banner.TryGetComponent<Outline>(out _))
            {
                var edge = banner.gameObject.AddComponent<Outline>();
                edge.effectDistance = new Vector2(5,5);
                edge.effectColor = Navy;
            }
            if (banner.TryGetComponent<Outline>(out var border)) border.enabled = large;
            if (phase == Phase.Waiting) banner.text = "WAITING FOR RIVAL";
            if (phase == Phase.Live) banner.text = "GO!";
            if (phase == Phase.Goal) banner.text = state.Scorer == 0 ? "BLUE GOAL!" : "RED GOAL!";
            notice.localScale = Vector3.one * (1 + .24f*Mathf.Exp(-elapsed*9));
        }
    }
}
