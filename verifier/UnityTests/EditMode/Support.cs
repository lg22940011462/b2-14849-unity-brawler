using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AlleyDock.Core;
using NUnit.Framework;

namespace AlleyDock.Verifier
{
    /// <summary>数值表：全部来自 REQUIREMENTS.md。</summary>
    internal static class Rules
    {
        public const int PlayerX = 5000;
        public const int Z0 = 1500;
        public const int Depth = 400;

        public static int[] Frames(Move move, FighterKind attacker)
        {
            switch (move)
            {
                case Move.Jab1:
                case Move.Jab2: return new[] { 4, 3, 8 };
                case Move.Jab3: return new[] { 5, 3, 14 };
                case Move.Heavy: return new[] { 11, 4, 18 };
                case Move.Throw: return new[] { 5, 2, 16 };
                case Move.Charge: return new[] { 24, 20, 40 };
                case Move.EnemySwing:
                    if (attacker == FighterKind.Thug) return new[] { 18, 3, 24 };
                    if (attacker == FighterKind.Bruiser) return new[] { 26, 4, 30 };
                    return new[] { 22, 4, 26 };
                default: throw new ArgumentException("无招式 " + move);
            }
        }

        public static int Damage(Move move, FighterKind attacker)
        {
            switch (move)
            {
                case Move.Jab1:
                case Move.Jab2: return 6;
                case Move.Jab3: return 10;
                case Move.Heavy: return 16;
                case Move.Throw: return 14;
                case Move.Charge: return 18;
                case Move.EnemySwing: return attacker == FighterKind.Thug ? 6 : 12;
                default: throw new ArgumentException("无招式 " + move);
            }
        }

        public static int Reach(Move move, FighterKind attacker)
        {
            switch (move)
            {
                case Move.Jab1:
                case Move.Jab2: return 1200;
                case Move.Jab3: return 1300;
                case Move.Heavy: return 1500;
                case Move.Throw: return 800;
                case Move.Charge: return 700;
                case Move.EnemySwing:
                    if (attacker == FighterKind.Thug) return 1200;
                    if (attacker == FighterKind.Bruiser) return 1400;
                    return 1600;
                default: throw new ArgumentException("无招式 " + move);
            }
        }

        public static bool Knockdown(Move move)
        {
            return move == Move.Jab3 || move == Move.Throw || move == Move.Charge;
        }

        public static int Hitstun(Move move)
        {
            switch (move)
            {
                case Move.Jab1:
                case Move.Jab2: return 14;
                case Move.Heavy: return 20;
                case Move.EnemySwing: return 16;
                default: return 0;
            }
        }

        public static int MaxHp(FighterKind kind)
        {
            switch (kind)
            {
                case FighterKind.Player: return 100;
                case FighterKind.Thug: return 30;
                case FighterKind.Bruiser: return 50;
                default: return 140;
            }
        }

        public static int SpeedX(FighterKind kind)
        {
            switch (kind)
            {
                case FighterKind.Player: return 60;
                case FighterKind.Thug: return 35;
                case FighterKind.Bruiser: return 25;
                default: return 30;
            }
        }

        public static int SpeedZ(FighterKind kind)
        {
            switch (kind)
            {
                case FighterKind.Player: return 40;
                case FighterKind.Bruiser: return 20;
                default: return 25;
            }
        }

        public static bool IsAttacking(FighterState s)
        {
            return s == FighterState.Startup || s == FighterState.Active || s == FighterState.Recovery;
        }
    }

    internal struct Hit
    {
        public int At;          // 第几次 Step 调用时出现（从 1 开始）
        public HitEvent E;
        public override string ToString()
        {
            return "步" + At + " " + E.AttackerId + "->" + E.TargetId + " " + E.Move + " " + E.Damage;
        }
    }

    /// <summary>包装 Simulation，记录第几次 Step 出现了哪些命中。</summary>
    internal sealed class Run
    {
        public readonly Simulation Sim;
        public int N;
        public readonly List<Hit> Hits = new List<Hit>();

        public Run(Simulation sim) { Sim = sim; }

        public static Run Custom(int px, int pz, int facing, int hp, params EnemySpawn[] enemies)
        {
            return new Run(new Simulation(Scenario.Custom(px, pz, facing, hp, enemies)));
        }

