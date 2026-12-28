using System;
using System.Collections.Generic;

namespace AlleyDock.Core
{
    public sealed partial class Simulation
    {
        private const int FirstChargeDelay = 10;
        private const int ChargeInterval = 420;
        /// <summary>头目等不到对齐机会时，最多这么多步后直接冲。</summary>
        private const int ChargePatience = 120;
        private const int OrbitDistance = 2600;
        private const int OrbitPeriod = 110;

        private readonly List<Fighter> _engagers = new List<Fighter>();

        private void ControlEnemies()
        {
            var player = Player;
            var committed = 0;
            Fighter charger = null;
            for (var i = 1; i < _fighters.Count; i++)
            {
                var enemy = _fighters[i];
                if (enemy.Alive && enemy.Committed) committed++;
                if (enemy.Alive && !enemy.Passive && enemy.SecondPhase && enemy.ChargeCooldown == 0) charger = enemy;
            }

            // 头目想冲撞时，先给它处理机会，并为它留一个出手名额。
            if (charger != null && charger.Free && TryCharge(charger, player, committed)) committed++;
            var limit = charger != null && !charger.Committed ? Rules.MaxAttackers - 1 : Rules.MaxAttackers;

            PickEngagers(player, limit - committed, charger);

            var engaged = 0;
            for (var i = 1; i < _fighters.Count; i++)
            {
                var enemy = _fighters[i];
                if (!enemy.Free) continue;
                if (enemy.Passive)
                {
                    enemy.SettleFree(false);
                    continue;
                }

                FaceTowards(enemy, player);
                if (enemy == charger)
                {
                    var side = enemy.X >= player.X ? 1 : -1;
                    WalkTowards(enemy, player.X + side * 2500, player.Z);
                }
                else if (_engagers.Contains(enemy))
                {
                    if (Engage(enemy, player, engaged, committed < limit)) committed++;
                    engaged++;
                }
                else Orbit(enemy, player);
            }
        }

        private bool TryCharge(Fighter boss, Fighter player, int committed)
        {
            if (committed >= Rules.MaxAttackers || !player.Alive) return false;
            var dx = Math.Abs(player.X - boss.X);
            var lined = !player.Invulnerable && Math.Abs(player.Z - boss.Z) <= 200 && dx >= 800 && dx <= 3800;
            if (!lined && boss.ChargeWait < ChargePatience) return false;

            FaceTowards(boss, player);
            boss.StartMove(Move.Charge);
            boss.ChargeCooldown = ChargeInterval;
            boss.ChargeWait = 0;
            boss.Cooldown = Math.Max(boss.Cooldown, 150);
            return true;
        }

        /// <summary>冷却完毕的敌人里挑最近的几个去贴身，其余在外圈游走。</summary>
        private void PickEngagers(Fighter player, int slots, Fighter charger)
        {
            _engagers.Clear();
            // 倒地或起身保护中的玩家打不着，这时不往上凑
            if (slots <= 0 || !player.Alive || player.State == FighterState.Down || player.Protection > 0) return;
            while (_engagers.Count < slots)
            {
                Fighter best = null;
                var bestDistance = int.MaxValue;
                for (var i = 1; i < _fighters.Count; i++)
                {
                    var enemy = _fighters[i];
                    if (!enemy.Free || enemy.Passive || enemy.Cooldown > 0 || enemy == charger ||
                        _engagers.Contains(enemy)) continue;
                    var distance = Math.Abs(enemy.X - player.X) + 2 * Math.Abs(enemy.Z - player.Z);
                    if (distance >= bestDistance) continue;
                    best = enemy;
                    bestDistance = distance;
                }
                if (best == null) return;
                _engagers.Add(best);
            }
        }

        private bool Engage(Fighter enemy, Fighter player, int order, bool slotOpen)
        {
            var spec = Rules.Kind(enemy.Kind);
            var dx = Math.Abs(player.X - enemy.X);
            var dz = Math.Abs(player.Z - enemy.Z);
            var side = enemy.X >= player.X ? 1 : -1;
            // 第二个贴身的敌人绕到第一个的对面，逼玩家换方向或闪开
            if (order > 0) side = _engagers[0].X >= player.X ? -1 : 1;
            var reach = spec.Swing.Range - 150;
            if (player.X + side * reach < 0 || player.X + side * reach > Rules.MaxX) side = -side;
            // 那个位置已经有同伴在出手，就站近一些，免得两个人叠在一起看不清
            if (Occupied(enemy, player.X + side * reach, player.Z)) reach -= 450;

            if (slotOpen && dx <= reach + 50 && dz <= 250)
            {
                enemy.StartMove(Move.EnemySwing);
                enemy.Cooldown = spec.Cooldown;
                return true;
            }

            // 绕后时先错开纵深，不从玩家身上穿过去
            var crossing = order > 0 && (enemy.X - player.X) * side < 0;
            var targetZ = crossing ? player.Z + (player.Z > 1500 ? -800 : 800) : player.Z;
            WalkTowards(enemy, player.X + side * reach, targetZ);
            return false;
        }

        private bool Occupied(Fighter self, int x, int z)
        {
            for (var i = 1; i < _fighters.Count; i++)
            {
                var other = _fighters[i];
                if (other != self && other.Committed && Math.Abs(other.X - x) < 350 && Math.Abs(other.Z - z) < 300) return true;
            }
            return false;
        }

        private void Orbit(Fighter enemy, Fighter player)
        {
            var side = enemy.Id % 2 == 1 ? 1 : -1;
            var targetX = player.X + side * (OrbitDistance + 250 * (enemy.Id % 3));
            if (targetX < 0 || targetX > Rules.MaxX) targetX = player.X - side * OrbitDistance;
            // 纵深目标定时换边，保证等待的敌人一直在走动
            var far = (StepCount + enemy.Id * 53) / OrbitPeriod % 2 == 0;
            WalkTowards(enemy, targetX, far ? 2500 : 500);
        }

        private static void WalkTowards(Fighter enemy, int x, int z)
        {
            var spec = Rules.Kind(enemy.Kind);
            var stepX = Rules.Clamp(Rules.Clamp(x, 0, Rules.MaxX) - enemy.X, -spec.SpeedX, spec.SpeedX);
            var stepZ = Rules.Clamp(Rules.Clamp(z, 0, Rules.MaxZ) - enemy.Z, -spec.SpeedZ, spec.SpeedZ);
            enemy.X += stepX;
            enemy.Z += stepZ;
            enemy.SettleFree(stepX != 0 || stepZ != 0);
        }

        private static void FaceTowards(Fighter enemy, Fighter player)
        {
            if (player.X != enemy.X) enemy.Facing = player.X > enemy.X ? 1 : -1;
        }
    }
}
