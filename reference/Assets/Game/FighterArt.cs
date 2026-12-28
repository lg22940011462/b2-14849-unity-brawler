using AlleyDock.Core;
using UnityEngine;
using static AlleyDock.Game.Stage;

namespace AlleyDock.Game
{
    /// <summary>角色剪影：几个关键点摆姿势，肘和膝用两段骨骼反算。</summary>
    public static class FighterArt
    {
        private struct Pose
        {
            public Vector2 Hip, Chest, Head, HandFront, HandBack, FootFront, FootBack;

            public static Pose Make(float hipX, float hipY, float chestX, float chestY, float headX, float headY,
                float hfX, float hfY, float hbX, float hbY, float ffX, float ffY, float fbX, float fbY) => new Pose
            {
                Hip = new Vector2(hipX, hipY), Chest = new Vector2(chestX, chestY), Head = new Vector2(headX, headY),
                HandFront = new Vector2(hfX, hfY), HandBack = new Vector2(hbX, hbY),
                FootFront = new Vector2(ffX, ffY), FootBack = new Vector2(fbX, fbY),
            };

            public static Pose Lerp(Pose a, Pose b, float t) => new Pose
            {
                Hip = Vector2.Lerp(a.Hip, b.Hip, t), Chest = Vector2.Lerp(a.Chest, b.Chest, t),
                Head = Vector2.Lerp(a.Head, b.Head, t), HandFront = Vector2.Lerp(a.HandFront, b.HandFront, t),
                HandBack = Vector2.Lerp(a.HandBack, b.HandBack, t), FootFront = Vector2.Lerp(a.FootFront, b.FootFront, t),
                FootBack = Vector2.Lerp(a.FootBack, b.FootBack, t),
            };
        }

        private static readonly Pose Guard = Pose.Make(0, .95f, .06f, 1.48f, .13f, 1.9f, .46f, 1.58f, .27f, 1.45f, .32f, 0, -.32f, 0);
        private static readonly Pose Reel = Pose.Make(-.05f, .92f, -.28f, 1.42f, -.5f, 1.8f, .2f, 1.15f, -.62f, 1.2f, .34f, 0, -.4f, 0);
        private static readonly Pose Lying = Pose.Make(.05f, .24f, -.5f, .27f, -.95f, .3f, -.35f, .08f, -.8f, .08f, .95f, .1f, .75f, .26f);
        private static readonly Pose Crouch = Pose.Make(0, .6f, .2f, 1.04f, .34f, 1.42f, .55f, .95f, .1f, .9f, .42f, 0, -.42f, 0);

        public static Color Accent(FighterKind kind) =>
            kind == FighterKind.Player ? Rgb(0x4fe3f0) :
            kind == FighterKind.Thug ? Rgb(0xffad42) :
            kind == FighterKind.Bruiser ? Rgb(0xbd95ff) : Rgb(0xff5a4d);

        public static float Scale(FighterKind kind) =>
            kind == FighterKind.Bruiser ? 1.14f : kind == FighterKind.Boss ? 1.28f : kind == FighterKind.Thug ? .96f : 1f;

        private static Pose Windup(Move move)
        {
            switch (move)
            {
                case Move.Jab1: return Pose.Make(0, .95f, 0, 1.49f, .06f, 1.91f, .18f, 1.56f, .25f, 1.45f, .32f, 0, -.32f, 0);
                case Move.Jab2: return Pose.Make(0, .95f, .02f, 1.49f, .08f, 1.91f, .5f, 1.58f, -.12f, 1.48f, .32f, 0, -.32f, 0);
                case Move.Jab3: return Pose.Make(-.05f, .8f, -.06f, 1.3f, .02f, 1.72f, .05f, .9f, .3f, 1.3f, .36f, 0, -.4f, 0);
                case Move.Heavy: return Pose.Make(-.05f, 1f, -.12f, 1.52f, -.1f, 1.95f, .3f, 1.6f, -.3f, 1.4f, .45f, .75f, -.2f, 0);
                case Move.Throw: return Pose.Make(.05f, .9f, .2f, 1.43f, .3f, 1.84f, .72f, 1.55f, .66f, 1.22f, .45f, 0, -.35f, 0);
                case Move.EnemySwing: return Pose.Make(-.08f, .94f, -.22f, 1.48f, -.22f, 1.9f, -.55f, 2.15f, .42f, 1.5f, .34f, 0, -.42f, 0);
                case Move.Charge: return Pose.Make(-.2f, .72f, .08f, 1.15f, .36f, 1.46f, -.3f, 1f, -.5f, 1.14f, .38f, 0, -.55f, 0);
                default: return Guard;
            }
        }

