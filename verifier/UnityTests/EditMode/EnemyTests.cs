using System;
using System.Linq;
using AlleyDock.Core;
using NUnit.Framework;

namespace AlleyDock.Verifier
{
    /// <summary>
    /// 敌人对战。敌人何时出手是自由的：先空按跑一遍，找到敌人第一次打中玩家的步号，
    /// 再用同样的场景重跑（相同输入结果相同），在指定步按键。
    /// 玩家站在 X=0 的左墙边，闪避后退时位置不变，距离不会成为干扰因素。
    /// </summary>
    internal sealed class Probe
    {
        public FighterKind Kind;
        public int PlayerHp = 100;
        public int? EnemyHp;
        public int Start;   // 该次攻击起手第 1 步
        public int Hit;     // 第一次打中玩家的步

        public Run Fresh()
        {
            return Run.Custom(0, Rules.Z0, 1, PlayerHp, new EnemySpawn(Kind, 900, Rules.Z0, false, EnemyHp));
        }

        public static Probe Find(FighterKind kind, int playerHp = 100, int? enemyHp = null)
        {
            var p = new Probe { Kind = kind, PlayerHp = playerHp, EnemyHp = enemyHp };
            var r = p.Fresh();
            for (int i = 0; i < 1800; i++)
            {
                r.Step();
                var e = r.F(1);
                if (e.State == FighterState.Startup && e.StateStep == 1) p.Start = r.N;
                if (r.Hits.Count > 0)
                {
                    Assert.AreEqual(0, r.Hits[0].E.TargetId);
                    p.Hit = r.N;
                    if (!(e.State == FighterState.Active && e.StateStep == 1))
                        Assert.Inconclusive(kind + " 第一次命中不在命中段第 1 步（" + e.State + "/" + e.StateStep + "），无法按固定步号检验");
                    return p;
                }
            }
            Assert.Fail(kind + " 在 1800 步内没有打中站着不动的玩家（R6.1 敌人应靠近、对齐纵深并出手）");
            return null;
        }
    }

    public class EnemyTests
    {
        [TestCase(2, 0, TestName = "DodgeStep2_IsHit")]
        [TestCase(3, -1, TestName = "DodgeStep3_AvoidsWholeSwing")]
        [TestCase(10, -1, TestName = "DodgeStep10_AvoidsWholeSwing")]
        [TestCase(11, 2, TestName = "DodgeSteps11And12_Avoid_Step13_IsHit")]
        [TestCase(12, 1, TestName = "DodgeStep12_Avoids_Step13_IsHit")]
        [TestCase(13, 0, TestName = "DodgeStep13_IsHit")]
        public void Dodge_InvulnerabilityBoundary(int stepAtFirstActive, int expectedOffset)
        {
            var p = Probe.Find(FighterKind.Thug);
            var r = p.Fresh();
            r.Press(p.Hit - stepAtFirstActive + 1, Buttons.Dodge).Until(p.Hit);
            if (expectedOffset != 0)
            {
                Assert.AreEqual(FighterState.Dodge, r.P.State, "敌人命中段第 1 步时应仍在闪避");
                Assert.AreEqual(stepAtFirstActive, r.P.StateStep);
            }
            r.Until(p.Hit + 4);
            if (expectedOffset < 0) Assert.AreEqual(0, r.Hits.Count, r.HitText());
            else
            {
                Assert.AreEqual(1, r.Hits.Count, r.HitText());
                Assert.AreEqual(p.Hit + expectedOffset, r.Hits[0].At, r.HitText());
                Assert.AreEqual(94, r.P.Hp);
            }
        }

        [Test]
        public void PlayerHitstun_16Steps_NoActionNoMove()
        {
            var p = Probe.Find(FighterKind.Thug);
            var r = p.Fresh();
            r.Until(p.Hit);
            for (int k = 1; k <= 16; k++)
            {
                Assert.AreEqual(FighterState.Hitstun, r.P.State, "硬直第 " + k + " 步");
                Assert.AreEqual(k, r.P.StateStep);
                Assert.AreEqual(0, r.P.X, "硬直期间不能移动");
                if (k < 16)
                {
                    Buttons spam = Buttons.Right | (k % 2 == 0 ? Buttons.Punch | Buttons.Kick | Buttons.Dodge | Buttons.Grab : Buttons.None);
                    r.Step(spam);
                }
            }
            r.Step();
            Assert.AreNotEqual(FighterState.Hitstun, r.P.State, "玩家硬直应恰好 16 步");
        }

