using System;

namespace AlleyDock.Core
{
    public sealed partial class Simulation
    {
        private const int OrbitDistance = 2600;
        private const int OrbitPeriod = 110;

        private void ControlEnemies(double steps)
        {
            var player = Player;
            for (var i = 1; i < _fighters.Count; i++)
            {
                var enemy = _fighters[i];
                if (!enemy.Free) continue;
                if (enemy.Passive)
                {
                    enemy.SettleFree(false, steps);
                    continue;
                }

                FaceTowards(enemy, player);
                if (enemy.Cooldown <= 0 && player.Alive) Engage(enemy, player, steps);
                else Orbit(enemy, player, steps);
            }
        }

        private void Engage(Fighter enemy, Fighter player, double steps)
        {
            var spec = Rules.Kind(enemy.Kind);
            var dx = Math.Abs(player.X - enemy.X);
            var dz = Math.Abs(player.Z - enemy.Z);
            var side = enemy.X >= player.X ? 1 : -1;
            var reach = spec.Swing.Range - 150;
            if (player.X + side * reach < 0 || player.X + side * reach > Rules.MaxX) side = -side;

            if (dx <= reach + 50 && dz <= 250)
            {
                enemy.StartMove(Move.EnemySwing);
                enemy.Cooldown = spec.Cooldown;
                return;
            }
            WalkTowards(enemy, player.X + side * reach, player.Z, steps);
        }

        private void Orbit(Fighter enemy, Fighter player, double steps)
        {
            var side = enemy.Id % 2 == 1 ? 1 : -1;
            var targetX = player.X + side * (OrbitDistance + 250 * (enemy.Id % 3));
            if (targetX < 0 || targetX > Rules.MaxX) targetX = player.X - side * OrbitDistance;
            // 纵深目标定时换边，保证等待的敌人一直在走动
            var far = (StepCount + enemy.Id * 53) / OrbitPeriod % 2 == 0;
            WalkTowards(enemy, targetX, far ? 2500 : 500, steps);
        }

        private static void WalkTowards(Fighter enemy, int x, int z, double steps)
        {
            var spec = Rules.Kind(enemy.Kind);
            var maxX = Scaled(spec.SpeedX, steps);
            var maxZ = Scaled(spec.SpeedZ, steps);
            var stepX = Rules.Clamp(Rules.Clamp(x, 0, Rules.MaxX) - enemy.X, -maxX, maxX);
            var stepZ = Rules.Clamp(Rules.Clamp(z, 0, Rules.MaxZ) - enemy.Z, -maxZ, maxZ);
            enemy.X += stepX;
            enemy.Z += stepZ;
            enemy.SettleFree(stepX != 0 || stepZ != 0, steps);
        }

        private static void FaceTowards(Fighter enemy, Fighter player)
        {
            if (player.X != enemy.X) enemy.Facing = player.X > enemy.X ? 1 : -1;
        }
    }
}