        /// <summary>玩家在 (5000,1500) 朝右，生命 100。</summary>
        public static Run Duel(params EnemySpawn[] enemies)
        {
            return Custom(Rules.PlayerX, Rules.Z0, 1, 100, enemies);
        }

        /// <summary>相对 Duel 玩家位置放置的被动靶子。</summary>
        public static EnemySpawn Dummy(int dx, int dz = 0, int? hp = null, FighterKind kind = FighterKind.Thug)
        {
            return new EnemySpawn(kind, Rules.PlayerX + dx, Rules.Z0 + dz, true, hp);
        }

        /// <summary>远处的被动敌人，避免场景因清空而胜利。</summary>
        public static EnemySpawn Anchor()
        {
            return new EnemySpawn(FighterKind.Thug, 19500, 100, true);
        }

        public Run Step(Buttons held = Buttons.None)
        {
            int before = Sim.Hits.Count;
            Sim.Step(held);
            N++;
            for (int i = before; i < Sim.Hits.Count; i++) Hits.Add(new Hit { At = N, E = Sim.Hits[i] });
            return this;
        }

        /// <summary>空按到第 n 步结束。</summary>
        public Run Until(int n)
        {
            while (N < n) Step();
            return this;
        }

        /// <summary>第 at 步按下 b（之前各步空按）。</summary>
        public Run Press(int at, Buttons b)
        {
            Assert.Less(N, at, "测试脚本错误：步数已过");
            Until(at - 1);
            return Step(b);
        }

        public FighterView P { get { return Sim.Fighters[0]; } }

        public FighterView F(int id)
        {
            foreach (var f in Sim.Fighters)
                if (f.Id == id) return f;
            Assert.Fail("第 " + N + " 步找不到编号 " + id + " 的角色（死亡敌人应保留到本段结束）");
            return default(FighterView);
        }

        public int HitsOn(int target) { return Hits.Count(h => h.E.TargetId == target); }

        public string HitText() { return Hits.Count == 0 ? "(无命中)" : string.Join("; ", Hits.Select(h => h.ToString())); }

        public void ExpectState(int id, FighterState state, Move move, int stateStep, string context = "")
        {
            var f = F(id);
            string got = f.State + "/" + f.Move + "/" + f.StateStep;
            string want = state + "/" + move + "/" + stateStep;
            Assert.AreEqual(want, got, "第 " + N + " 步角色 " + id + " 状态 " + context);
        }

        /// <summary>第 n 步结束时玩家不在任何出招/闪避中。</summary>
        public void ExpectFree(string context)
        {
            Assert.That(P.State, Is.EqualTo(FighterState.Idle).Or.EqualTo(FighterState.Walk), "第 " + N + " 步应可行动 " + context);
            Assert.AreEqual(Move.None, P.Move, "第 " + N + " 步不应有招式 " + context);
        }
    }

    internal static class Snap
    {
        public static void Append(StringBuilder b, FighterView f)
        {
            b.Append(f.Id).Append(',').Append((int)f.Kind).Append(',').Append(f.X).Append(',').Append(f.Z).Append(',')
             .Append(f.Facing).Append(',').Append(f.Hp).Append('/').Append(f.MaxHp).Append(',').Append((int)f.State).Append(',')
             .Append((int)f.Move).Append(',').Append(f.StateStep).Append(',').Append(f.Invulnerable ? 1 : 0).Append(';');
        }

        public static string Fighters(Simulation s)
        {
            var b = new StringBuilder();
            foreach (var f in s.Fighters) Append(b, f);
            return b.ToString();
        }

        public static string Hits(Simulation s)
        {
            var b = new StringBuilder();
            foreach (var h in s.Hits)
                b.Append(h.Step).Append(':').Append(h.AttackerId).Append('>').Append(h.TargetId).Append(':')
                 .Append((int)h.Move).Append(':').Append(h.Damage).Append(';');
            return b.ToString();
        }

        public static string All(Simulation s)
        {
            return "step=" + s.StepCount + " phase=" + s.Phase + " district=" + s.District + " hits=" + s.Hits.Count + " | " + Fighters(s);
        }
    }
}
