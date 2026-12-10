using System.Reflection;
using BattleK.Scripts.AI.Skill.Base.Logic.LogicBase;
using UnityEngine;

// 스킬 프리팹에 붙임: 나온 뒤 at초마다 시전자 공격 모션을 from초(팔을 든 자세)부터 다시 재생 (연속 찌르기, 휘두르기)
// 공격 모션이 끝나 IDLE로 돌아가 있어도 다시 재생. 그 밖의 모션(피격, 기절, 죽음)이면 멈춤
public class PixelFxMotionRepeat : MonoBehaviour
{
    public float[] at = { 0f, 0.11f, 0.22f, 0.36f };
    public float from = 0.18f;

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

    private void Update()
    {
        if (_done || _next >= at.Length) return;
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
