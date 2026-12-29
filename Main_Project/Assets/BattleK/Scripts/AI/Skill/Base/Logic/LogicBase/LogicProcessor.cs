using System.Collections.Generic;
using BattleK.Scripts.Manager;
using UnityEngine;

namespace BattleK.Scripts.AI.Skill.Base.Logic.LogicBase
{
    public abstract class LogicProcessor : MonoBehaviour
    {
        protected StaticAICore _owner;
        private List<ISkillLogic> _logics;
        protected LayerMask _targetMask;
        protected Transform _targetTransform;
        protected Vector2 _targetPosition;
        protected int _maxHitTargets;

        public void Initialize(StaticAICore owner, List<ISkillLogic> logics, float lifeTime, LayerMask mask, Transform target, Vector2 targetPos, int maxHitTargets = 0)
        {
            _owner = owner;
            _logics = logics;
            _targetMask = mask;
            _targetTransform = target;
            _targetPosition = targetPos;
            _maxHitTargets = Mathf.Max(0, maxHitTargets);

            CancelInvoke(nameof(ReturnToPool));
            Invoke(nameof(ReturnToPool), lifeTime);
        }

        public abstract void StartProcess();

        protected void ApplyLogicsToTarget(StaticAICore target)
        {
            if (_logics == null || !target) return;

            // 그림이 닿는 순간까지 미루는 스킬 (풀로 돌아가면 비워지므로 지금 값을 들고 감)
            var owner = _owner;
            var logics = _logics;
            if (TryGetComponent<IHitScheduler>(out var scheduler) && scheduler.Schedule(owner, target, () => Execute(logics, owner, target))) return;

            Execute(logics, owner, target);
        }

        private static void Execute(List<ISkillLogic> logics, StaticAICore owner, StaticAICore target)
        {
            foreach (var logic in logics)
            {
                logic.Execute(owner, target);
            }
        }

        protected void ReturnToPool()
        {
            CancelInvoke(nameof(ReturnToPool));
            _owner = null;
            _logics = null;
            _targetTransform = null;

            if (PrefabPoolManager.Instance)
                PrefabPoolManager.Instance.Release(gameObject);
            else
                Destroy(gameObject);
        }
    }
}