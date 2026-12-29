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
            
            foreach (var skill in _runtimeSkills)
            {
                if (!skill.IsReady) continue;

                if (!skill.Data.CanExecute(_ai, out var target)) continue;
                if (skill.Data.InternalPriority <= highestPriority) continue;
                highestPriority = skill.Data.InternalPriority;
                _selectedSkill = skill;
                _targetForSkill = target;
            }
            return _selectedSkill != null;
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