        private static Pose Strike(Move move)
        {
            switch (move)
            {
                case Move.Jab1: return Pose.Make(.08f, .93f, .3f, 1.47f, .36f, 1.89f, 1.13f, 1.6f, .32f, 1.44f, .42f, 0, -.32f, 0);
                case Move.Jab2: return Pose.Make(.1f, .93f, .32f, 1.46f, .4f, 1.87f, .42f, 1.5f, 1.15f, 1.52f, .46f, 0, -.3f, 0);
                case Move.Jab3: return Pose.Make(.14f, 1f, .3f, 1.56f, .3f, 1.98f, 1.02f, 2.05f, .1f, 1.3f, .58f, 0, -.24f, 0);
                case Move.Heavy: return Pose.Make(.16f, .98f, -.22f, 1.42f, -.34f, 1.82f, .12f, 1.55f, -.72f, 1.32f, 1.36f, 1.18f, -.06f, 0);
                case Move.Throw: return Pose.Make(.1f, .9f, .34f, 1.4f, .42f, 1.82f, .98f, 1.42f, .9f, 1.12f, .55f, 0, -.34f, 0);
                case Move.EnemySwing: return Pose.Make(.14f, .9f, .38f, 1.4f, .48f, 1.8f, 1.14f, 1.28f, .1f, 1.3f, .62f, 0, -.32f, 0);
                case Move.Charge: return Pose.Make(.1f, .86f, .5f, 1.22f, .86f, 1.42f, .72f, .98f, -.2f, 1.15f, .55f, .2f, -.66f, .1f);
                default: return Guard;
            }
        }

