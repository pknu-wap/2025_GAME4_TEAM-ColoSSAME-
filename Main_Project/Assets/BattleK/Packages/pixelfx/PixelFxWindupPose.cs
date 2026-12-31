using BattleK.Scripts.AI;
using UnityEngine;

// 선딜 프리팹에 붙임: 시전자 공격 모션을 팔을 든 자세에서 멈췄다가, 선딜이 끝나는 순간 내뻗게 이어감
public class PixelFxWindupPose : MonoBehaviour
{
    public float hold = 1f;            // 선딜 길이 (SO WindupTime)
    public float pauseAt = 0.17f;      // 모션에서 팔을 든 시점 (0_Attack_Magic)
    public float resumeBefore = 0.08f; // 내뻗기까지 걸리는 시간만큼 먼저 이어감
    public bool slow; // 켜면 멈추지 않고 pauseAt까지를 선딜 내내 천천히 (멈추면 렉처럼 보이는 모션)

    private float _enabledAt;
    private Animator _anim;
    private bool _paused, _done;

    private void OnEnable()
    {
        _enabledAt = Time.time;
        _anim = null;
        _paused = _done = false;
    }

    private void OnDisable() => Resume();

    private void Update()
    {
        if (_done) return;
        var age = Time.time - _enabledAt;
        if (!_anim)
        {
            _anim = FindOwnerAnimator();
            if (!_anim) { _done = true; return; }
        }
        var until = hold - resumeBefore;
        if (slow && !_paused && age < until && pauseAt < until)
        {
            var baseSpeed = _anim.speed > 0f ? _anim.speed : 1f;
            PixelFxAnimSpeed.Set(_anim, this, baseSpeed * Mathf.Max(0f, pauseAt - age) / Mathf.Max(0.05f, until - age));
            _paused = true;
        }
        else if (!slow && !_paused && age >= pauseAt && age < until)
        {
            PixelFxAnimSpeed.Set(_anim, this, 0f);
            _paused = true;
        }
        else if (age >= hold - resumeBefore) Resume();
    }

    // 선딜 프리팹은 시전자 발밑에 생기므로 그 자리의 유닛
    private Animator FindOwnerAnimator()
    {
        StaticAICore best = null;
        var bestD = 0.1f;
        foreach (var ai in FindObjectsOfType<StaticAICore>())
        {
            var d = Vector2.Distance(ai.transform.position, transform.position);
            if (d < bestD) (best, bestD) = (ai, d);
        }
        return best ? best.GetComponentInChildren<Animator>() : null;
    }

    private void Resume()
    {
        if (_paused && _anim) PixelFxAnimSpeed.Release(_anim, this);
        _paused = false;
        _done = true;
    }
}
