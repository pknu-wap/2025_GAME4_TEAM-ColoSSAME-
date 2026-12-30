using System.Collections;
using System.Reflection;
using BattleK.Scripts.AI.Skill.Base.Logic.LogicBase;
using UnityEngine;

// 스킬 프리팹에 붙임: 나온 뒤 at초마다 시전자 공격 모션을 from초(팔을 든 자세)부터 다시 재생 (연속 찌르기, 휘두르기)
// 공격 모션이 끝나 IDLE로 돌아가 있어도 다시 재생. 그 밖의 모션(피격, 기절, 죽음)이면 멈춤
public class PixelFxMotionRepeat : MonoBehaviour
{
    public float[] at = { 0f, 0.11f, 0.22f, 0.36f };
    public float from = 0.18f;
    public float once;    // 0보다 크면 여러 발 중 첫 발만 (이 시간 안에 다시 안 함), 투사체가 사라져도 끝까지
    public float[] froms; // once일 때 at마다 다른 시작 지점

    private static readonly FieldInfo OwnerField =
        typeof(LogicProcessor).GetField("_owner", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly int Attack = Animator.StringToHash("ATTACK");
    private static readonly int Idle = Animator.StringToHash("IDLE");

    private float _start, _length;
    private int _next;
    private Animator _anim;
    private bool _done;

    private void OnEnable()
    {
        _start = Time.time;
        _next = 0;
        _length = 0f;
        _anim = null;
        _done = false;
    }

    // 가까운 상대는 나온 프레임에 맞고 사라지므로 그 프레임 안에 시작
    private void LateUpdate()
    {
        if (once <= 0f || _done) return;
        _done = true;
        if (!TryGetComponent<LogicProcessor>(out var logic) || OwnerField?.GetValue(logic) is not Component owner || !owner) return;
        if (PixelFxStrike.First(owner, null, once)) PixelFxStrike.Later.StartCoroutine(Run(owner.GetComponentInChildren<Animator>(), at, froms, from));
    }

    private static IEnumerator Run(Animator anim, float[] at, float[] froms, float from)
    {
        var start = Time.time;
        var length = 0f;
        for (var i = 0; i < at.Length; i++)
        {
            while (Time.time - start < at[i]) yield return null;
            if (!anim || !anim.isActiveAndEnabled) yield break;
            var info = anim.IsInTransition(0) ? anim.GetNextAnimatorStateInfo(0) : anim.GetCurrentAnimatorStateInfo(0);
            if (info.shortNameHash == Attack) length = info.length;
            if (length <= 0f || (info.shortNameHash != Attack && info.shortNameHash != Idle)) yield break;
            anim.Play(Attack, 0, Mathf.Clamp01((froms != null && i < froms.Length ? froms[i] : from) / length));
        }
    }

    private void Update()
    {
        if (once > 0f || _done || _next >= at.Length) return;
        if (!_anim)
        {
            var logic = GetComponent<LogicProcessor>();
            if (!logic || OwnerField?.GetValue(logic) is not Component owner || !owner) { _done = true; return; }
            _anim = owner.GetComponentInChildren<Animator>();
            if (!_anim) { _done = true; return; }
        }
        var info = _anim.IsInTransition(0) ? _anim.GetNextAnimatorStateInfo(0) : _anim.GetCurrentAnimatorStateInfo(0);
        if (info.shortNameHash == Attack && _length <= 0f) _length = info.length; // 처음 본 공격 모션 길이
        if (Time.time - _start < at[_next]) return;
        if (_length <= 0f) // 공격 모션이 아직 안 나왔으면 조금 기다림
        {
            if (Time.time - _start > 0.3f) _done = true;
            return;
        }
        if (info.shortNameHash != Attack && info.shortNameHash != Idle) { _done = true; return; }
        _anim.Play(Attack, 0, Mathf.Clamp01(from / _length));
        _next++;
    }
}