        private static Pose PoseFor(in FighterView f, float time)
        {
            switch (f.State)
            {
                case FighterState.Walk:
                {
                    var pose = Guard;
                    var phase = f.StateStep * (f.Kind == FighterKind.Player ? .24f : .17f);
                    var swing = Mathf.Cos(phase) * .34f;
                    pose.FootFront = new Vector2(.06f + swing, Mathf.Max(0, Mathf.Sin(phase)) * .2f);
                    pose.FootBack = new Vector2(-.06f - swing, Mathf.Max(0, -Mathf.Sin(phase)) * .2f);
                    var lift = Mathf.Abs(Mathf.Sin(phase)) * .05f;
                    pose.Hip.y += lift;
                    pose.Chest.y += lift;
                    pose.Head.y += lift;
                    return pose;
                }
                case FighterState.Startup:
                {
                    var t = f.StateStep / (float)Rules.Spec(f.Kind, f.Move).Startup;
                    var wind = Windup(f.Move);
                    if (f.Move == Move.Charge)
                    {
                        var charged = Pose.Lerp(Guard, wind, Mathf.Clamp01(t * 3f));
                        // 蓄力时发抖
                        charged.Chest.x += Mathf.Sin(f.StateStep * 2.4f) * .035f;
                        charged.Head.x += Mathf.Sin(f.StateStep * 2.4f) * .05f;
                        return charged;
                    }
                    return t < .7f ? Pose.Lerp(Guard, wind, t / .7f) : Pose.Lerp(wind, Strike(f.Move), (t - .7f) / .3f * .55f);
                }
                case FighterState.Active:
                {
                    var pose = Strike(f.Move);
                    if (f.Move == Move.Charge)
                    {
                        pose.FootFront.x += Mathf.Sin(f.StateStep * 1.3f) * .3f;
                        pose.FootBack.x -= Mathf.Sin(f.StateStep * 1.3f) * .3f;
                    }
                    return pose;
                }
                case FighterState.Recovery:
                {
                    var t = f.StateStep / (float)Rules.Spec(f.Kind, f.Move).Recovery;
                    var from = Strike(f.Move);
                    if (f.Move == Move.Throw && t < .5f)
                    {
                        var heave = Pose.Make(-.05f, .98f, -.2f, 1.52f, -.24f, 1.94f, -.25f, 2.2f, .1f, 2.0f, .4f, 0, -.45f, 0);
                        return Pose.Lerp(from, heave, t * 2f);
                    }
                    return Pose.Lerp(from, Guard, Mathf.Clamp01((t - .3f) / .7f));
                }
                case FighterState.Dodge:
                    return Crouch;
                case FighterState.Hitstun:
                    return Pose.Lerp(Reel, Guard, Mathf.Clamp01((f.StateStep - 9) / 8f));
                case FighterState.Down:
                    if (f.StateStep <= 9)
                    {
                        var fall = Pose.Lerp(Reel, Lying, f.StateStep / 9f);
                        var air = Mathf.Sin(f.StateStep / 9f * Mathf.PI) * .45f;
                        fall.Hip.y += air;
                        fall.Chest.y += air;
                        fall.Head.y += air;
                        fall.HandFront.y += air;
                        fall.FootFront.y += air;
                        return fall;
                    }
                    return f.StateStep > Rules.DownSteps - 8
                        ? Pose.Lerp(Lying, Crouch, (f.StateStep - (Rules.DownSteps - 8)) / 8f)
                        : Lying;
                default:
                {
                    var pose = Guard;
                    var bob = Mathf.Sin(time * 3.2f + f.Id) * .022f;
                    pose.Chest.y += bob;
                    pose.Head.y += bob;
                    pose.HandFront.y += bob;
                    pose.HandBack.y += bob;
                    return pose;
                }
            }
        }

        private static Vector2 Joint(Vector2 root, ref Vector2 end, float upper, float lower, float bend)
        {
            var delta = end - root;
            var distance = Mathf.Clamp(delta.magnitude, .05f, upper + lower - .001f);
            var direction = delta.sqrMagnitude > 1e-6f ? delta.normalized : Vector2.down;
            end = root + direction * distance;
            var along = (upper * upper - lower * lower + distance * distance) / (2 * distance);
            var height = Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
            return root + direction * along + new Vector2(-direction.y, direction.x) * (height * bend);
        }

