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
        private const float PathUpdateInterval = 0.1f;
        private const float RangeMargin = 0.1f;
        private const float StandRatio = 0.8f;
        public int Priority => 40;

        public StaticChaseState(StaticAICore ai, SkillSO attackData, StaticSkillState skillState = null)
        {
            _ai = ai;
            _attackData = attackData;
            _skillState = skillState;
        }

        public bool CanExecute()
        {
            if (!_ai.Target) return false;

            var delta = _ai.Target.position - _ai.transform.position;
            var range = _ai.runtimeStat.AttackRange + RangeMargin;
            if (delta.sqrMagnitude > range * range) return true;

            if (!_attackData.IsTargetAligned(_ai, _ai.Target)) return true;

            return _skillState != null && _skillState.NeedsRepositioning(_ai.Target);
        }

        public void Enter()
        {
            _ai.PlayAnimation(PlayerState.MOVE);
            _ai.ResumeMovement();
        }

        public IEnumerator Execute()
        {
            var timer = 0f;
            while (true)
            {
                if (!_ai.Target) yield break;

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
            var side = me.x >= t.x ? 1f : -1f;
            var stopX = t.x + side * _ai.runtimeStat.AttackRange * StandRatio;
            return new Vector2(stopX, t.y);
        }

        public void Exit()
        {
            _ai.StopMovement();
        }
    }
}