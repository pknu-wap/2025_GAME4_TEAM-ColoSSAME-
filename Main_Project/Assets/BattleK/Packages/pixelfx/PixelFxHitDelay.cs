using System;
using System.Collections;
using BattleK.Scripts.AI;
using BattleK.Scripts.AI.Skill.Base.Logic.LogicBase;
using UnityEngine;

// 데미지를 그림이 닿는 순간까지 미룸 (시전자 가문별, 표에 없는 가문은 time, 0이면 바로)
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
    public float time; // 표에 없는 가문
    public bool afterHit; // 켜면 스킬이 나온 때가 아니라 맞은 때부터 셈 (거리마다 맞는 때가 다른 화살)

    public StaticAICore Struck { get; private set; } // 이번에 맞기로 정해진 상대

    private float _enabledAt;

    private void OnEnable() // 풀에서 다시 나올 때
    {
        _enabledAt = Time.time;
        Struck = null;
    }

    public bool Schedule(StaticAICore owner, StaticAICore target, Action apply)
    {
        Struck = target;
        var family = PixelFxFamilyColors.FxKeyOf(owner);
        var d = family == null || delays == null ? null : Array.Find(delays, x => string.Equals(x.family, family, StringComparison.OrdinalIgnoreCase));
        var wait = (d?.time ?? time) - (afterHit ? 0f : Time.time - _enabledAt);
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