        /// <param name="flash">0 到 1：受击闪白。</param>
        /// <param name="deadSteps">倒下动画的进度。分出胜负后模拟停住，所以由画面层自己计时。</param>
        public static void Draw(Painter p, in FighterView f, Vector2 feet, float depthScale, float time, float flash, float alpha,
            float deadSteps = 0)
        {
            var pose = f.State == FighterState.Dead
                ? Pose.Lerp(Reel, Lying, Mathf.Clamp01(deadSteps / 14f))
                : PoseFor(f, time);
            var scale = Scale(f.Kind) * depthScale;
            var accent = Accent(f.Kind);
            var fill = Color.Lerp(Rgb(0x141a2a), accent, .08f);
            var jacket = Color.Lerp(Rgb(0x141a2a), accent, f.Kind == FighterKind.Player ? .48f : .38f);
            var rim = accent;
            if (f.State == FighterState.Dead)
            {
                // 尸体用不透明的暗色：半透明会让叠在一起的肢体露出接缝，一堆尸体看着很乱
                var sink = Mathf.Clamp(deadSteps / 60f * .55f, 0f, .55f);
                var ground = Rgb(0x1d2230);
                rim = Color.Lerp(rim, ground, sink);
                jacket = Color.Lerp(jacket, ground, sink);
                fill = Color.Lerp(fill, ground, sink * .6f);
                accent = Color.Lerp(accent, ground, sink);
            }
            else if (f.State != FighterState.Down && f.State != FighterState.Dodge && f.Invulnerable && (f.StateStep / 5) % 2 == 0)
            {
                // 起身保护：亮边整体闪白
                rim = Color.Lerp(rim, Color.white, .85f);
                jacket = Color.Lerp(jacket, Color.white, .3f);
            }
            fill = Color.Lerp(fill, Color.white, flash);
            jacket = Color.Lerp(jacket, Color.white, flash);
            rim = Color.Lerp(rim, Color.white, flash);
            fill.a = jacket.a = rim.a = alpha;

            // 先整体描一圈亮边，再填内部，四肢交叠处不会出现杂线。
            Body(p, f, pose, feet, scale, rim, rim, rim, .048f, false);
            Body(p, f, pose, feet, scale, fill, jacket, accent, 0f, true);
        }