        [Test]
        public void PlayerHitstun_KeyWorksOnFirstFreeStep()
        {
            var p = Probe.Find(FighterKind.Thug);
            var r = p.Fresh();
            r.Press(p.Hit + 16, Buttons.Punch);
            r.ExpectState(0, FighterState.Startup, Move.Jab1, 1);
            var early = p.Fresh();
            early.Press(p.Hit + 15, Buttons.Punch);
            Assert.AreEqual(FighterState.Hitstun, early.P.State);
            early.Step();
            Assert.AreNotEqual(FighterState.Startup, early.P.State, "硬直中按下的键不应缓存");
        }

        [Test]
        public void EnemyHit_InterruptsPlayerMove()
        {
            var p = Probe.Find(FighterKind.Thug);
            var r = p.Fresh();
            r.Press(p.Hit - 3, Buttons.Kick).Until(p.Hit);
            Assert.AreEqual(FighterState.Hitstun, r.P.State);
            r.Until(p.Hit + 30);
            Assert.AreEqual(0, r.Hits.Count(h => h.E.AttackerId == 0), "被打断的重踢不应命中：" + r.HitText());
        }

        [Test]
        public void PlayerHit_InterruptsEnemyAttack()
        {
            var p = Probe.Find(FighterKind.Thug);
            var r = p.Fresh();
            r.Press(p.Start + 4, Buttons.Punch).Until(p.Start + 8);
            Assert.AreEqual(1, r.Hits.Count, r.HitText());
            Assert.AreEqual(FighterState.Hitstun, r.F(1).State);
            r.Until(p.Hit + 5);
            Assert.AreEqual(100, r.P.Hp, "起手被打断的攻击不应命中：" + r.HitText());
        }

        [Test]
        public void Trade_BothSidesHitInSameStep()
        {
            var p = Probe.Find(FighterKind.Thug);
            var r = p.Fresh();
            r.Press(p.Hit - 4, Buttons.Punch).Until(p.Hit);
            Assert.AreEqual(2, r.Hits.Count, "同一步应互相打中：" + r.HitText());
            Assert.IsTrue(r.Hits.All(h => h.At == p.Hit), r.HitText());
            CollectionAssert.AreEquivalent(new[] { 0, 1 }, r.Hits.Select(h => h.E.AttackerId).ToArray());
            Assert.AreEqual(94, r.P.Hp);
            Assert.AreEqual(24, r.F(1).Hp);
            Assert.AreEqual(FighterState.Hitstun, r.P.State);
            Assert.AreEqual(FighterState.Hitstun, r.F(1).State);
        }

        [Test]
        public void Trade_LethalBothWays()
        {
            var p = Probe.Find(FighterKind.Thug, 6, 6);
            var r = p.Fresh();
            r.Press(p.Hit - 4, Buttons.Punch).Until(p.Hit);
            Assert.AreEqual(2, r.Hits.Count, r.HitText());
            Assert.AreEqual(FighterState.Dead, r.P.State);
            Assert.AreEqual(FighterState.Dead, r.F(1).State);
            Assert.AreNotEqual(Phase.Playing, r.Sim.Phase);
        }

        [TestCase(FighterKind.Thug)]
        [TestCase(FighterKind.Bruiser)]
        [TestCase(FighterKind.Boss)]
        public void EnemyAttack_FramesDamageAndStunMatchTable(FighterKind kind)
        {
            var p = Probe.Find(kind);
            var r = p.Fresh();
            var f = Rules.Frames(Move.EnemySwing, kind);
            var states = new[] { FighterState.Startup, FighterState.Active, FighterState.Recovery };
            r.Until(p.Start - 1);
            for (int s = 0; s < 3; s++)
                for (int i = 1; i <= f[s]; i++)
                {
                    r.Step();
                    r.ExpectState(1, states[s], Move.EnemySwing, i, kind + " 攻击时序");
                }
            r.Step();
            Assert.IsFalse(Rules.IsAttacking(r.F(1).State) && r.F(1).StateStep > 1, "收招应恰好 " + f[2] + " 步");
            Assert.AreEqual(1, r.Hits.Count, "一次出招只结算一次：" + r.HitText());
            Assert.AreEqual(p.Start + f[0], r.Hits[0].At);
            Assert.AreEqual(1, r.Hits[0].E.AttackerId);
            Assert.AreEqual(Move.EnemySwing, r.Hits[0].E.Move);
            Assert.AreEqual(Rules.Damage(Move.EnemySwing, kind), r.Hits[0].E.Damage);
            Assert.AreEqual(100 - Rules.Damage(Move.EnemySwing, kind), r.P.Hp);
        }

