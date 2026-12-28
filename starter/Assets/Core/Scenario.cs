using System;
using System.Collections.Generic;

namespace AlleyDock.Core
{
    public sealed class EnemySpawn
    {
        public FighterKind Kind { get; }
        public int X { get; }
        public int Z { get; }
        public bool Passive { get; }
        public int? Hp { get; }

        public EnemySpawn(FighterKind kind, int x, int z, bool passive = false, int? hp = null)
        {
            if (kind == FighterKind.Player) throw new ArgumentException("敌人种类不能是 Player", nameof(kind));
            Kind = kind;
            X = x;
            Z = z;
            Passive = passive;
            Hp = hp;
        }
    }

    public sealed class Scenario
    {
        internal int PlayerX { get; }
        internal int PlayerZ { get; }
        internal int PlayerFacing { get; }
        internal int PlayerHp { get; }
        internal IReadOnlyList<EnemySpawn[]> Districts { get; }

        private Scenario(int playerX, int playerZ, int playerFacing, int playerHp, params EnemySpawn[][] districts)
        {
            PlayerX = Rules.Clamp(playerX, 0, Rules.MaxX);
            PlayerZ = Rules.Clamp(playerZ, 0, Rules.MaxZ);
            PlayerFacing = playerFacing < 0 ? -1 : 1;
            PlayerHp = playerHp;
            Districts = districts;
        }

        /// <summary>正式流程：三段街区。</summary>
        public static Scenario Campaign() => new Scenario(
            Rules.EntryX, Rules.EntryZ, 1, Rules.PlayerMaxHp,
            new[]
            {
                new EnemySpawn(FighterKind.Thug, 7000, 700),
                new EnemySpawn(FighterKind.Thug, 7600, 2300),
                new EnemySpawn(FighterKind.Thug, 12000, 1400),
            },
            new[]
            {
                new EnemySpawn(FighterKind.Thug, 7000, 2400),
                new EnemySpawn(FighterKind.Bruiser, 7800, 1000),
                new EnemySpawn(FighterKind.Thug, 11000, 600),
                new EnemySpawn(FighterKind.Bruiser, 11800, 1900),
            },
            new[]
            {
                new EnemySpawn(FighterKind.Thug, 8000, 500),
                new EnemySpawn(FighterKind.Thug, 8600, 2500),
                new EnemySpawn(FighterKind.Boss, 11000, 1500),
            });

        /// <summary>单段场景，清空即胜利。</summary>
        public static Scenario Custom(int playerX, int playerZ, int playerFacing, int playerHp, params EnemySpawn[] enemies) =>
            new Scenario(playerX, playerZ, playerFacing, playerHp,
                enemies == null ? new EnemySpawn[0] : (EnemySpawn[])enemies.Clone());
    }
}
