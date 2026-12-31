using System.Collections;
using System.Collections.Generic;
using BattleK.Scripts.AI.AIState;
using BattleK.Scripts.AI.Skill.Base;
using UnityEngine;

namespace BattleK.Scripts.AI.StaticScoreState.ActionStates
{
    public class StaticSkillState : IStaticActionState
    {
        private readonly StaticAICore _ai;
        private readonly List<RuntimeSkill> _runtimeSkills = new();
        private RuntimeSkill _selectedSkill;
        private bool _isExecuting;
        private Transform _targetForSkill;
        
        public int Priority => 110;
        public IReadOnlyList<RuntimeSkill> Skills => _runtimeSkills;

        public StaticSkillState(StaticAICore ai, List<SkillSO> skillDataList)
        {
            _ai = ai;
            foreach (var data in skillDataList)
            {
                _runtimeSkills.Add(new RuntimeSkill(data));
            }
        }

        public bool CanExecute()
        {
            if (_isExecuting) return true;
            _selectedSkill = null;
            
            var highestPriority = -1;
            var bestHitCount = -1;
            
            foreach (var skill in _runtimeSkills)
            {
                if (!skill.IsReady) continue;

                if (!skill.Data.CanExecute(_ai, out var target)) continue;
                if (!ShouldUseTacticalSkill(skill, target, out var hitCount)) continue;
                if (skill.Data.InternalPriority < highestPriority) continue;
                if (skill.Data.InternalPriority == highestPriority && hitCount <= bestHitCount) continue;

                highestPriority = skill.Data.InternalPriority;
                bestHitCount = hitCount;
                _selectedSkill = skill;
                _targetForSkill = target;
            }
            return _selectedSkill != null;
        }

        private bool ShouldUseTacticalSkill(RuntimeSkill skill, Transform target, out int hitCount)
        {
            hitCount = 1;
            var data = skill.Data;
            if (!data.UseTacticalTiming) return true;

            var manager = _ai.AiManager;
            if (!manager || !target) return true;

            var isAllySkill = data.TargetType == SkillSO.TargetingType.Ally;
            var isPlayerTeam = _ai.gameObject.layer == manager.PlayerLayer;
            var targetList = (isAllySkill == isPlayerTeam) ? manager.playerUnits : manager.enemyUnits;
            if (targetList == null || targetList.Count == 0) return true;

            var radius = data.EvaluateRadius > 0f
                ? data.EvaluateRadius
                : Mathf.Clamp(Mathf.Max(data.SkillArea.x, data.SkillArea.y) * 0.5f, 0.5f, 4f);
            var radiusSqr = radius * radius;
            var center = GetEvaluationCenter(data, target);

            var aliveCount = 0;
            var inRangeCount = 0;
            for (var i = 0; i < targetList.Count; i++)
            {
                var unit = targetList[i];
                if (!unit || unit.IsDead || !unit.gameObject.activeInHierarchy) continue;
                aliveCount++;
                var diff = (Vector2)unit.transform.position - center;
                if (diff.sqrMagnitude <= radiusSqr) inRangeCount++;
            }

            hitCount = inRangeCount;
            if (aliveCount <= 1) return true;

            var idealCount = data.IdealHitTargets > 0
                ? data.IdealHitTargets
                : (data.MaxHitTargets > 0 ? data.MaxHitTargets : 2);
            idealCount = Mathf.Min(idealCount, aliveCount);

            if (inRangeCount >= idealCount) return true;
            return skill.HoldDuration >= data.MaxHoldTime;
        }

        private Vector2 GetEvaluationCenter(SkillSO data, Transform target)
        {
            if (data.SpawnAt == SkillSO.SpawnPosition.Target) return target.position;
            if (data.SpawnAt == SkillSO.SpawnPosition.OwnerFront)
            {
                var facing = _ai.transform.localScale.x < 0f ? 1f : -1f;
                return (Vector2)_ai.transform.position + Vector2.right * (facing * data.OwnerFrontDistance);
            }
            if (_ai.runtimeStat != null && _ai.runtimeStat.IsRanged) return target.position;
            return _ai.transform.position;
        }
        
        public bool NeedsRepositioning(Transform target)
        {
            if (_isExecuting || !target) return false;

            foreach (var skill in _runtimeSkills)
            {
                if (!skill.IsReady) continue;

                var data = skill.Data;
                if (data.TargetType != SkillSO.TargetingType.Enemy) continue;
                if (!data.IsTargetAligned(_ai, target)) return true;
            }

            return false;
        }

        public void Enter()
        {
            _isExecuting = true;
            if (_targetForSkill && _targetForSkill != _ai.transform)
                _ai.LookAt(_targetForSkill.position);
        }

        public IEnumerator Execute()
        {
            if (_selectedSkill == null)
            {
                _isExecuting = false;
                yield break;
            }

            _ai.StopMovement();
            var data = _selectedSkill.Data;

            _ai.PlayAnimation(PlayerState.ATTACK, data.AnimationIndex);
            _selectedSkill.ResetCooldown();

            yield return data.ExecuteSkillRoutine(_ai, _targetForSkill);

            _isExecuting = false;
            _ai.MainMachine.ChangeState(new StaticIdleState(_ai));
        }

        public void Exit() => _isExecuting = false;
    }
}
