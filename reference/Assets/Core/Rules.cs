namespace AlleyDock.Core
{
    internal readonly struct MoveSpec
    {
        public readonly int Startup, Active, Recovery, Damage, Range, Stun;
        public readonly bool Knockdown;

        public MoveSpec(int startup, int active, int recovery, int damage, int range, int stun, bool knockdown = false)
        {
            Startup = startup;
            Active = active;
            Recovery = recovery;
            Damage = damage;
            Range = range;
            Stun = stun;
            Knockdown = knockdown;
        }
    }

    internal readonly struct KindSpec
    {
        public readonly int MaxHp, SpeedX, SpeedZ;
        public readonly MoveSpec Swing;
        /// <summary>出手后到下一次想出手之间的步数（含本次挥击时间）。</summary>
        public readonly int Cooldown;

        public KindSpec(int maxHp, int speedX, int speedZ, MoveSpec swing, int cooldown)
        {
            MaxHp = maxHp;
            SpeedX = speedX;
            SpeedZ = speedZ;
            Swing = swing;
            Cooldown = cooldown;
        }
    }

    /// <summary>全部数值。位置单位是千分之一，时间单位是步（1/60 秒）。</summary>
    internal static class Rules
    {
        public const int MaxX = 20000;
        public const int MaxZ = 3000;
        public const int EntryX = 1000;
        public const int EntryZ = 1500;
        public const int ExitX = 19000;
        public const int DistrictHeal = 20;
        public const int PlayerMaxHp = 100;
        public const int PlayerSpeedX = 60;
        public const int PlayerSpeedZ = 40;
        public const int HitDepth = 400;
        public const int DodgeSteps = 24;
        public const int DodgeSafeFirst = 3;
        public const int DodgeSafeLast = 12;
        public const int DodgeSpeed = 90;
        public const int DownSteps = 40;
        public const int RiseProtection = 30;
        public const int ComboWindow = 6;
        public const int MaxAttackers = 2;
        public const int EnemyStun = 16;
        public const int ChargeSpeed = 180;

        public static readonly MoveSpec Jab1 = new MoveSpec(4, 3, 8, 6, 1200, 14);
        public static readonly MoveSpec Jab2 = new MoveSpec(4, 3, 8, 6, 1200, 14);
        public static readonly MoveSpec Jab3 = new MoveSpec(5, 3, 14, 10, 1300, 0, true);
        public static readonly MoveSpec Heavy = new MoveSpec(11, 4, 18, 16, 1500, 20);
        public static readonly MoveSpec Throw = new MoveSpec(5, 2, 16, 14, 800, 0, true);
        public static readonly MoveSpec Charge = new MoveSpec(24, 20, 40, 18, 700, 0, true);

        public static readonly KindSpec Thug =
            new KindSpec(30, 35, 25, new MoveSpec(18, 3, 24, 6, 1200, EnemyStun), 95);
        public static readonly KindSpec Bruiser =
            new KindSpec(50, 25, 20, new MoveSpec(26, 4, 30, 12, 1400, EnemyStun), 130);
        public static readonly KindSpec Boss =
            new KindSpec(140, 30, 25, new MoveSpec(22, 4, 26, 12, 1600, EnemyStun), 105);

        public static KindSpec Kind(FighterKind kind) =>
            kind == FighterKind.Thug ? Thug : kind == FighterKind.Bruiser ? Bruiser : Boss;

        public static MoveSpec Spec(FighterKind kind, Move move)
        {
            switch (move)
            {
                case Move.Jab1: return Jab1;
                case Move.Jab2: return Jab2;
                case Move.Jab3: return Jab3;
                case Move.Heavy: return Heavy;
                case Move.Throw: return Throw;
                case Move.Charge: return Charge;
                default: return Kind(kind).Swing;
            }
        }

        public static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
    }
}
