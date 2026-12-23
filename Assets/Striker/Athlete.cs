using UnityEngine;

namespace Striker
{
    public sealed class Athlete : MonoBehaviour
    {
        public Transform head, torso, backArm, frontArm, backFoot, boot;
        public SpriteRenderer shadow;
        public int direction;

        LegSkin rear, lead;
        Sprite shirt;
        Vector2 root, rootVelocity;
        float speed, stride, air, rise, landingAge, kickAge, headerAge, tracking, reaction;
        float lastJump, kickPeak;
        bool airborne, descending, planting, wasMenu;
        Phase lastPhase;
        byte lastSwing;
        uint round, lastBounce, lastHeaderTick, sampleTick;

        void Awake()
        {
            shirt = FitShorts(torso.GetComponentInChildren<SpriteRenderer>());
            rear = new LegSkin(backFoot,false);
            lead = new LegSkin(boot,true);
        }

        void OnDestroy()
        {
            rear?.Dispose();
            lead?.Dispose();
            Destroy(shirt);
        }

        // Both torso slices include two painted thigh caps. End their geometry at
        // the shorts hem so the moving thighs don't acquire a second outline.
        static Sprite FitShorts(SpriteRenderer renderer)
        {
            var sprite = Instantiate(renderer.sprite);
            float w = sprite.rect.width, h = sprite.rect.height;
            var hem = new Vector2[] {
                new(0,0), new(w,0), new(w,579), new(391,591), new(356,601),
                new(310,606), new(268,605), new(233,601), new(215,610),
                new(169,614), new(128,613), new(91,606), new(48,594), new(0,577)
            };
            for (int i=0; i<hem.Length; i++) hem[i].y = h-hem[i].y;
            var triangles = new ushort[(hem.Length-2)*3];
            for (int i=0; i<hem.Length-2; i++)
            {
                triangles[3*i+1] = (ushort)(i+1);
                triangles[3*i+2] = (ushort)(i+2);
            }
            sprite.OverrideGeometry(hem,triangles);
            renderer.sprite = sprite;
            return sprite;
        }

