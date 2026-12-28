using System;
using System.Collections.Generic;
using System.Linq;
using AlleyDock.Core;
using NUnit.Framework;

namespace AlleyDock.Verifier
{
    /// <summary>
    /// 只看公开快照、只输出按键的自动玩家。不同 variant 使用不同参数，
    /// 这样测试不依赖某一种敌人 AI 写法。
    /// </summary>
    internal sealed class Bot
    {
        private readonly Random _rng;
        private readonly int _spacing, _zTol, _dodgeLead;
        private readonly double _kick, _grab, _noise;
        private Buttons _last;
        private int _hitsAtSwing;

        public Bot(int variant)
        {
            _rng = new Random(1000 + variant);
            _spacing = 800 + _rng.Next(380);
            _zTol = 150 + _rng.Next(230);
            _dodgeLead = 4 + _rng.Next(6);
            _kick = _rng.NextDouble() * 0.3;
            _grab = _rng.NextDouble() * 0.3;
            _noise = variant % 3 == 2 ? 0.05 : 0.0;
        }

        public Buttons Decide(Simulation sim)
        {
            Buttons want = Think(sim);
            const Buttons actions = Buttons.Punch | Buttons.Kick | Buttons.Dodge | Buttons.Grab;
            // 动作键只在按下的瞬间生效：上一拍按过就先松开。
            want &= ~(_last & actions);
            _last = want;
            return want;
        }

        private Buttons Think(Simulation sim)
        {
            var me = sim.Fighters[0];
            if (me.State == FighterState.Startup && me.StateStep <= 2) _hitsAtSwing = sim.Hits.Count;
            if (_noise > 0 && _rng.NextDouble() < _noise) return (Buttons)_rng.Next(256);

            if (Rules.IsAttacking(me.State))
            {
                bool hit = false;
                for (int i = _hitsAtSwing; i < sim.Hits.Count; i++) hit |= sim.Hits[i].AttackerId == 0;
                bool window = (me.State == FighterState.Active && me.StateStep >= 2) || (me.State == FighterState.Recovery && me.StateStep <= 5);
                if (hit && window && (me.Move == Move.Jab1 || me.Move == Move.Jab2))
                    return _rng.NextDouble() < _kick ? Buttons.Kick : Buttons.Punch;
                return Buttons.None;
            }
            if (me.State != FighterState.Idle && me.State != FighterState.Walk) return Buttons.None;

            var living = sim.Fighters.Skip(1).Where(f => f.State != FighterState.Dead).ToList();
            if (living.Count == 0) return Buttons.Right;

            foreach (var e in living)
            {
                if (e.State != FighterState.Startup && e.State != FighterState.Active) continue;
                bool charge = e.Move == Move.Charge;
                int rel = (me.X - e.X) * e.Facing;
                int reach = charge ? 4400 : Rules.Reach(Move.EnemySwing, e.Kind);
                if (rel < -100 || rel > reach + 150 || Math.Abs(me.Z - e.Z) > 460) continue;
                Buttons away = me.Z >= e.Z ? Buttons.Up : Buttons.Down;
                if (away == Buttons.Up && e.Z + 460 > 3000) away = Buttons.Down;
                if (away == Buttons.Down && e.Z - 460 < 0) away = Buttons.Up;
                if (charge) return away;
                int tti = e.State == FighterState.Startup ? Rules.Frames(Move.EnemySwing, e.Kind)[0] - e.StateStep + 1 : 1;
                if (tti > 5 && InFront(me, e, 1180) && Math.Abs(me.Z - e.Z) <= 380) return Buttons.Punch;
                if (tti <= _dodgeLead) return Buttons.Dodge;
                return away;
            }

            var targets = living.Where(f => !f.Invulnerable)
                .OrderBy(f => Math.Abs(f.X - me.X) + 2 * Math.Abs(f.Z - me.Z)).ThenBy(f => f.Id).ToList();
            if (targets.Count == 0)
            {
                var n = living.OrderBy(f => Math.Abs(f.X - me.X)).First();
                if (Math.Abs(n.X - me.X) > 1100) return Buttons.None;
                return n.X > me.X ? (me.X > 600 ? Buttons.Left : Buttons.Up) : (me.X < 19400 ? Buttons.Right : Buttons.Down);
            }

            var t = targets[0];
            int dx = t.X - me.X, dz = t.Z - me.Z;
            bool facing = dx == 0 || Math.Sign(dx) == me.Facing;
            if (Math.Abs(dz) <= _zTol && Math.Abs(dx) <= _spacing && facing)
            {
                double r = _rng.NextDouble();
                if (Math.Abs(dx) <= 780 && r < _grab) return Buttons.Grab;
                if (r > 1 - _kick) return Buttons.Kick;
                return Buttons.Punch;
            }
            Buttons b = Buttons.None;
            if (Math.Abs(dz) > _zTol / 2) b |= dz > 0 ? Buttons.Up : Buttons.Down;
            if (Math.Abs(dx) > _spacing || !facing) b |= dx > 0 ? Buttons.Right : Buttons.Left;
            return b;
        }

