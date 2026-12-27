using System;
using System.Collections;
using BattleK.Scripts.AI;
using BattleK.Scripts.AI.Skill.Base.Logic.LogicBase;
using UnityEngine;

// 데미지를 그림이 닿는 순간까지 미룸 (시전자 가문별, 표에 없는 가문은 바로)
// 맞을 상대는 시전 순간에 정해지고, 그 사이 움직여도 맞음
public class PixelFxHitDelay : MonoBehaviour, IHitScheduler
{
    [Serializable]
    public class Delay
    {
        public string family;
        public float time; // 스킬이 나온 뒤 (초)
    }

    public Delay[] delays;

    private float _enabledAt;

    private void OnEnable() => _enabledAt = Time.time; // 풀에서 다시 나올 때

    public bool Schedule(StaticAICore owner, StaticAICore target, Action apply)
    {
        var family = PixelFxFamilyColors.FxKeyOf(owner);
        if (family == null || delays == null) return false;
        var d = Array.Find(delays, x => string.Equals(x.family, family, StringComparison.OrdinalIgnoreCase));
        var wait = d != null ? d.time - (Time.time - _enabledAt) : 0f;
        if (wait <= 0f) return false;
        PixelFxStrike.Later.StartCoroutine(Run(wait, owner, target, apply)); // 스킬 프리팹이 먼저 꺼져도 계속
        return true;
    }

    private static IEnumerator Run(float wait, StaticAICore owner, StaticAICore target, Action apply)
    {
        yield return new WaitForSeconds(wait);
        // 그 사이 전투가 끝나 사라졌거나 이미 쓰러진 상대는 건너뜀
        if (owner && target && target.gameObject.activeInHierarchy && !target.IsDead) apply();
    }
}
