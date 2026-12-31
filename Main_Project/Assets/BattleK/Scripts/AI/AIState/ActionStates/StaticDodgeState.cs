using System.Collections;
using BattleK.Scripts.AI.AIState;
using BattleK.Scripts.Data.ClassInfo;
using UnityEngine;

namespace BattleK.Scripts.AI.StaticScoreState.ActionStates
{
    public class StaticDodgeState : IStaticActionState
    {
        private readonly StaticAICore _ai;
        private readonly int _wallMask;

        private const float TriggerPadding = 0.25f;
        private const float ExitMargin = 0.45f;
        private const float DodgeDistance = 1.6f;
        private const float WallCheckDistance = 1.0f;
        private const float MinDodgeTime = 0.25f;
        private const float MaxDodgeTime = 1.0f;
        private const float MeleeCooldown = 2.5f;
        private const float RangedCooldown = 1.8f;
        private const float TankHpThreshold = 0.5f;

        private float _nextAllowedDodgeTime;
        private bool _isDodging;

        public int Priority => 115;

        public StaticDodgeState(StaticAICore ai)
        {
            _ai = ai;
            _wallMask = LayerMask.GetMask("Wall");
        }

        public bool CanExecute()
        {
            if (_isDodging) return true;
            if (!_ai || _ai.IsDead) return false;
            if (Time.time < _nextAllowedDodgeTime) return false;
            if (_ai.MainMachine.CurrentState is StaticSkillState) return false;

            if (_ai.runtimeStat != null && _ai.runtimeStat.UnitClass == UnitClass.Legionary)
            {
                var maxHp = Mathf.Max(1, _ai.CurrentMaxHp);
                if ((float)_ai.runtimeStat.CurrentHP / maxHp > TankHpThreshold) return false;
            }

            return BattleThreatRegistry.TryGetEscape(
                _ai.transform.position,
                _ai.gameObject.layer,
                TriggerPadding,
                out _,
                out _,
                out _);
        }

        public void Enter()
        {
            _isDodging = true;
            _ai.PlayAnimation(PlayerState.MOVE);
            _ai.ResumeMovement();
        }

        public IEnumerator Execute()
        {
            var elapsed = 0f;
            while (elapsed < MaxDodgeTime)
            {
                elapsed += Time.deltaTime;
                var myPos = (Vector2)_ai.transform.position;

                var stillInDanger = BattleThreatRegistry.TryGetEscape(
                    myPos,
                    _ai.gameObject.layer,
                    ExitMargin,
                    out var escapeDir,
                    out _,
                    out _);

                if (!stillInDanger && elapsed >= MinDodgeTime) break;

                if (stillInDanger)
                {
                    var dir = AdjustForWall(myPos, escapeDir);
                    var dest = myPos + dir * DodgeDistance;
                    _ai.MoveTo(dest);
                    _ai.LookAt(dest);
                }

                yield return null;
            }

            _isDodging = false;
            _ai.MainMachine.ChangeState(new StaticIdleState(_ai));
        }

        private Vector2 AdjustForWall(Vector2 origin, Vector2 dir)
        {
            if (_wallMask == 0) return dir;
            if (!Physics2D.Raycast(origin, dir, WallCheckDistance, _wallMask)) return dir;

            var left = new Vector2(-dir.y, dir.x);
            var right = new Vector2(dir.y, -dir.x);
            var leftBlocked = Physics2D.Raycast(origin, left, WallCheckDistance, _wallMask);
            var rightBlocked = Physics2D.Raycast(origin, right, WallCheckDistance, _wallMask);

            if (!leftBlocked && rightBlocked) return left;
            if (!rightBlocked && leftBlocked) return right;
            if (!leftBlocked) return left;
            return -dir;
        }

        public void Exit()
        {
            _isDodging = false;
            var isRanged = _ai.runtimeStat != null && _ai.runtimeStat.IsRanged;
            _nextAllowedDodgeTime = Time.time + (isRanged ? RangedCooldown : MeleeCooldown);
            _ai.StopMovement();
        }
    }
}
