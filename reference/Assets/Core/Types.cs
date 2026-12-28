using System;

namespace AlleyDock.Core
{
    [Flags]
    public enum Buttons { None = 0, Left = 1, Right = 2, Up = 4, Down = 8, Punch = 16, Kick = 32, Dodge = 64, Grab = 128 }

    public enum Phase { Playing, Victory, Defeat }

    public enum FighterKind { Player, Thug, Bruiser, Boss }

    public enum FighterState { Idle, Walk, Startup, Active, Recovery, Dodge, Hitstun, Down, Dead }

    public enum Move { None, Jab1, Jab2, Jab3, Heavy, Throw, EnemySwing, Charge }

    /// <summary>角色的只读快照。</summary>
    public readonly struct FighterView
    {
        public int Id { get; }
        public FighterKind Kind { get; }
        public int X { get; }
        public int Z { get; }
        public int Facing { get; }
        public int Hp { get; }
        public int MaxHp { get; }
        public FighterState State { get; }
        public Move Move { get; }
        public int StateStep { get; }
        public bool Invulnerable { get; }

        internal FighterView(Fighter f)
        {
            Id = f.Id;
            Kind = f.Kind;
            X = f.X;
            Z = f.Z;
            Facing = f.Facing;
            Hp = f.Hp;
            MaxHp = f.MaxHp;
            State = f.State;
            Move = f.Move;
            StateStep = f.StateStep;
            Invulnerable = f.Invulnerable;
        }

        /// <summary>不属于任何模拟的站姿角色，标题画面用。</summary>
        internal static FighterView Portrait(FighterKind kind, int facing) => new FighterView(new Fighter
        {
            Id = kind == FighterKind.Player ? 0 : 1, Kind = kind, Facing = facing, State = FighterState.Idle,
        });
    }

    public readonly struct HitEvent
    {
        public int Step { get; }
        public int AttackerId { get; }
        public int TargetId { get; }
        public Move Move { get; }
        public int Damage { get; }

        internal HitEvent(int step, int attackerId, int targetId, Move move, int damage)
        {
            Step = step;
            AttackerId = attackerId;
            TargetId = targetId;
            Move = move;
            Damage = damage;
        }
    }
}
