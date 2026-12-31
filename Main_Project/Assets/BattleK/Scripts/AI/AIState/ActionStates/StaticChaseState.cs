using System.Collections;
using BattleK.Scripts.AI.AIState;
using BattleK.Scripts.AI.Skill.Base;
using UnityEngine;

namespace BattleK.Scripts.AI.StaticScoreState.ActionStates
{
    public class StaticChaseState : IStaticActionState
    {
        private readonly StaticAICore _ai;
        private readonly SkillSO _attackData;
        private readonly StaticSkillState _skillState;
        private readonly int _wallMask;
        private const float PathUpdateInterval = 0.1f;
        private const float RangeMargin = 0.1f;
        private const float StandRatio = 0.8f;
        private const float StrafeOffsetY = 0.75f;
        private const float WallCheckDistance = 0.9f;
        private const float MaxStrafeTime = 0.9f;
        private const float StrafeCooldown = 3.5f;
        private const float LowHpShiftDuration = 0.55f;
        private const float LowHpShiftCooldown = 7.0f;
        private const float LowHpShiftDistance = 1.5f;

        private float _strafeElapsed;
        private float _strafeSign = 1f;
        private bool _didStrafe;
        private float _lowHpShiftElapsed;
        private bool _isLowHpShifting;

        public int Priority => 40;

        public StaticChaseState(StaticAICore ai, SkillSO attackData, StaticSkillState skillState = null)
        {
            _ai = ai;
            _attackData = attackData;
            _skillState = skillState;
            _wallMask = LayerMask.GetMask("Wall");
        }

        public bool CanExecute()
        {
            if (!_ai.Target) return false;

            if (_ai.ShouldRangedLowHpShift()) return true;
            if (_ai.ShouldRangedRepositionForLineOfSight(_ai.Target)) return true;

            var delta = _ai.Target.position - _ai.transform.position;
            var range = _ai.runtimeStat.AttackRange + RangeMargin;
            if (delta.sqrMagnitude > range * range) return true;

            if (!_attackData.IsTargetAligned(_ai, _ai.Target)) return true;

            return _skillState != null && _skillState.NeedsRepositioning(_ai.Target);
        }

        public void Enter()
        {
            _strafeElapsed = 0f;
            _didStrafe = false;
            _lowHpShiftElapsed = 0f;
            _isLowHpShifting = _ai.ShouldRangedLowHpShift();
            _strafeSign = _ai.transform.position.y >= -1.8f ? -1f : 1f;
            _ai.PlayAnimation(PlayerState.MOVE);
            _ai.ResumeMovement();
        }

        public IEnumerator Execute()
        {
            var timer = 0f;
            while (true)
            {
                if (!_ai.Target) yield break;

                if (_isLowHpShifting)
                {
                    _lowHpShiftElapsed += Time.deltaTime;
                    if (_lowHpShiftElapsed >= LowHpShiftDuration)
                    {
                        _isLowHpShifting = false;
                        _ai.NextLowHpShiftTime = Time.time + LowHpShiftCooldown;
                        var newTarget = _ai.FindClearLineEnemy(_ai.runtimeStat.SightRange);
                        if (newTarget) _ai.Target = newTarget;
                        _ai.MainMachine.ChangeState(new StaticIdleState(_ai));
                        yield break;
                    }
                }
                else if (_ai.runtimeStat != null && _ai.runtimeStat.IsRanged &&
                         Time.time >= _ai.SuppressLineOfSightUntil &&
                         _ai.IsAllyBlockingLine(_ai.Target))
                {
                    _didStrafe = true;
                    _strafeElapsed += Time.deltaTime;
                    if (_strafeElapsed >= MaxStrafeTime)
                    {
                        var clearEnemy = _ai.FindClearLineEnemy(_ai.runtimeStat.SightRange);
                        if (clearEnemy && clearEnemy != _ai.Target)
                        {
                            _ai.Target = clearEnemy;
                            _strafeElapsed = 0f;
                        }
                        else
                        {
                            _ai.SuppressLineOfSightUntil = Time.time + StrafeCooldown;
                            _strafeElapsed = 0f;
                        }
                    }
                }
                else
                {
                    _strafeElapsed = 0f;
                }

                if (timer <= 0f)
                {
                    _ai.MoveTo(GetGoal());
                    timer = PathUpdateInterval;
                }
                else timer -= Time.deltaTime;

                _ai.LookAt(_ai.Target.position);
                yield return null;
            }
        }

