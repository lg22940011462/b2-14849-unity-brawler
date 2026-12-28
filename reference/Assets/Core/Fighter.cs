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
        public int StateStep;

        public int Protection;
        public int StunSteps;
        public int DodgeDirection;
        public bool Connected;
        public readonly HashSet<int> Struck = new HashSet<int>();

        // 敌人 AI
        public bool Passive;
        public int Cooldown;
        public bool SecondPhase;
        public int ChargeCooldown;
        public int ChargeWait;

        public bool Alive => State != FighterState.Dead;

        public bool Free => State == FighterState.Idle || State == FighterState.Walk;

        public bool Committed => State == FighterState.Startup || State == FighterState.Active;

        public bool Invulnerable =>
            State == FighterState.Dead || State == FighterState.Down || Protection > 0 ||
            (State == FighterState.Dodge && StateStep >= Rules.DodgeSafeFirst && StateStep <= Rules.DodgeSafeLast);

        public void Enter(FighterState state, Move move = Move.None)
        {
            State = state;
            Move = move;
            StateStep = 1;
        }

        public void StartMove(Move move)
        {
            Enter(FighterState.Startup, move);
            Connected = false;
            Struck.Clear();
        }

        /// <summary>把状态推进一步。回到空闲时 StateStep 记 0，由控制逻辑决定这一步是站还是走。</summary>
        public void Tick()
        {
            if (Protection > 0) Protection--;
            switch (State)
            {
                case FighterState.Startup:
                    Next(Rules.Spec(Kind, Move).Startup, FighterState.Active);
                    break;
                case FighterState.Active:
                    Next(Rules.Spec(Kind, Move).Active, FighterState.Recovery);
                    break;
                case FighterState.Recovery:
                    Finish(Rules.Spec(Kind, Move).Recovery);
                    break;
                case FighterState.Dodge:
                    Finish(Rules.DodgeSteps);
                    break;
                case FighterState.Hitstun:
                    Finish(StunSteps);
                    break;
                case FighterState.Down:
                    if (Finish(Rules.DownSteps)) Protection = Rules.RiseProtection;
                    break;
                case FighterState.Dead:
                    StateStep++;
                    break;
            }
        }

        private void Next(int duration, FighterState next)
        {
            if (StateStep < duration) StateStep++;
            else Enter(next, Move);
        }

        private bool Finish(int duration)
        {
            if (StateStep < duration)
            {
                StateStep++;
                return false;
            }
            State = FighterState.Idle;
            Move = Move.None;
            StateStep = 0;
            return true;
        }

        /// <summary>空闲或行走时，按本步是否移动来更新状态与计数。</summary>
        public void SettleFree(bool walking)
        {
            var next = walking ? FighterState.Walk : FighterState.Idle;
            if (State == next) StateStep++;
            else Enter(next);
        }
    }
}
