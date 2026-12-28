using System.Collections.Generic;
using AlleyDock.Core;
using UnityEngine;
using static AlleyDock.Game.Stage;

namespace AlleyDock.Game
{
    /// <summary>把模拟快照画出来：布景、预兆、角色、命中特效和雨。只读，不改战斗状态。</summary>
    public sealed class WorldView
    {
        public sealed class DamageNumber
        {
            public Vector2 Position;
            public int Amount;
            public bool OnPlayer;
            public float Born;
        }

        public const float NumberLife = .75f;

        private struct Spark
        {
            public Vector2 Position;
            public bool Heavy;
            public Color Color;
            public float Born;
            public int Seed;
        }

        private readonly Camera _camera;
        private readonly Painter _back, _front;
        private readonly List<Spark> _sparks = new List<Spark>();
        private readonly Dictionary<int, float> _hitAt = new Dictionary<int, float>();
        private readonly Dictionary<int, int> _previousX = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _trail = new Dictionary<int, int>();
        private readonly List<int> _order = new List<int>();
        private readonly Dictionary<int, float> _diedAt = new Dictionary<int, float>();
        private float _cameraX = 7.4f;
        private float _shake;

        public List<DamageNumber> Numbers { get; } = new List<DamageNumber>();

        public WorldView(Transform parent, Camera camera, Material material)
        {
            _camera = camera;
            _back = new Painter(parent, "Backdrop", material, 0);
            _front = new Painter(parent, "Actors", material, 1);
        }

        public void Reset()
        {
            _sparks.Clear();
            _hitAt.Clear();
            _previousX.Clear();
            _trail.Clear();
            _diedAt.Clear();
            Numbers.Clear();
            _shake = 0;
            _cameraX = 0;
        }

        /// <summary>登记一次命中：闪白、抖动、火花、伤害数字。</summary>
        public void OnHit(in HitEvent hit, in FighterView target, float time)
        {
            var at = Ground(target.X, target.Z) + new Vector2(0, 1.35f * FighterArt.Scale(target.Kind));
            var heavy = hit.Damage >= 10;
            _hitAt[target.Id] = time;
            _sparks.Add(new Spark
            {
                Position = at, Heavy = heavy, Born = time, Seed = hit.Step * 31 + hit.TargetId,
                Color = target.Id == 0 ? Rgb(0xff6b5a) : Rgb(0xfff2b0),
            });
            Numbers.Add(new DamageNumber
            {
                Position = at + new Vector2((Hash(hit.Step + hit.TargetId) - .5f) * .5f, .5f),
                Amount = hit.Damage, OnPlayer = target.Id == 0, Born = time,
            });
            if (heavy) _shake = Mathf.Max(_shake, target.Id == 0 ? .14f : .09f);
        }

        public void Draw(Simulation simulation, float time, float deltaTime, bool titleScreen)
        {
            var fighters = simulation.Fighters;
            var district = simulation.District;
            UpdateCamera(fighters[0], time, deltaTime, titleScreen);

            _back.Clear();
            Backdrop.Draw(_back, district, _cameraX, time);
            _back.Apply();

            _front.Clear();
            if (titleScreen)
            {
                TitleFigures(time);
                Backdrop.Rain(_front, _cameraX, time, district);
                _front.Apply();
                return;
            }
            DrawExit(simulation, time);

            // 远的先画；死者垫在活人下面。
            _order.Clear();
            for (var i = 0; i < fighters.Count; i++) _order.Add(i);
            _order.Sort((a, b) =>
            {
                var deadA = fighters[a].State == FighterState.Dead;
                var deadB = fighters[b].State == FighterState.Dead;
                if (deadA != deadB) return deadA ? -1 : 1;
                var depth = fighters[b].Z.CompareTo(fighters[a].Z);
                return depth != 0 ? depth : a.CompareTo(b);
            });

            // 先画尸体，再画地面预兆，最后画活人，预兆不会被尸体盖住。
            foreach (var index in _order)
                if (fighters[index].State == FighterState.Dead)
                {
                    Shadow(fighters[index]);
                    DrawFighter(fighters[index], time);
                }
            for (var i = 1; i < fighters.Count; i++)
                if (fighters[i].Move == Move.Charge && (fighters[i].State == FighterState.Startup || fighters[i].State == FighterState.Active))
                    Telegraph(fighters[i], time);
            foreach (var index in _order)
                if (fighters[index].State != FighterState.Dead) Shadow(fighters[index]);
            foreach (var index in _order)
                if (fighters[index].State != FighterState.Dead) DrawFighter(fighters[index], time);
            foreach (var index in _order)
            {
                var fighter = fighters[index];
                if (fighter.Id != 0 && fighter.State != FighterState.Dead) HealthBar(fighter);
                if (fighter.Move == Move.Charge && fighter.State == FighterState.Startup) Alarm(fighter, time);
            }
            DrawSparks(time);
            Backdrop.Rain(_front, _cameraX, time, district);
            _front.Apply();

            Numbers.RemoveAll(n => time - n.Born > NumberLife);
        }

