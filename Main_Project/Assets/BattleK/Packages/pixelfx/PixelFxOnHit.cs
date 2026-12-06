using System.Collections.Generic;
using System.Reflection;
using BattleK.Scripts.AI;
using BattleK.Scripts.AI.Skill.Base.Logic.ExecuteLogic;
using UnityEngine;

// 투사체에 붙임: 이 투사체가 맞힌 상대마다 그 자리에 이펙트와 맞는 반응
// 맞히자마자 투사체가 없어질 수 있어서 꺼질 때도 한 번 더 확인
public class PixelFxOnHit : MonoBehaviour
{
    public PixelFxStrike.Entry[] effects;
    public PixelFxStrike.Hit react; // time 무시, 맞은 순간
    public Material flashMaterial;

    private static readonly FieldInfo HitField =
        typeof(ColliderLogicHandler).GetField("_hitTargets", BindingFlags.NonPublic | BindingFlags.Instance);

    private ColliderLogicHandler _handler;
    private readonly HashSet<StaticAICore> _done = new();

    private void OnEnable() => _done.Clear(); // 풀에서 다시 나올 때

    private void LateUpdate() => Check();

    private void OnDisable()
    {
        if (gameObject.scene.isLoaded) Check(); // 씬을 닫는 중에는 만들지 않음
    }

    private void Check()
    {
        if (!_handler) _handler = GetComponent<ColliderLogicHandler>();
        if (!_handler || HitField?.GetValue(_handler) is not HashSet<StaticAICore> hits) return;
        foreach (var target in hits)
        {
            if (!target || !_done.Add(target)) continue;
            var to = (Vector2)(target.transform.position - transform.position);
            var dir = Mathf.Abs(to.x) > 0.01f ? Mathf.Sign(to.x) : Mathf.Sign(transform.lossyScale.x);
            if (effects != null)
                foreach (var e in effects)
                    if (e.effect) PixelFxStrike.Spawn(e, target.transform.position, dir, 0f);
            if (react != null && (react.flash > 0f || react.freeze > 0f || react.push > 0f))
                PixelFxHitReact.Play(target.transform, new Vector2(dir, 0f), 0f, react.flash, react.freeze, react.push, flashMaterial);
        }
    }
}