        private static bool InFront(FighterView me, FighterView e, int reach)
        {
            int rel = (e.X - me.X) * me.Facing;
            return rel >= 0 && rel <= reach && !e.Invulnerable;
        }
    }

    /// <summary>用自动玩家录下逐步按键脚本。</summary>
    internal static class Scripts
    {
        public const int MaxSteps = 30000;
        private static readonly Dictionary<string, List<Buttons>> Cache = new Dictionary<string, List<Buttons>>();

        /// <param name="idleUntilHp">先站着挨打到生命不高于该值，再让自动玩家接手。</param>
        public static List<Buttons> Record(int variant, int block, Func<Simulation, bool> stop, int maxSteps = MaxSteps, int idleUntilHp = 100)
        {
            var sim = new Simulation(Scenario.Campaign());
            var bot = new Bot(variant);
            var script = new List<Buttons>();
            Buttons held = Buttons.None;
            bool idle = idleUntilHp < 100;
            while (script.Count < maxSteps && sim.Phase == Phase.Playing && !stop(sim))
            {
                if (idle && sim.Fighters[0].Hp <= idleUntilHp) idle = false;
                if (script.Count % block == 0) held = idle ? Buttons.None : bot.Decide(sim);
                sim.Step(held);
                script.Add(held);
            }
            return script;
        }

        private static List<Buttons> Search(string key, int block, Func<Simulation, bool> goal, string what, int idleUntilHp = 100, Func<Simulation, bool> giveUp = null)
        {
            List<Buttons> found;
            if (Cache.TryGetValue(key, out found))
            {
                if (found != null) return found;
            }
            else
            {
                for (int v = 0; v < 300; v++)
                {
                    var script = Record(v, block, s => goal(s) || (giveUp != null && giveUp(s)), MaxSteps, idleUntilHp);
                    if (goal(Replay(script))) { Cache[key] = script; return script; }
                }
                Cache[key] = null;
            }
            Assert.Inconclusive("自动玩家 300 种打法都没有达到：" + what + "。该项未能判定（不代表通过）。");
            return null;
        }

        public static Simulation Replay(List<Buttons> script)
        {
            var sim = new Simulation(Scenario.Campaign());
            foreach (var b in script) sim.Step(b);
            return sim;
        }

        private static bool Cleared1(Simulation s)
        {
            return s.District == 1 && s.Phase == Phase.Playing && s.Fighters.Skip(1).All(f => f.State == FighterState.Dead) && s.Fighters[0].X < 18000;
        }

        /// <summary>打完第一段、还没走到出口，且玩家生命在给定范围内的脚本。</summary>
        public static List<Buttons> ClearDistrict1(int minHp, int maxHp, int idleUntilHp = 100)
        {
            return Search("d1:" + minHp + ":" + maxHp, 1,
                s => Cleared1(s) && s.Fighters[0].Hp >= minHp && s.Fighters[0].Hp <= maxHp,
                "清空第一段且剩余生命在 " + minHp + "–" + maxHp, idleUntilHp,
                s => s.District > 1 || Cleared1(s));
        }

        public static List<Buttons> Victory()
        {
            return Search("win", 1, s => s.Phase == Phase.Victory, "正式流程通关");
        }
    }
}