        private void UpdateCamera(in FighterView player, float time, float deltaTime, bool titleScreen)
        {
            var aspect = Mathf.Max(.5f, _camera.aspect);
            _camera.orthographicSize = Mathf.Max(4.2f, 4.2f * (16f / 9f) / aspect);
            var half = _camera.orthographicSize * aspect;
            var target = titleScreen ? 9f + Mathf.Sin(time * .12f) * 2.5f : player.X / 1000f;
            var min = half - 1f;
            var max = Width + 1f - half;
            target = min < max ? Mathf.Clamp(target, min, max) : Width / 2f;
            _cameraX = _cameraX == 0 || titleScreen ? target : Mathf.Lerp(_cameraX, target, 1 - Mathf.Exp(-deltaTime * 6f));
            _shake = Mathf.MoveTowards(_shake, 0, deltaTime * .55f);
            var offset = new Vector2(Mathf.Sin(time * 83f), Mathf.Cos(time * 71f)) * _shake;
            _camera.transform.position = new Vector3(_cameraX + offset.x, offset.y, -10f);
        }

        /// <summary>供界面层换算世界坐标。</summary>
        public Vector3 ToViewport(Vector2 world) => _camera.WorldToViewportPoint(world);

        private void DrawFighter(in FighterView f, float time)
        {
            var feet = Ground(f.X, f.Z);
            var depth = 1f - f.Z / 3000f * .08f;
            var flash = 0f;
            if (_hitAt.TryGetValue(f.Id, out var hit))
            {
                var age = time - hit;
                if (age < .1f) flash = 1f - age / .1f * .6f;
                if (age < .18f) feet.x += Mathf.Sin(age * 130f) * .07f * (1f - age / .18f);
            }

            if (f.State == FighterState.Dodge)
            {
                // 闪避残影：沿运动反方向叠两层半透明
                if (_previousX.TryGetValue(f.Id, out var last) && last != f.X) _trail[f.Id] = f.X > last ? 1 : -1;
                var direction = _trail.TryGetValue(f.Id, out var d) ? d : -f.Facing;
                for (var i = 2; i >= 1; i--)
                    FighterArt.Draw(_front, f, feet - new Vector2(direction * .38f * i, 0), depth, time, 0, .3f / i);
            }
            _previousX[f.Id] = f.X;

            var deadSteps = 0f;
            if (f.State == FighterState.Dead)
            {
                if (!_diedAt.TryGetValue(f.Id, out var died)) _diedAt[f.Id] = died = time;
                deadSteps = (time - died) * 60f;
            }
            FighterArt.Draw(_front, f, feet, depth, time, flash, 1f, deadSteps);

            // 出拳出脚的弧光
            if (f.State == FighterState.Active && f.Move != Move.Charge && f.Move != Move.Throw && f.StateStep <= 3)
            {
                var reach = Rules.Spec(f.Kind, f.Move).Range / 1000f;
                var height = f.Move == Move.Heavy ? 1.15f : f.Move == Move.Jab3 ? 1.85f : 1.5f;
                var center = feet + new Vector2(0, height * FighterArt.Scale(f.Kind));
                var color = f.Id == 0 ? Rgb(0xbff8ff, .75f) : Rgb(0xffd0a0, .75f);
                var previous = center + new Vector2(f.Facing * reach * .55f, .42f);
                for (var i = 1; i <= 6; i++)
                {
                    var t = i / 6f;
                    var next = center + new Vector2(f.Facing * reach * (.55f + .45f * Mathf.Sin(t * Mathf.PI)), .42f - t * .84f);
                    _front.Line(previous, next, .07f * Mathf.Sin(t * Mathf.PI * .9f + .15f), color);
                    previous = next;
                }
            }
        }