        private Vector2 GetGoal()
        {
            Vector2 t = _ai.Target.position;
            Vector2 me = _ai.transform.position;

            if (_isLowHpShifting)
            {
                var away = (me - t).sqrMagnitude > 0.001f ? (me - t).normalized : Vector2.left;
                var upDiag = (away + Vector2.up * 0.8f).normalized;
                var downDiag = (away + Vector2.down * 0.8f).normalized;
                var dir = PickOpenDirection(me, away, upDiag, downDiag);
                return me + dir * LowHpShiftDistance;
            }

            if (_ai.runtimeStat != null && _ai.runtimeStat.IsRanged &&
                Time.time >= _ai.SuppressLineOfSightUntil &&
                _ai.IsAllyBlockingLine(_ai.Target))
            {
                var preferredDir = _strafeSign > 0f ? Vector2.up : Vector2.down;
                var oppositeDir = -preferredDir;

                var canStrafe = true;
                if (IsWallBlocked(me, preferredDir))
                {
                    if (!IsWallBlocked(me, oppositeDir))
                    {
                        _strafeSign = -_strafeSign;
                        preferredDir = oppositeDir;
                    }
                    else
                    {
                        canStrafe = false;
                        var clearEnemy = _ai.FindClearLineEnemy(_ai.runtimeStat.SightRange);
                        if (clearEnemy && clearEnemy != _ai.Target)
                        {
                            _ai.Target = clearEnemy;
                            t = clearEnemy.position;
                        }
                    }
                }

                if (canStrafe)
                {
                    // 사거리 안에 있으면 현재 거리를 유지하면서 비키고, 멀면 살짝 접근하며 대각선으로 비킴
                    var dist = Vector2.Distance(me, t);
                    var goalX = dist > _ai.runtimeStat.AttackRange * 0.9f
                        ? Mathf.MoveTowards(me.x, t.x, 0.5f)
                        : me.x;
                    return new Vector2(goalX, me.y + preferredDir.y * StrafeOffsetY);
                }
            }

            var side = me.x >= t.x ? 1f : -1f;
            var stopX = t.x + side * _ai.runtimeStat.AttackRange * StandRatio;

            // 원거리 유닛은 기껏 벌린 Y 위치를 유지하고, 각도 조건이 안 맞을 때만 최소한으로 맞춤
            var goalY = t.y;
            if (_ai.runtimeStat != null && _ai.runtimeStat.IsRanged)
            {
                goalY = _attackData.IsTargetAligned(_ai, _ai.Target)
                    ? me.y
                    : Mathf.MoveTowards(me.y, t.y, 0.8f);
            }

            return new Vector2(stopX, goalY);
        }

        private Vector2 PickOpenDirection(Vector2 origin, Vector2 primary, Vector2 altA, Vector2 altB)
        {
            if (!IsWallBlocked(origin, primary)) return primary;
            if (!IsWallBlocked(origin, altA)) return altA;
            if (!IsWallBlocked(origin, altB)) return altB;
            return primary;
        }

        private bool IsWallBlocked(Vector2 origin, Vector2 dir)
        {
            return _wallMask != 0 && Physics2D.Raycast(origin, dir, WallCheckDistance, _wallMask);
        }

        public void Exit()
        {
            if (_didStrafe)
            {
                // 한 번 자리를 잡았으면 최소 3.5초는 안정적으로 공격
                _ai.SuppressLineOfSightUntil = Mathf.Max(_ai.SuppressLineOfSightUntil, Time.time + StrafeCooldown);
            }
            _didStrafe = false;
            _isLowHpShifting = false;
            _ai.StopMovement();
        }
    }
}