using System.Collections.Generic;

namespace AlleyDock.Core
{
    /// <summary>模拟内部的可变角色状态。外部只能通过 FighterView 读取。</summary>
    internal sealed class Fighter
    {
        public int Id;
        public FighterKind Kind;
        public int X, Z;
        public int Facing;
        public int Hp, MaxHp;
        public FighterState State;
        public Move Move;
        /// <summary>当前状态已经过去的时间（单位：步）。</summary>
        public double Elapsed;

        public int StunSteps;
        public int DodgeDirection;
        public readonly HashSet<int> Struck = new HashSet<int>();

        // 敌人 AI
        public bool Passive;
        public double Cooldown;

        public int StateStep => (int)(Elapsed + 1e-6) + 1;

        public bool Alive => State != FighterState.Dead;

        public bool Free => State == FighterState.Idle || State == FighterState.Walk;

        public bool Invulnerable =>
            State == FighterState.Dead ||
            (State == FighterState.Dodge && StateStep >= Rules.DodgeSafeFirst && StateStep <= Rules.DodgeSafeLast);

        public void Enter(FighterState state, Move move = Move.None)
        {
            State = state;
            Move = move;
            Elapsed = 0;
        }

        public void StartMove(Move move)
        {
            Enter(FighterState.Startup, move);
            Struck.Clear();
        }

        public void Tick(double steps)
        {
            switch (State)
            {
                case FighterState.Startup:
                    Next(steps, Rules.Spec(Kind, Move).Startup, FighterState.Active);
                    break;
                case FighterState.Active:
                    Next(steps, Rules.Spec(Kind, Move).Active, FighterState.Recovery);
                    break;
                case FighterState.Recovery:
                    Finish(steps, Rules.Spec(Kind, Move).Recovery);
                    break;
                case FighterState.Dodge:
                    Finish(steps, Rules.DodgeSteps);
                    break;
                case FighterState.Hitstun:
                    Finish(steps, StunSteps);
                    break;
                case FighterState.Dead:
                    Elapsed += steps;
                    break;
            }
        }

        private void Next(double steps, int duration, FighterState next)
        {
            Elapsed += steps;
            if (Elapsed < duration - 1e-6) return;
            var over = System.Math.Max(0, Elapsed - duration);
            Enter(next, Move);
            Elapsed = over;
        }

        private void Finish(double steps, int duration)
        {
            Elapsed += steps;
            if (Elapsed < duration - 1e-6) return;
            State = FighterState.Idle;
            Move = Move.None;
            Elapsed = -steps;
        }

        /// <summary>空闲或行走时，按本次是否移动来更新状态与计时。</summary>
        public void SettleFree(bool walking, double steps)
        {
            var next = walking ? FighterState.Walk : FighterState.Idle;
            if (State == next) Elapsed += steps;
            else Enter(next);
        }
    }
}