        private static void Body(Painter p, in FighterView f, Pose pose, Vector2 feet, float scale, Color fill, Color jacket,
            Color accent, float grow, bool details)
        {
            var facing = f.Facing;
            var alpha = fill.a;
            accent.a = alpha;
            Vector2 W(Vector2 local) => feet + new Vector2(local.x * facing, local.y) * scale;
            void Limb(Vector2 a, Vector2 b, float ra, float rb, Color color) =>
                p.Capsule(W(a), W(b), ra * scale + grow, rb * scale + grow, color);

            var big = f.Kind == FighterKind.Bruiser ? 1.3f : f.Kind == FighterKind.Boss ? 1.12f : 1f;
            var shoulderFront = pose.Chest + new Vector2(.07f, .1f);
            var shoulderBack = pose.Chest + new Vector2(-.12f, .1f);
            var handFront = pose.HandFront;
            var handBack = pose.HandBack;
            var elbowFront = Joint(shoulderFront, ref handFront, .44f, .44f, -1);
            var elbowBack = Joint(shoulderBack, ref handBack, .44f, .44f, -1);
            var footFront = pose.FootFront + new Vector2(0, .09f);
            var footBack = pose.FootBack + new Vector2(0, .09f);
            var kneeFront = Joint(pose.Hip + new Vector2(.06f, 0), ref footFront, .52f, .52f, 1);
            var kneeBack = Joint(pose.Hip + new Vector2(-.08f, 0), ref footBack, .52f, .52f, 1);
            var back = details ? Color.Lerp(fill, Color.black, .25f) : fill;
            back.a = alpha;

            // 远侧手脚
            Limb(shoulderBack, elbowBack, .1f * big, .085f * big, back);
            Limb(elbowBack, handBack, .085f * big, .07f * big, back);
            Limb(handBack, handBack, .11f * big, .11f * big, back);
            Limb(pose.Hip, kneeBack, .14f * big, .11f * big, back);
            Limb(kneeBack, footBack, .11f * big, .085f * big, back);
            Limb(footBack, footBack + new Vector2(.16f, -.02f), .09f, .075f, back);

            // 躯干与头
            Limb(pose.Hip, pose.Chest + new Vector2(0, .04f), .17f * big, .25f * big, jacket);
            Limb(pose.Chest, pose.Head, .09f, .08f, fill);
            Limb(pose.Head, pose.Head, .21f, .21f, fill);

            if (f.Kind == FighterKind.Boss)
            {
                // 长风衣下摆
                var sway = -.18f - (f.State == FighterState.Active ? .3f : 0f);
                var a = W(pose.Chest + new Vector2(-.22f, 0));
                var b = W(pose.Hip + new Vector2(-.42f + sway, -.48f));
                var c = W(pose.Hip + new Vector2(.02f, -.4f));
                var d = W(pose.Hip + new Vector2(.2f, .05f));
                if (grow > 0)
                {
                    p.Line(a, b, grow * 2, fill);
                    p.Line(b, c, grow * 2, fill);
                    p.Line(c, d, grow * 2, fill);
                }
                p.Polygon(jacket, a, b, c, d);
            }

            // 近侧腿与手臂
            Limb(pose.Hip, kneeFront, .15f * big, .115f * big, fill);
            Limb(kneeFront, footFront, .115f * big, .09f * big, fill);
            Limb(footFront, footFront + new Vector2(.19f, -.02f), .095f, .08f, fill);
            Limb(shoulderFront, elbowFront, .11f * big, .09f * big, jacket);
            Limb(elbowFront, handFront, .09f * big, .075f * big, fill);
            var fist = (f.Kind == FighterKind.Bruiser ? .18f : .12f);
            Limb(handFront, handFront, fist, fist, fill);

            var forearm = (handFront - elbowFront).normalized;
            if (f.Kind == FighterKind.Boss)
                Limb(handFront - forearm * .15f, handFront + forearm * .58f, .05f, .065f, grow > 0 ? fill : Alpha(Rgb(0x9aa6b4), alpha));
            else if (f.Kind == FighterKind.Thug)
                Limb(handFront, handFront + forearm * .3f, .035f, .055f, grow > 0 ? fill : Alpha(Rgb(0x8c7a5a), alpha));

            // 头部特征
            switch (f.Kind)
            {
                case FighterKind.Thug: // 鸭舌帽
                    Limb(pose.Head + new Vector2(-.14f, .13f), pose.Head + new Vector2(.1f, .15f), .09f, .09f, grow > 0 ? fill : Alpha(accent, alpha));
                    Limb(pose.Head + new Vector2(.1f, .12f), pose.Head + new Vector2(.34f, .1f), .035f, .025f, grow > 0 ? fill : Alpha(accent, alpha));
                    break;
                case FighterKind.Boss: // 宽檐帽
                    Limb(pose.Head + new Vector2(-.34f, .15f), pose.Head + new Vector2(.34f, .15f), .04f, .04f, fill);
                    Limb(pose.Head + new Vector2(-.1f, .24f), pose.Head + new Vector2(.1f, .24f), .11f, .11f, fill);
                    if (details) Limb(pose.Head + new Vector2(-.19f, .18f), pose.Head + new Vector2(.19f, .18f), .03f, .03f, accent);
                    break;
                case FighterKind.Player:
                    if (details)
                    {
                        // 头带和被风扯起的飘带
                        Limb(pose.Head + new Vector2(-.18f, .07f), pose.Head + new Vector2(.19f, .08f), .035f, .035f, accent);
                        var wave = Mathf.Sin(f.StateStep * .3f) * .08f;
                        Limb(pose.Head + new Vector2(-.19f, .07f), pose.Head + new Vector2(-.42f, .02f + wave), .032f, .022f, accent);
                        Limb(pose.Head + new Vector2(-.42f, .02f + wave), pose.Head + new Vector2(-.6f, .08f - wave), .022f, .008f, accent);
                    }
                    break;
            }

            if (!details) return;
            // 拳套/绑带、腰带和朝向一侧的眼睛高光，让朝向一眼可见
            Limb(handFront, handFront, fist * .62f, fist * .62f, Alpha(accent, alpha));
            Limb(pose.Hip + new Vector2(-.13f, .06f), pose.Hip + new Vector2(.14f, .06f), .035f, .035f, Alpha(accent, alpha));
            if (f.State != FighterState.Dead)
                Limb(pose.Head + new Vector2(.09f, .01f), pose.Head + new Vector2(.17f, .01f), .022f, .022f, Alpha(Color.white, alpha));
        }

        private static Color Alpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