        [TestCase(FighterKind.Thug)]
        [TestCase(FighterKind.Bruiser)]
        [TestCase(FighterKind.Boss)]
        public void EnemyAttack_ReachMatchesTable(FighterKind kind)
        {
            // 敌人在哪里出手是自由的：出手后让玩家沿 X 走到距离上限内（应命中），再多走一步到上限外（应打空）。
            Func<Run> fresh = () => Run.Custom(Rules.PlayerX, Rules.Z0, 1, 100, new EnemySpawn(kind, 5900, Rules.Z0));
            var r = fresh();
            while (r.N < 1800 && r.F(1).State != FighterState.Startup) r.Step();
            Assert.AreEqual(FighterState.Startup, r.F(1).State, kind + " 1800 步内未出手");
            int start = r.N, facing = r.F(1).Facing;
            int room = Rules.Reach(Move.EnemySwing, kind) - (r.P.X - r.F(1).X) * facing;
            int inside = (int)Math.Floor(room / 60.0); // 还能走远几步而仍在距离内；负数表示要走近
            var f = Rules.Frames(Move.EnemySwing, kind);
            if (Math.Max(Math.Abs(inside), Math.Abs(inside + 1)) > f[0] - 1)
                Assert.Inconclusive(kind + " 出手时离距离上限太远（差 " + room + "），起手期间走不到边界");

            for (int extra = 0; extra <= 1; extra++)
            {
                var t = fresh();
                t.Until(start);
                int n = inside + extra;
                var key = (n > 0) == (facing > 0) ? Buttons.Right : Buttons.Left;
                for (int i = 0; i < Math.Abs(n); i++) t.Step(key);
                int distance = (t.P.X - t.F(1).X) * facing;
                t.Until(start + f[0] + f[1]);
                Assert.AreEqual(extra == 0 ? 1 : 0, t.Hits.Count,
                    kind + " 距离 " + distance + "（上限 " + Rules.Reach(Move.EnemySwing, kind) + "）：" + t.HitText());
            }
        }

        [TestCase(FighterKind.Thug, 1)]
        [TestCase(FighterKind.Thug, -1)]
        [TestCase(FighterKind.Bruiser, 1)]
        [TestCase(FighterKind.Bruiser, -1)]
        [TestCase(FighterKind.Boss, 1)]
        [TestCase(FighterKind.Boss, -1)]
        public void Enemy_ApproachesAlignsAndAttacksTowardPlayer_AtTableSpeed(FighterKind kind, int side)
        {
            var r = Run.Custom(10000, 500, 1, 10000, new EnemySpawn(kind, 10000 + side * 7000, 2600, false));
            int maxX = 0, maxZ = 0;
            var prev = r.F(1);
            for (int i = 0; i < 1800; i++)
            {
                r.Step();
                var e = r.F(1);
                if (e.State == FighterState.Walk || e.State == FighterState.Idle)
                {
                    int dx = Math.Abs(e.X - prev.X), dz = Math.Abs(e.Z - prev.Z);
                    Assert.LessOrEqual(dx, Rules.SpeedX(kind), "第 " + r.N + " 步 X 行走超速");
                    Assert.LessOrEqual(dz, Rules.SpeedZ(kind), "第 " + r.N + " 步 Z 行走超速");
                    maxX = Math.Max(maxX, dx);
                    maxZ = Math.Max(maxZ, dz);
                }
                prev = e;
                if (e.State == FighterState.Startup)
                {
                    // 分轴走或走直线都可以（R6.1），走直线时较短的那一轴达不到上限
                    Assert.IsTrue(maxX == Rules.SpeedX(kind) || maxZ == Rules.SpeedZ(kind),
                        "靠近时应至少有一轴达到表中行走速度，实际最大 X " + maxX + "、Z " + maxZ);
                    Assert.LessOrEqual(Math.Abs(e.Z - r.P.Z), Rules.Depth, "应对齐纵深后再出手");
                    if (e.X != r.P.X) Assert.AreEqual(Math.Sign(r.P.X - e.X), e.Facing, "出手方向应朝向玩家");
                    return;
                }
            }
            Assert.Fail(kind + " 1800 步内未出手");
        }
    }
}