        /// <summary>标题画面两侧各站一个放大的剪影：玩家和头目。</summary>
        private void TitleFigures(float time)
        {
            var heroFeet = new Vector2(_cameraX - 5.7f, -2.9f);
            var bossFeet = new Vector2(_cameraX + 5.95f, -2.9f);
            _front.Ellipse(heroFeet, 1f, .2f, Rgb(0x000000, .55f), Rgb(0x000000, .1f));
            _front.Ellipse(bossFeet, 1.2f, .24f, Rgb(0x000000, .55f), Rgb(0x000000, .1f));
            FighterArt.Draw(_front, FighterView.Portrait(FighterKind.Player, 1), heroFeet, 1.6f, time, 0, 1f);
            FighterArt.Draw(_front, FighterView.Portrait(FighterKind.Boss, -1), bossFeet, 1.45f, time, 0, 1f);
        }

        private void Shadow(in FighterView f)
        {
            var feet = Ground(f.X, f.Z);
            var size = .55f * FighterArt.Scale(f.Kind) * (f.State == FighterState.Down || f.State == FighterState.Dead ? 1.6f : 1f);
            _front.Ellipse(feet, size, size * .23f, Rgb(0x000000, .55f), Rgb(0x000000, .15f));
            // 脚下圈：玩家常亮，方便在人堆里找到自己并对齐纵深
            if (f.State == FighterState.Dead) return;
            var color = FighterArt.Accent(f.Kind);
            color.a = f.Id == 0 ? .8f : .35f;
            var width = f.Id == 0 ? .035f : .022f;
            var previous = feet + new Vector2(size, 0);
            for (var i = 1; i <= 24; i++)
            {
                var angle = i / 24f * Mathf.PI * 2;
                var next = feet + new Vector2(Mathf.Cos(angle) * size, Mathf.Sin(angle) * size * .23f);
                _front.Line(previous, next, width, color);
                previous = next;
            }
        }

        private void HealthBar(in FighterView f)
        {
            var scale = FighterArt.Scale(f.Kind);
            var lying = f.State == FighterState.Down;
            var at = Ground(f.X, f.Z) + new Vector2(0, lying ? .85f : 2.42f * scale);
            var width = f.Kind == FighterKind.Boss ? 1.3f : .95f;
            _front.Rect(at.x - width / 2 - .03f, at.y - .03f, width + .06f, .16f, Rgb(0x05070d, .85f));
            _front.Rect(at.x - width / 2, at.y, width, .1f, Rgb(0x3a2a33));
            _front.Rect(at.x - width / 2, at.y, width * Mathf.Clamp01(f.Hp / (float)f.MaxHp), .1f, FighterArt.Accent(f.Kind));
        }

        /// <summary>冲撞的地面预兆：范围与实际命中区一致（冲刺距离 + 判定距离，纵深 ±400）。</summary>
        private void Telegraph(in FighterView f, float time)
        {
            var startup = f.State == FighterState.Startup;
            var progress = startup ? f.StateStep / (float)Rules.Charge.Startup : 1f;
            var remaining = startup
                ? Rules.Charge.Active * Rules.ChargeSpeed + Rules.Charge.Range
                : (Rules.Charge.Active - f.StateStep) * Rules.ChargeSpeed + Rules.Charge.Range;
            var x0 = f.X;
            var x1 = Mathf.Clamp(f.X + f.Facing * remaining, 0, Rules.MaxX);
            var z0 = f.Z - Rules.HitDepth;
            var z1 = f.Z + Rules.HitDepth;
            Vector2 G(float x, float z) => Ground(x, z);

            var pulse = .5f + .5f * Mathf.Sin(time * 22f);
            _front.Quad(G(x0, z0), G(x0, z1), G(x1, z1), G(x1, z0), Rgb(0xff2a1f, .24f + .12f * pulse));
            var fill = Mathf.Lerp(x0, x1, progress);
            _front.Quad(G(x0, z0), G(x0, z1), G(fill, z1), G(fill, z0), Rgb(0xff3b22, .42f));

            var edge = Color.Lerp(Rgb(0xff4a30), Rgb(0xffd23a), pulse);
            _front.Line(G(x0, z0), G(x1, z0), .07f, edge);
            _front.Line(G(x0, z1), G(x1, z1), .07f, edge);
            _front.Line(G(x1, z0), G(x1, z1), .07f, edge);
            _front.Line(G(x0, z0), G(x0, z1), .07f, edge);

            var spacing = 800f;
            var phase = Mathf.Repeat(time * 2600f, spacing);
            for (var d = phase; d < Mathf.Abs(x1 - x0) - 200f; d += spacing)
            {
                var tip = x0 + f.Facing * (d + 180f);
                var tail = x0 + f.Facing * d;
                _front.Line(G(tail, z0 + 120), G(tip, f.Z), .09f, Rgb(0xffe08a, .85f));
                _front.Line(G(tail, z1 - 120), G(tip, f.Z), .09f, Rgb(0xffe08a, .85f));
            }
        }

