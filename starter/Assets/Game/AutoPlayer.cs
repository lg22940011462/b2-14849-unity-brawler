using System;
using System.Collections.Generic;
using AlleyDock.Core;

namespace AlleyDock.Game
{
    /// <summary>演示用的自动玩家：只读快照，只通过按键操作。每个画面帧问一次。</summary>
    public sealed class AutoPlayer
    {
        private const Buttons Actions = Buttons.Punch | Buttons.Kick | Buttons.Dodge | Buttons.Grab;

        private Buttons _previous;

        public Buttons Next(Simulation simulation) => Next(simulation.Phase, simulation.Fighters);

        public Buttons Next(Phase phase, IReadOnlyList<FighterView> fighters)
        {
            var wanted = phase == Phase.Playing ? Decide(fighters) : Buttons.None;
            // 动作键只在按下的那一步生效，所以上一步按过的键这一步先松开。
            var held = wanted & ~(_previous & Actions);
            _previous = held;
            return held;
        }

        private static Buttons Decide(IReadOnlyList<FighterView> fighters)
        {
            var me = fighters[0];

            var target = default(FighterView);
            var best = int.MaxValue;
            var anyAlive = false;
            for (var i = 1; i < fighters.Count; i++)
            {
                var enemy = fighters[i];
                if (enemy.State == FighterState.Dead) continue;
                anyAlive = true;
                var score = Math.Abs(enemy.X - me.X) + 2 * Math.Abs(enemy.Z - me.Z);
                if (enemy.Invulnerable) score += 20000;
                if (enemy.Kind == FighterKind.Boss) score += 2500;
                if (score >= best) continue;
                best = score;
                target = enemy;
            }
            if (!anyAlive) return Buttons.Right;

            var free = me.State == FighterState.Idle || me.State == FighterState.Walk;

            // 冲撞：往纵深躲开
            for (var i = 1; i < fighters.Count; i++)
            {
                var enemy = fighters[i];
                if (enemy.Move != Move.Charge || enemy.State == FighterState.Recovery) continue;
                if (Math.Abs(enemy.Z - me.Z) > 600) continue;
                var away = me.Z > enemy.Z ? Buttons.Up : Buttons.Down;
                if (me.Z > 2500) away = Buttons.Down;
                if (me.Z < 500) away = Buttons.Up;
                return away;
            }

            var dx = target.X - me.X;
            var dz = target.Z - me.Z;
            var toward = dx >= 0 ? Buttons.Right : Buttons.Left;

            if (!free)
            {
                var chain = me.State == FighterState.Recovery && me.StateStep <= 5;
                if (chain && me.Move == Move.Jab1) return Buttons.Punch;
                if (chain && me.Move == Move.Jab2) return Buttons.Kick;
                return Buttons.None;
            }

            // 别人的拳头快到了，又来不及打断，就闪开
            for (var i = 1; i < fighters.Count; i++)
            {
                var enemy = fighters[i];
                if (enemy.State != FighterState.Startup || enemy.Move != Move.EnemySwing) continue;
                var startup = enemy.Kind == FighterKind.Thug ? 18 : enemy.Kind == FighterKind.Bruiser ? 26 : 22;
                var remaining = startup - enemy.StateStep;
                var ahead = (me.X - enemy.X) * enemy.Facing;
                if (remaining < 2 || remaining > 7 || ahead < 0 || ahead > 1700 || Math.Abs(me.Z - enemy.Z) > 450) continue;
                return Buttons.Dodge | (me.X >= 10000 ? Buttons.Left : Buttons.Right);
            }

            var held = Buttons.None;
            if (Math.Abs(dz) > 220) held |= dz > 0 ? Buttons.Up : Buttons.Down;

            if (target.Invulnerable)
            {
                if (Math.Abs(dx) > 1600) held |= toward;
                return held;
            }

            var facing = dx == 0 || (dx > 0) == (me.Facing > 0);
            if (Math.Abs(dx) <= 1150 && Math.Abs(dz) <= 350)
            {
                if (target.Kind == FighterKind.Bruiser && target.State == FighterState.Startup && Math.Abs(dx) <= 750)
                    return toward | Buttons.Grab;
                return toward | Buttons.Punch;
            }

            if (Math.Abs(dx) > 1000) held |= toward;
            else if (!facing) held |= toward;
            return held;
        }
    }
}
