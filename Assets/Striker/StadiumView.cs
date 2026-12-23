using UnityEngine;

namespace Striker
{
    public sealed class StadiumView : MonoBehaviour
    {
        public StadiumKit kit;
        public Athlete blue, red;
        public SpriteRenderer sky, ball, goalLeft, goalRight, ballShade;
        public Camera lens;
        public AudioSource speaker;

        struct Burst
        {
            public SpriteRenderer Renderer;
            public float Start, Life, Size;
            public int Dir;
        }
        readonly Burst[] pool = new Burst[32];
        int next;
        uint round, strike, bounce;
        float shake, lastBounce, lastTrail;
        float aspect;
        Vector3 home;
        Phase lastPhase;
        int lastCount;
        MatchRules rules;

        public static void Size(SpriteRenderer item, float w, float h)
        {
            Vector2 bounds = item.sprite.bounds.size;
            item.transform.localScale = new Vector3(w/bounds.x,h/bounds.y,1);
        }

        public void Setup(MatchRules balance)
        {
            rules = balance;
            for (int i=0;i<pool.Length;i++)
            {
                var obj = new GameObject("Burst " + i);
                obj.transform.SetParent(transform,false);
                var fx = obj.AddComponent<SpriteRenderer>();
                fx.sharedMaterial = ball.sharedMaterial;
                fx.enabled = false;
                pool[i].Renderer = fx;
            }
            Size(ball, rules.radius*2.21f,rules.radius*2.21f);
            float height = rules.crossbar/.735f;
            for (int side=-1;side<=1;side+=2)
            {
                var goal = side < 0 ? goalLeft : goalRight;
                goal.transform.position = new Vector3(side*(rules.goalLine+.89f),height*.378f,0);
                Size(goal,-side*2.99f,height);
            }
        }

        public void Sound(Cue cue, float volume = 1) => speaker.PlayOneShot(kit.sounds[(int)cue],volume);

        public void Flash(string key, Vector2 pos, float size, float life, float rotation = 0,
            int direction = 1, int order = 20)
        {
            ref Burst fx = ref pool[next++ % pool.Length];
            fx.Renderer.transform.SetPositionAndRotation(pos,Quaternion.Euler(0,0,rotation));
            fx.Renderer.sprite = kit.Find(key);
            fx.Renderer.sortingOrder = order;
            fx.Renderer.enabled = true;
            fx.Start = Time.time;
            fx.Life = life;
            fx.Size = size;
            fx.Dir = direction;
        }

        void CameraAndEffects()
        {
            if (!Mathf.Approximately(aspect,lens.aspect))
            {
                aspect = lens.aspect;
                float height = Mathf.Max(9.9f,18.85f/aspect);
                lens.orthographicSize = height*.5f;
                home = new Vector3(0,height*.31f,-10);
                sky.transform.position = new Vector3(0,height*.31f,0);
                Size(sky,height*aspect*1.025f,height*1.025f);
            }
            shake = Mathf.MoveTowards(shake,0,Time.deltaTime*.65f);
            lens.transform.position = home + new Vector3(Mathf.Sin(Time.time*142),Mathf.Cos(Time.time*119),0)*shake;
            foreach (var fx in pool)
            {
                if (!fx.Renderer.enabled) continue;
                float progress = (Time.time-fx.Start)/fx.Life;
                if (progress >= 1) { fx.Renderer.enabled = false; continue; }
                float w = fx.Size * (.68f + Mathf.Sqrt(progress)*.43f);
                Size(fx.Renderer,w*fx.Dir,w*fx.Renderer.sprite.rect.height/fx.Renderer.sprite.rect.width);
                fx.Renderer.color = new Color(1,1,1,Mathf.Min(1,(1-progress)*1.6f));
            }
        }

        void Signals(MatchState state, int side, Vector2 pos)
        {
            if (round != state.Round)
            {
                round = state.Round;
                strike = bounce = 0;
                lastCount = 0;
            }
            if (state.Phase == Phase.Countdown)
            {
                int count = (state.Delay+59)/60;
                if (count != lastCount) Sound(Cue.Countdown);
                lastCount = count;
            }
            if (state.Phase != lastPhase)
            {
                if (state.Phase == Phase.Live || state.Phase == Phase.Final) Sound(Cue.Whistle);
                if (state.Phase == Phase.Goal)
                {
                    Sound(Cue.Goal);
                    shake = .125f;
                    Flash("Effect_Impact_Starburst",pos,3.4f,.52f);
                    for (int i=-2;i<=2;i++) Flash("Effect_Confetti",new Vector2(3.3f*i,3.4f),5,1.65f,i*37);
                }
                if (state.Phase == Phase.Final && (side == 0 ? state.Blue>state.Red : state.Red>state.Blue))
                {
                    Sound(Cue.Victory);
                    Flash("Effect_Star_Shower",new Vector2(side == 0 ? -4 : 4,3),4,2);
                }
            }
            lastPhase = state.Phase;
            Football b = state.Field.Ball;
            if (strike != b.StrikeId)
            {
                Flash("Effect_Impact_Ring",pos,1.7f,.22f);
                shake = .062f;
                strike = b.StrikeId;
            }
            if (bounce != b.BounceId && Time.time - lastBounce > .115f)
            {
                Sound(Cue.BallBounce,.52f);
                lastBounce = Time.time;
                Flash("Effect_Impact_Starburst",pos,.76f,.13f);
            }
            bounce = b.BounceId;
        }

        public void Draw(World w, MatchState state, int side, bool menu)
        {
            if (!menu) Signals(state,side,w.Ball.P);
            else { lastPhase = Phase.Waiting; round = 0; }
            int result = state.Phase == Phase.Goal ? (state.Scorer == 0 ? 1 : -1)
                : state.Phase == Phase.Final ? state.Blue.CompareTo(state.Red) : 0;
            blue.Pose(w.Blue,state,result,rules,menu,this);
            red.Pose(w.Red,state,-result,rules,menu,this);
            ball.enabled = ballShade.enabled = !menu && state.Phase != Phase.Waiting && state.Phase != Phase.Final;
            ball.transform.position = w.Ball.P;
            ball.transform.rotation = Quaternion.Euler(0,0,w.Ball.Angle);
            ballShade.transform.position = new Vector3(w.Ball.P.x,0,0);
            ballShade.color = new Color(.02f,.06f,.1f,Mathf.Max(.07f,.4f-w.Ball.P.y*.08f));
            if (state.Phase == Phase.Live && w.Ball.V.sqrMagnitude > 160 && Time.time - lastTrail > .035f)
            {
                lastTrail = Time.time;
                Vector2 dir = w.Ball.V.normalized;
                Flash(w.Ball.LastTeam == 0 ? "Effect_Flame_Blue" : "Effect_Flame_Orange",
                    w.Ball.P-dir*.51f,1.32f,.105f,Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg,1,7);
            }
            CameraAndEffects();
        }
    }
}