        private void Alarm(in FighterView f, float time)
        {
            var at = Ground(f.X, f.Z) + new Vector2(0, 3.05f * FighterArt.Scale(f.Kind));
            var size = 1f + .15f * Mathf.Sin(time * 20f);
            _front.Glow(at, .6f * size, .6f * size, Rgb(0xff3b22, .7f));
            _front.Polygon(Rgb(0xffd23a), at + new Vector2(0, .34f) * size, at + new Vector2(.34f, -.24f) * size, at + new Vector2(-.34f, -.24f) * size);
            _front.Capsule(at + new Vector2(0, .14f) * size, at + new Vector2(0, -.05f) * size, .04f, .03f, Rgb(0x2a0d08));
            _front.Circle(at + new Vector2(0, -.15f) * size, .045f, Rgb(0x2a0d08));
        }

        /// <summary>清场后在街区右端画出口指示。</summary>
        private void DrawExit(Simulation simulation, float time)
        {
            if (simulation.District >= 3 || simulation.Phase != Phase.Playing || !Cleared(simulation)) return;
            var glow = .5f + .3f * Mathf.Sin(time * 4f);
            _front.Quad(Ground(19000, 0), Ground(19000, 3000), Ground(20000, 3000), Ground(20000, 0), Rgb(0x63ffb4, .16f * glow + .08f));
            for (var i = 0; i < 3; i++)
            {
                var at = Ground(18200 + i * 450 + Mathf.Repeat(time * 700f, 450f), 1500);
                _front.Line(at + new Vector2(-.18f, .3f), at, .11f, Rgb(0x8dffcb, glow));
                _front.Line(at + new Vector2(-.18f, -.3f), at, .11f, Rgb(0x8dffcb, glow));
            }
        }

        public static bool Cleared(Simulation simulation)
        {
            var fighters = simulation.Fighters;
            for (var i = 1; i < fighters.Count; i++)
                if (fighters[i].State != FighterState.Dead) return false;
            return true;
        }

        private void DrawSparks(float time)
        {
            for (var i = _sparks.Count - 1; i >= 0; i--)
            {
                var spark = _sparks[i];
                var age = (time - spark.Born) / (spark.Heavy ? .28f : .18f);
                if (age >= 1)
                {
                    _sparks.RemoveAt(i);
                    continue;
                }
                var size = spark.Heavy ? 1.0f : .65f;
                var color = spark.Color;
                color.a = 1 - age;
                _front.Glow(spark.Position, size * .7f * (1 - age * .5f), size * .7f * (1 - age * .5f), new Color(1, 1, 1, .8f * (1 - age)));
                for (var ray = 0; ray < 9; ray++)
                {
                    var angle = (ray + Hash(spark.Seed + ray)) / 9f * Mathf.PI * 2;
                    var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    var length = size * (.3f + Hash(spark.Seed + ray + 30) * .5f);
                    _front.Line(spark.Position + direction * (length * age * 1.3f),
                        spark.Position + direction * (length * (.5f + age)), .06f * (1 - age) + .01f, color);
                }
            }
        }
    }
}
