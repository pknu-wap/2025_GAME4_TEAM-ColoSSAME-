using System.Collections;
using BattleK.Scripts.AI.Skill.Base.Logic.LogicBase;
using UnityEngine;

namespace BattleK.Scripts.AI.Skill.Base.Logic.ExecuteLogic
{
    public class TeleportToTargetProcessor : LogicProcessor
    {
        [SerializeField, Min(0f)] private float _behindDistance;  // 0이면 대상 자리 그대로, 0보다 크면 대상 뒤(시전자가 온 반대쪽)로 이만큼
        [SerializeField, Min(0f)] private float _toFrontAfter;    // 0보다 크면 이만큼 뒤에 대상 앞(시전자가 온 쪽)으로 다시 순간이동

        public override void StartProcess()
        {
            if (!_targetTransform || !_targetTransform.TryGetComponent<StaticAICore>(out var targetCore)) return;
            var side = _owner.transform.position.x <= _targetTransform.position.x ? 1f : -1f;
            Place(side);
            transform.position = _targetTransform.position;
            ApplyLogicsToTarget(targetCore);
            if (_behindDistance > 0f && _toFrontAfter > 0f) _owner.StartCoroutine(ToFront(-side));
        }

        // 대상에서 side 쪽으로 _behindDistance만큼, 대상을 보게
        private void Place(float side)
        {
            var target = _targetTransform.position;
            _owner.transform.position = target + Vector3.right * (side * _behindDistance);
            if (_owner.Rigidbody) _owner.Rigidbody.velocity = Vector2.zero;
            if (_behindDistance > 0f) _owner.LookAt(target);
        }

        private IEnumerator ToFront(float side)
        {
            yield return new WaitForSeconds(_toFrontAfter);
            if (!_owner || _owner.IsDead || !_targetTransform || !_targetTransform.gameObject.activeInHierarchy) yield break;
            Place(side);
        }
    }
}
