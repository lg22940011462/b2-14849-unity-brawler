using System.Collections.Generic;
using AlleyDock.Core;
using NUnit.Framework;

namespace AlleyDock.Verifier
{
    /// <summary>按键（R2）与招式时序（第 3 节）。</summary>
    public class InputAndMoveTests
    {
        /// <summary>从 press 步起逐步核对 起手/命中/收招，返回可再次行动的步号（未执行该步）。</summary>
        internal static int Timeline(Run r, int press, Move move, Buttons pressed, int from = 1, int to = 999)
        {
            var f = Rules.Frames(move, FighterKind.Player);
            var states = new[] { FighterState.Startup, FighterState.Active, FighterState.Recovery };
            int step = press;
            for (int s = 0; s < 3; s++)
                for (int i = 1; i <= f[s]; i++, step++)
                {
                    if (step < press + from - 1 || step > press + to - 1) continue;
                    if (r.N < step) r.Step(step == press ? pressed : Buttons.None);
                    r.ExpectState(0, states[s], move, i, move + " 时序");
                }
            return step;
        }

        [TestCase(Move.Jab1, Buttons.Punch)]
        [TestCase(Move.Heavy, Buttons.Kick)]
        [TestCase(Move.Throw, Buttons.Grab)]
        public void Move_FramesMatchTable(Move move, Buttons button)
        {
            var r = Run.Duel(Run.Dummy(600));
            r.Until(9);
            int free = Timeline(r, 10, move, button);
            r.Step();
            Assert.AreEqual(free, r.N);
            r.ExpectFree(move + " 收招结束后");
            var startup = Rules.Frames(move, FighterKind.Player)[0];
            Assert.AreEqual(1, r.Hits.Count, r.HitText());
            var h = r.Hits[0];
            Assert.AreEqual(10 + startup, h.At, "应在第一个命中步结算");
            Assert.AreEqual(0, h.E.AttackerId);
            Assert.AreEqual(1, h.E.TargetId);
            Assert.AreEqual(move, h.E.Move);
            Assert.AreEqual(Rules.Damage(move, FighterKind.Player), h.E.Damage);
            Assert.AreEqual(30 - Rules.Damage(move, FighterKind.Player), r.F(1).Hp);
        }

        [Test]
        public void ComboChain_Jab2AndJab3FramesAndDamageMatchTable()
        {
            var r = Run.Duel(Run.Dummy(600));
            r.Press(1, Buttons.Punch).Until(7).Step(Buttons.Punch);
            r.ExpectState(0, FighterState.Startup, Move.Jab2, 1);
            Timeline(r, 8, Move.Jab2, Buttons.Punch, 2, 7);
            r.Step(Buttons.Punch);
            r.ExpectState(0, FighterState.Startup, Move.Jab3, 1);
            int free = Timeline(r, 15, Move.Jab3, Buttons.Punch, 2);
            r.Step();
            Assert.AreEqual(free, r.N);
            r.ExpectFree("Jab3 收招后");
            Assert.AreEqual(3, r.Hits.Count, r.HitText());
            Assert.AreEqual("步5 0->1 Jab1 6; 步12 0->1 Jab2 6; 步20 0->1 Jab3 10", r.HitText());
            Assert.AreEqual(8, r.F(1).Hp);
        }

        [Test]
        public void Move_ActsAgainExactlyAtStep15AfterJab1()
        {
            var early = Run.Duel(Run.Dummy(5000));
            early.Press(1, Buttons.Punch).Press(15, Buttons.Punch);
            early.ExpectState(0, FighterState.Recovery, Move.Jab1, 8, "第 N+14 步按键无效");
            early.Step();
            early.ExpectFree("无预输入");

            var onTime = Run.Duel(Run.Dummy(5000));
            onTime.Press(1, Buttons.Punch).Press(16, Buttons.Punch);
            onTime.ExpectState(0, FighterState.Startup, Move.Jab1, 1, "第 N+15 步按键有效");
        }

        [Test]
        public void HitEvent_StepIsConsistentAndOrdered()
        {
            var r = Run.Duel(Run.Dummy(600));
            r.Press(3, Buttons.Punch).Press(10, Buttons.Punch).Press(17, Buttons.Punch).Until(60);
            Assert.AreEqual(3, r.Hits.Count, r.HitText());
            int offset = r.Hits[0].At - r.Hits[0].E.Step;
            Assert.That(offset, Is.InRange(0, 1), "HitEvent.Step 应为发生命中的那一步");
            foreach (var h in r.Hits) Assert.AreEqual(offset, h.At - h.E.Step, "HitEvent.Step 与实际步数不一致：" + r.HitText());
        }

        // ---------- 按键边沿与预输入 ----------