        static float Ease(float from, float to, float t) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,t));

        static float Follow(float value, float target, float rate, float dt) =>
            Mathf.Lerp(value,target,1-Mathf.Exp(-rate*dt));

        static void Bend(Transform joint, float angle) =>
            joint.localRotation = Quaternion.Euler(0,0,angle);

        void ResetPose(Vector2 position, MatchState state)
        {
            root = position;
            rootVelocity = default;
            round = state.Round;
            lastBounce = state.Field.Ball.BounceId;
            sampleTick = state.Tick;
            lastHeaderTick = 0;
            lastSwing = 0;
            lastJump = -1;
            airborne = descending = planting = false;
            speed = stride = air = rise = reaction = tracking = 0;
            landingAge = kickAge = headerAge = 10;
        }

        void MoveVisual(Runner runner, MatchRules rules, StadiumView stage, float dt)
        {
            // Limit single-frame corrections as well as trailing distance. Hard
            // resets are handled separately, without easing across the pitch.
            Vector2 target = runner.P;
            float x = Mathf.SmoothDamp(root.x,target.x,ref rootVelocity.x,.038f);
            root.x = Mathf.MoveTowards(root.x,x,dt*rules.speed*1.35f);

            // A buffered jump can skip the ground sample entirely, particularly on
            // the remote view. A reversal just above the pitch is one footfall.
            if (airborne && runner.V.y < -3) descending = true;
            bool rebound = descending && runner.V.y > 1 && Mathf.Min(root.y,target.y) < .48f;
            if (airborne && (target.y < .018f || rebound || (descending && target.y < .105f)) && landingAge > .24f)
                planting = true;
            float y = planting ? 0 : Mathf.SmoothDamp(root.y,target.y,ref rootVelocity.y,.028f);
            root.y = Mathf.MoveTowards(root.y,y,dt*rules.jumpSpeed*1.25f);
            if (!planting) root = target + Vector2.ClampMagnitude(root-target,.56f);
            if (planting && root.y <= 0) Land(stage);
            if (!airborne && target.y > .055f && (runner.V.y > 1 || target.y > .16f && landingAge > .24f))
            {
                airborne = true;
                if (Time.time-lastJump > .22f && runner.V.y > 3)
                {
                    stage.Sound(Cue.Jump,.47f);
                    lastJump = Time.time;
                }
            }
        }

        void Land(StadiumView stage)
        {
            airborne = descending = planting = false;
            rootVelocity.y = landingAge = 0;
            stage.Sound(Cue.Landing,.45f);
            stage.Flash("Effect_Landing_Dust",new Vector2(root.x,.12f),1.5f,.29f);
        }

        // Render samples may repeat or move backwards after reconciliation. They signal
        // transitions only. Once triggered, each accent runs on the client's frame clock.
        void Actions(Runner runner, MatchState state, MatchRules rules, StadiumView stage, float dt)
        {
            float duration = rules.kickCooldown*MatchRules.Dt;
            bool started = runner.Swing > 0 && (lastSwing == 0 || runner.Swing-lastSwing > rules.kickCooldown/2);
            if (started && kickAge > duration*.72f && runner.Swing > rules.kickCooldown/3)
            {
                kickAge = 0;
                kickPeak = (runner.Aim & Command.Low) != 0 ? 57 : (runner.Aim & Command.High) != 0 ? 83 : 72;
                stage.Sound(Cue.Kick,.62f);
                stage.Flash("Effect_Kick_Swoosh",root + new Vector2(direction*.8f,.63f),1.3f,.19f,0,direction);
            }
            lastSwing = runner.Swing;

            // Only confirmed impacts can cue a header. Use the matching snapshot's
            // positions for both players so a corrected ball cannot replay the nod.
            var ball = state.Field.Ball;
            int side = direction > 0 ? 0 : 1;
            var player = state.Field.Player(side);
            Vector2 delta = ball.P-player.P-Vector2.up*1.67f;
            if (lastBounce != ball.BounceId && (lastHeaderTick == 0 || state.Tick-lastHeaderTick > 12))
            {
                // Use the confirmed tick interval for missed samples and duplicate
                // suppression. Packet arrival times must not shorten the nod.
                float span = Mathf.Min(4,state.Tick-sampleTick)*MatchRules.Dt;
                float distance = HeaderDistance(ball,player,span);
                if (distance < .535f+rules.radius+.12f &&
                    distance <= HeaderDistance(ball,state.Field.Player(1-side),span))
                {
                    lastHeaderTick = state.Tick;
                    headerAge = 0;
                }
            }
            sampleTick = state.Tick;
            lastBounce = ball.BounceId;
            float look = Ease(.2f,.9f,delta.y)*Ease(2.4f,.4f,Mathf.Abs(delta.x))*Ease(3.2f,1.1f,delta.y);
            tracking = Follow(tracking,look,14,dt);
        }

        // Closest approach along the outgoing path since the last visual sample.
        static float HeaderDistance(Football ball, Runner player, float span)
        {
            Vector2 offset = ball.P-player.P-Vector2.up*1.67f;
            Vector2 relative = ball.V-player.V;
            float separating = Vector2.Dot(offset,relative);
            if (separating <= 0) return float.PositiveInfinity;
            float elapsed = Mathf.Min(span,separating/relative.sqrMagnitude);
            Vector2 contact = offset-relative*elapsed;
            return contact.y < -.29f ? float.PositiveInfinity : contact.magnitude;
        }

        public void Pose(Runner runner, MatchState state, int outcome, MatchRules rules,
            bool menu, StadiumView stage)
        {
            float dt = Time.deltaTime;
            bool live = !menu && state.Phase == Phase.Live;
            bool final = state.Phase == Phase.Final;
            Vector2 target = menu ? new Vector2(-direction*5.28f,-.48f) : runner.P;
            if (final) target = new Vector2(-direction*5.3f,0);
            if (round != state.Round || menu != wasMenu ||
                (state.Phase != lastPhase && !live && state.Phase != Phase.Goal))
                ResetPose(target,state);
            wasMenu = menu;
            landingAge += dt;
            kickAge += dt;
            headerAge += dt;
            if (live)
            {
                MoveVisual(runner,rules,stage,dt);
                Actions(runner,state,rules,stage,dt);
            }
            else if (state.Phase == Phase.Goal)
            {
                reaction = Mathf.MoveTowards(reaction,1,dt*4);
                root.x = Follow(root.x,target.x,18,dt);
                root.y = Mathf.MoveTowards(root.y,0,dt*8);
                // The goal snapshot can arrive mid-descent on just one client.
                // Finish the step before transitioning to the reaction pose.
                if (airborne && root.y <= 0) Land(stage);
                tracking = Follow(tracking,0,14,dt);
            }
            if (final) reaction = 1;
            lastPhase = state.Phase;

            float win = outcome > 0 ? reaction : 0;
            float loss = outcome < 0 ? reaction : 0;
            float hop = win*Mathf.Pow(Mathf.Sin(Time.time*6),2)*.48f;
            float size = menu ? 2.35f : final ? 1.75f : 1.105f;
            transform.position = root+Vector2.up*hop;
            transform.localScale = new Vector3(direction*size,size,1);
            shadow.transform.position = new Vector3(root.x,menu ? -.49f : 0,0);
            shadow.color = new Color(.02f,.08f,.13f,.4f-Mathf.Clamp((root.y+hop)*.11f,0,.25f));

            speed = Follow(speed,live ? direction*runner.V.x/rules.speed : 0,19,dt);
            float flight = airborne ? Ease(.015f,.35f,root.y) : 0;
            air = Follow(air,flight,airborne ? 24 : 31,dt);
            rise = Follow(rise,live ? Mathf.Clamp(runner.V.y/rules.jumpSpeed,-1,1) : -1,22,dt);
            stride = Mathf.Repeat(stride + dt*speed*21*(1-air),2*Mathf.PI);
            Animate(rules.kickCooldown*MatchRules.Dt,win,loss);
        }

        void Animate(float duration, float win, float loss)
        {
            float breath = Mathf.Sin(Time.time*3.45f+direction);
            float run = Ease(.025f,.95f,Mathf.Abs(speed))*(1-air);
            float step = Mathf.Sin(stride)*run;
            float pass = Mathf.Cos(stride);
            float land = Ease(0,.045f,landingAge)*Ease(.205f,.045f,landingAge)*(1-.8f*air);
            float jump = Ease(-.7f,.65f,rise);
            float nod = Ease(0,.066f,headerAge)*Ease(.25f,.066f,headerAge);
            float recoil = Ease(.07f,.14f,headerAge)*Ease(.32f,.14f,headerAge);

            // Load, accelerate through the contact window, carry through and settle.
            float u = kickAge/duration;
            float load = Ease(0,.115f,u)*Ease(.32f,.115f,u);
            float drive = Ease(.115f,.32f,u)*Ease(.89f,.42f,u);
            float kick = Ease(0,.14f,u)*Ease(.94f,.49f,u);
            float counter = Ease(.1f,.37f,u)*Ease(.96f,.45f,u);
            float lean = -6*speed + 2*step - 5*load + 10*counter - 5*land - 5*nod - 6*loss;
            float hipY = .60f + .01f*breath*(1-run) + run*(.04f*pass*pass-.038f)
                - .064f*land - .023f*load - .023f*loss + .018f*air;
            torso.localPosition = new Vector3(-.045f*counter,hipY,0);
            Bend(torso,lean);
            Bend(head,1.35f*breath - lean*.56f + 6*tracking - 12*nod + 3*recoil
                + 3*air*rise - 5*land - 13*loss + 9*win);
            float spread = air*(13+9*jump) + 11*land;
            float arm = -33*step*(1-kick);
            Bend(frontArm,Mathf.Lerp(-3+2*breath+arm-spread+11*load-34*counter,-97+10*breath,win));
            Bend(backArm,Mathf.Lerp(2-2*breath-arm+spread-9*load+26*counter,94+10*breath,win));

            float cross = Mathf.Max(0,step);
            float front = -32*step - 11*cross + air*(10+28*jump);
            float back = 30*step + 10*cross - air*(26-9*jump);
            float swing = -21*load + kickPeak*drive;
            float lift = .12f*run*(1-kick);
            // Clear the opposing boot as the nearer knee passes the supporting leg.
            float reach = .075f*cross*cross*(1-kick);
            lead.Bend(lean,front*(1-kick)+swing,(front*.37f-12*cross)*(1-kick)-17*load+(kickPeak-32)*drive,
                -reach,lift*Ease(.32f,-.87f,pass),Mathf.Max(air,kick));
            rear.Bend(lean,back*(1-kick)-7*counter,back*.32f*(1-kick),
                reach,lift*Ease(-.32f,.87f,pass),air);
        }
    }
}