        [TestCase(Buttons.Punch)]
        [TestCase(Buttons.Kick)]
        [TestCase(Buttons.Dodge)]
        [TestCase(Buttons.Grab)]
        public void ActionKey_HeldDown_TriggersOnlyOnce(Buttons b)
        {
            var r = Run.Duel(Run.Anchor());
            int starts = 0;
            for (int i = 0; i < 150; i++)
            {
                r.Step(b);
                var p = r.P;
                if ((p.State == FighterState.Startup || p.State == FighterState.Dodge) && p.StateStep == 1) starts++;
            }
            Assert.AreEqual(1, starts, "按住不放应只触发一次");
            r.Step(Buttons.None).Step(b);
            Assert.That(r.P.State, Is.EqualTo(FighterState.Startup).Or.EqualTo(FighterState.Dodge), "松开后再按应再次触发");
            Assert.AreEqual(1, r.P.StateStep);
        }

        [TestCase(2, Buttons.Kick, TestName = "NoBuffer_KickPressedInStartup")]
        [TestCase(5, Buttons.Kick, TestName = "NoBuffer_KickPressedInActive")]
        [TestCase(14, Buttons.Punch, TestName = "NoBuffer_PunchPressedInLateRecovery")]
        [TestCase(10, Buttons.Dodge, TestName = "NoBuffer_DodgePressedInRecovery")]
        [TestCase(10, Buttons.Grab, TestName = "NoBuffer_GrabPressedInRecovery")]
        public void NoBuffer(int at, Buttons b)
        {
            var r = Run.Duel(Run.Dummy(600));
            r.Press(1, Buttons.Punch).Until(at - 1);
            while (r.N < 40)
            {
                r.Step(b); // 一直按住，越过可行动步
                if (r.N >= 16) r.ExpectFree("第 " + at + " 步按下的键不应被缓存");
            }
            Assert.AreEqual(1, r.Hits.Count, r.HitText());
        }

        [Test]
        public void NoBuffer_PressDuringDodge_Ignored()
        {
            var r = Run.Duel(Run.Anchor());
            r.Press(1, Buttons.Dodge).Press(10, Buttons.Punch).Until(24);
            while (r.N < 30)
            {
                r.Step();
                r.ExpectFree("闪避中按下的轻拳不应被缓存");
            }
        }

        [TestCase(Buttons.Punch | Buttons.Kick | Buttons.Dodge | Buttons.Grab, FighterState.Dodge, Move.None)]
        [TestCase(Buttons.Punch | Buttons.Dodge, FighterState.Dodge, Move.None)]
        [TestCase(Buttons.Kick | Buttons.Dodge, FighterState.Dodge, Move.None)]
        [TestCase(Buttons.Punch | Buttons.Kick | Buttons.Grab, FighterState.Startup, Move.Throw)]
        [TestCase(Buttons.Punch | Buttons.Grab, FighterState.Startup, Move.Throw)]
        [TestCase(Buttons.Punch | Buttons.Kick, FighterState.Startup, Move.Heavy)]
        public void Priority_DodgeGrabKickPunch(Buttons held, FighterState state, Move move)
        {
            var r = Run.Duel(Run.Anchor());
            r.Step(held);
            Assert.AreEqual(state, r.P.State);
            if (state == FighterState.Startup) Assert.AreEqual(move, r.P.Move);
        }

        // ---------- 行走 ----------

        [TestCase(Buttons.Right, 60, 0, 1)]
        [TestCase(Buttons.Left, -60, 0, -1)]
        [TestCase(Buttons.Up, 0, 40, 1)]
        [TestCase(Buttons.Down, 0, -40, 1)]
        [TestCase(Buttons.Right | Buttons.Up, 60, 40, 1)]
        [TestCase(Buttons.Left | Buttons.Down, -60, -40, -1)]
        [TestCase(Buttons.Left | Buttons.Right | Buttons.Up, 0, 40, 1)]
        [TestCase(Buttons.Up | Buttons.Down | Buttons.Left, -60, 0, -1)]
        public void Walk_SpeedFacingAndOpposites(Buttons held, int dx, int dz, int facing)
        {
            var r = Run.Duel(Run.Anchor());
            for (int i = 1; i <= 20; i++)
            {
                r.Step(held);
                Assert.AreEqual(Rules.PlayerX + dx * i, r.P.X, "X 第 " + i + " 步");
                Assert.AreEqual(Rules.Z0 + dz * i, r.P.Z, "Z 第 " + i + " 步");
                Assert.AreEqual(facing, r.P.Facing);
                Assert.AreEqual(FighterState.Walk, r.P.State);
                Assert.AreEqual(i, r.P.StateStep);
            }
            r.Step();
            Assert.AreEqual(FighterState.Idle, r.P.State);
        }

        [TestCase(Buttons.Left | Buttons.Right)]
        [TestCase(Buttons.Up | Buttons.Down)]
        [TestCase(Buttons.Left | Buttons.Right | Buttons.Up | Buttons.Down)]
        public void Walk_OppositeKeysCountAsNothing(Buttons held)
        {
            var r = Run.Custom(Rules.PlayerX, Rules.Z0, -1, 100, Run.Anchor());
            for (int i = 0; i < 10; i++) r.Step(held);
            Assert.AreEqual(Rules.PlayerX, r.P.X);
            Assert.AreEqual(Rules.Z0, r.P.Z);
            Assert.AreEqual(-1, r.P.Facing);
            Assert.AreEqual(FighterState.Idle, r.P.State);
        }

        [TestCase(Buttons.Punch)]
        [TestCase(Buttons.Kick)]
        [TestCase(Buttons.Grab)]
        public void Walk_NoMoveOrTurnWhileAttacking(Buttons attack)
        {
            var r = Run.Duel(Run.Anchor());
            r.Step(attack);
            while (Rules.IsAttacking(r.P.State))
            {
                Assert.AreEqual(Rules.PlayerX, r.P.X);
                Assert.AreEqual(Rules.Z0, r.P.Z);
                Assert.AreEqual(1, r.P.Facing);
                r.Step(Buttons.Left | Buttons.Up);
                Assert.Less(r.N, 100);
            }
        }

        [Test]
        public void Walk_FromWalkingCanAttack()
        {
            var r = Run.Duel(Run.Anchor());
            r.Step(Buttons.Right).Step(Buttons.Right).Step(Buttons.Right | Buttons.Punch);
            r.ExpectState(0, FighterState.Startup, Move.Jab1, 1);
        }

        [Test]
        public void Bounds_PlayerStaysInsideArena()
        {
            var r = Run.Custom(100, 60, 1, 100, new EnemySpawn(FighterKind.Thug, 10000, 1500, true));
            for (int i = 0; i < 10; i++) r.Step(Buttons.Left | Buttons.Down);
            Assert.AreEqual(0, r.P.X);
            Assert.AreEqual(0, r.P.Z);
            for (int i = 0; i < 400; i++) r.Step(Buttons.Right | Buttons.Up);
            Assert.AreEqual(20000, r.P.X);
            Assert.AreEqual(3000, r.P.Z);
            r.Step().Step(Buttons.Dodge | Buttons.Right);
            for (int i = 0; i < 30; i++)
            {
                r.Step();
                Assert.AreEqual(20000, r.P.X, "闪避不能越界");
            }
        }

        // ---------- 闪避 ----------

        [TestCase(Buttons.Right, 1, 1)]
        [TestCase(Buttons.Left, 1, -1)]
        [TestCase(Buttons.None, 1, -1)]
        [TestCase(Buttons.None, -1, 1)]
        [TestCase(Buttons.Left | Buttons.Right, 1, -1)]
        public void Dodge_24Steps_90PerStep_InvulnerableSteps3To12(Buttons dir, int facing, int moveSign)
        {
            var r = Run.Custom(Rules.PlayerX, Rules.Z0, facing, 100, Run.Anchor());
            r.Step(Buttons.Dodge | dir);
            for (int k = 1; k <= 24; k++)
            {
                Assert.AreEqual(FighterState.Dodge, r.P.State, "闪避第 " + k + " 步");
                Assert.AreEqual(k, r.P.StateStep);
                Assert.AreEqual(Rules.PlayerX + moveSign * 90 * k, r.P.X, "闪避第 " + k + " 步位移");
                Assert.AreEqual(Rules.Z0, r.P.Z);
                Assert.AreEqual(k >= 3 && k <= 12, r.P.Invulnerable, "闪避第 " + k + " 步无敌标志");
                if (k < 24) r.Step(); // 起始后松开按键，位移应照常
            }
            r.Step();
            r.ExpectFree("闪避结束");
            Assert.AreEqual(Rules.PlayerX + moveSign * 90 * 24, r.P.X);
        }

        [Test]
        public void Dodge_DirectionFixedAtStart()
        {
            var r = Run.Duel(Run.Anchor());
            r.Step(Buttons.Dodge | Buttons.Right);
            for (int k = 2; k <= 24; k++) r.Step(Buttons.Left | Buttons.Up);
            Assert.AreEqual(Rules.PlayerX + 90 * 24, r.P.X);
            Assert.AreEqual(Rules.Z0, r.P.Z);
        }

        [Test]
        public void Dodge_NextActionExactlyAfterStep24()
        {
            var early = Run.Duel(Run.Anchor());
            early.Press(1, Buttons.Dodge).Press(24, Buttons.Punch);
            Assert.AreEqual(FighterState.Dodge, early.P.State);
            Assert.AreEqual(24, early.P.StateStep);
            var onTime = Run.Duel(Run.Anchor());
            onTime.Press(1, Buttons.Dodge).Press(25, Buttons.Punch);
            onTime.ExpectState(0, FighterState.Startup, Move.Jab1, 1);
        }
    }
}
