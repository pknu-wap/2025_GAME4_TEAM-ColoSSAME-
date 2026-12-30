using System;
using System.Collections.Generic;
using System.Linq;
using BattleK.Scripts.AI;
using BattleK.Scripts.AI.AIState.StaticVerStates;
using BattleK.Scripts.Combat.Damage;
using BattleK.Scripts.Manager;
using UnityEngine;

// 방패병 스킬 한 번의 장면. 거리는 시트 px (x는 시전자가 보는 쪽, y는 아래가 +), 시간은 초
// 유닛의 실제 위치는 건드리지 않고 그림만 움직임. 스킬별 장면은 PixelFxLegionScenes
[DefaultExecutionOrder(1000)] // 다른 스크립트와 Animator가 자세를 정한 뒤에 덮음
public partial class PixelFxLegionStage : MonoBehaviour
{
    private const float Px = PixelFxPhantom.Px;
    private const int Ground = 3, Behind = 4, Front = 6, Top = 60; // 유닛은 5

    private PixelFxLegion.Kind _kind;
    private float _impact, _hold;
    private Dictionary<string, GameObject> _effects;
    private Sprite[] _orbs;
    private Material _phantomMat, _partMat, _flashMat, _tint, _rampMat;
    private Vector4[] _ramp;

    private StaticAICore _me, _foe;
    private Transform _visual;
    private SPUM_Prefabs _unit;
    private PixelFxPhantom.Puppet _puppet;
    private CombatEvents _events;

    private float _t, _end = 2f, _dir = 1f, _freezeLeft;
    private Vector2 _to = new(44f, 0f); // 대상까지 (px)
    private bool _aimed;                // 치기 시작하면 더는 대상을 따라가지 않음
    private bool _free;                 // 시전자가 기절하거나 쓰러져 자세를 놓음

    private readonly List<(float at, Action run)> _cues = new();
    private readonly List<Figure> _figures = new();
    private readonly List<(Transform t, Vector3 by)> _moved = new();
    private readonly List<Animator> _playing = new();
    private readonly List<GameObject> _mine = new(); // 끝나거나 끊기면 같이 치울 것

    public static void Begin(PixelFxLegion cfg, StaticAICore owner, StaticAICore target)
    {
        var anim = owner.GetComponentInChildren<Animator>();
        var unit = owner.GetComponentInChildren<SPUM_Prefabs>();
        if (!anim || !unit || unit.ATTACK_List.Count < 6 || unit.IDLE_List.Count == 0) return;
        var s = new GameObject("pixelfx-legion").AddComponent<PixelFxLegionStage>();
        // 스킬 프리팹은 먼저 풀로 돌아가므로 값을 옮겨 둠
        (s._kind, s._impact, s._hold, s._orbs) = (cfg.kind, cfg.impact, cfg.hold, cfg.orbs);
        s._effects = cfg.effects.Where(e => e).ToDictionary(e => e.name);
        (s._phantomMat, s._partMat, s._flashMat) = (cfg.phantom, cfg.part, cfg.flash);
        (s._me, s._foe, s._visual, s._unit) = (owner, target, anim.transform, unit);
        s._ramp = PixelFxFamilyColors.BrightRamp(owner);
        s._tint = PixelFxFamilyColors.BrightOf(owner);
        s._rampMat = new Material(cfg.ramp);
        s._rampMat.SetVectorArray("_Ramp", s._ramp);
        s._puppet = new PixelFxPhantom.Puppet(owner.transform, anim, unit.IDLE_List[0]);
        s._dir = owner.transform.localScale.x < 0f ? 1f : -1f; // 유닛은 x 스케일이 음수면 오른쪽을 봄
        s.Aim();
        if (AI_Manager.Instance && AI_Manager.Instance.Combat != null)
        {
            s._events = AI_Manager.Instance.Combat.Events;
            s._events.Damaged += s.OnDamaged;
        }
        s.Prepare();
        s.LateUpdate();
    }

    private void OnDestroy()
    {
        PutBack();
        if (_events != null) _events.Damaged -= OnDamaged;
        foreach (var f in _figures) f.Shot.Dispose();
        foreach (var g in _mine) if (g) Destroy(g);
        _puppet?.Dispose();
        if (_rampMat) Destroy(_rampMat);
    }

    private void Update()
    {
        PutBack();
        // 궁극기 방패는 시전자가 쓰러져도 끝까지 (무적도 그대로 들어감)
        if (!_me || _t >= _end || !_me.gameObject.activeInHierarchy && _kind != PixelFxLegion.Kind.Shield) { Destroy(gameObject); return; }
        if (!_free && (_me.IsDead || _me.OverrideMachine?.CurrentState is StaticCCState)) _free = true;

        var dt = Time.deltaTime;
        if (_freezeLeft > 0f)
        {
            _freezeLeft -= dt;
            dt = 0f;
            if (_freezeLeft <= 0f) SetPlaying(1f);
        }
        _t += dt;
        Aim();
        for (var i = 0; i < _cues.Count; i++) // 스킬마다 몇 개뿐
        {
            if (_t < _cues[i].at) continue;
            var run = _cues[i].run;
            _cues.RemoveAt(i--);
            run();
        }
    }

    private void LateUpdate()
    {
        if (!_me || !_visual || _t >= _end) return;
        switch (_kind)
        {
            case PixelFxLegion.Kind.Strike: Strike(); break;
            case PixelFxLegion.Kind.Charge: Charge(); break;
            case PixelFxLegion.Kind.Taunt: Taunt(); break;
            case PixelFxLegion.Kind.Wall: Wall(); break;
            default: Shield(); break;
        }
    }

    // ---------- 자리 ----------

    private Vector3 MyFeet => _me.transform.position + Vector3.up * PixelFxPhantom.Feet;
    private Vector3 At(float x, float y) => MyFeet + new Vector3(x * _dir * Px, -y * Px, 0f);
    private Vector3 FoeAt(float x, float y) => At(_to.x + x, _to.y + y);

    private void Aim()
    {
        if (_aimed || !_foe || !_foe.gameObject.activeInHierarchy) return;
        var v = _foe.transform.position - _me.transform.position;
        if (Mathf.Abs(v.x) > 0.01f) _dir = Mathf.Sign(v.x);
        _to = new Vector2(Mathf.Abs(v.x), -v.y) / Px;
    }

    // ---------- 그림 띄우기 ----------

    private void Cue(float at, Action run) => _cues.Add((at, run));

    private GameObject Play(string effect, Vector3 pos, int order = Top, Transform follow = null, float dir = 0f, bool plain = false, Material mat = null, float scale = 0.7f, float life = 0f)
    {
        if (!_effects.TryGetValue("lgn-" + effect, out var prefab)) return null;
        var fx = PixelFxImpact.Spawn(prefab, pos, scale, dir == 0f ? _dir : dir, order, life, 0f);
        if (life <= 0f && fx.TryGetComponent<PixelFxAutoDestroy>(out var auto)) auto.lifetime += 0.15f; // 멈춘 시간만큼
        if (mat) PixelFxFamilyColors.Paint(fx, mat);
        else if (!plain) PixelFxFamilyColors.Paint(fx, _tint);
        if (follow)
        {
            var f = fx.AddComponent<PixelFxStrike.Follow>();
            f.target = follow;
            f.offset = pos - follow.position;
        }
        _playing.Add(fx.GetComponent<Animator>());
        return fx;
    }

    private void Freeze(float time)
    {
        _freezeLeft = time;
        SetPlaying(0f);
    }

    private void SetPlaying(float speed)
    {
        _playing.RemoveAll(a => !a);
        foreach (var a in _playing) a.speed = speed;
    }

    private void Hit(float freeze, float push)
    {
        if (_foe && _foe.gameObject.activeInHierarchy)
            PixelFxHitReact.Play(_foe.transform, new Vector2(_dir, 0f), 0f, 0.07f, freeze, push, _flashMat);
    }

    // ---------- 유닛 그림 ----------

    private AnimationClip Attack(int i) => _unit.ATTACK_List[Mathf.Min(i, _unit.ATTACK_List.Count - 1)];
    private AnimationClip Idle => _unit.IDLE_List[0];
    private AnimationClip Walk => _unit.MOVE_List.Count > 0 ? _unit.MOVE_List[0] : _unit.IDLE_List[0];

    // 시전자 자세와 그림 위치 (px). frame은 30fps 기준
    private void Me(AnimationClip clip, float frame, float x = 0f, float y = 0f, float lift = 0f)
    {
        if (_free || !_me.gameObject.activeInHierarchy) return;
        _puppet.Pose(clip, frame / 30f, _dir);
        _puppet.CopyToSource();
        Shift(_visual, new Vector3(x * _dir, -y, 0f), lift);
    }

    // 그림만 옮김 (px, 다음 Update에서 되돌림). 띄운 만큼 그림자는 바닥에
    private void Shift(Transform visual, Vector3 by, float lift)
    {
        if (!visual) return;
        lift *= Px;
        by = by * Px + Vector3.up * lift;
        if (by == Vector3.zero) return;
        visual.position += by;
        _moved.Add((visual, by));
        var shadow = lift != 0f ? visual.Find("Shadow") : null;
        if (!shadow) return;
        shadow.position -= Vector3.up * lift;
        _moved.Add((shadow, Vector3.down * lift));
    }

    private void PutBack()
    {
        for (var i = _moved.Count - 1; i >= 0; i--)
            if (_moved[i].t) _moved[i].t.position -= _moved[i].by;
        _moved.Clear();
    }

    private static Transform VisualOf(StaticAICore unit)
    {
        var a = unit ? unit.GetComponentInChildren<Animator>() : null;
        return a ? a.transform : null;
    }

    // 환영 한 명 (잔상 셋까지)
    private class Figure
    {
        public PixelFxPhantom.Shot Shot;
        public PixelFxPhantom.Quad Body;
        public PixelFxPhantom.Quad[] Trail;
    }

    private Figure NewFigure(int trail = 0, bool rim = false)
    {
        var f = new Figure { Shot = new PixelFxPhantom.Shot(), Trail = new PixelFxPhantom.Quad[trail] };
        for (var i = trail - 1; i >= 0; i--) f.Trail[i] = new PixelFxPhantom.Quad(transform, _phantomMat, _ramp, false);
        f.Body = new PixelFxPhantom.Quad(transform, _phantomMat, _ramp, rim);
        _figures.Add(f);
        return f;
    }

    // up은 나타난 정도 (0~1), keep은 남은 정도 (1에서 0으로 흩어짐)
    private void Spirit(Figure f, AnimationClip clip, float frame, Vector3 feet, int order, float up, float keep, float alpha = 1f, float dir = 0f)
    {
        if (up <= 0f || keep <= 0f) { f.Body.Hide(); return; }
        _puppet.Pose(clip, frame / 30f, dir == 0f ? _dir : dir);
        f.Shot.Draw(_puppet.Parts, _puppet.FeetPosition, _partMat);
        f.Body.Show(f.Shot.Texture, feet, order, alpha, Out(up) * 1.1f, keep, 1f - Mathf.Clamp01(up / 0.45f));
    }

    private static void Trails(Figure f, bool on, Func<int, Vector3> at, int order, float first, float step)
    {
        for (var i = 0; i < f.Trail.Length; i++)
            if (on) f.Trail[i].Show(f.Shot.Texture, at(i + 1), order, first - step * (i + 1));
            else f.Trail[i].Hide();
    }

    // ---------- 셈 ----------

    private static float C(float v) => Mathf.Clamp01(v);
    private static float Out(float u) => 1f - Mathf.Pow(1f - C(u), 3f);
    private static float Arc(float u) => u <= 0f || u >= 1f ? 0f : Mathf.Sin(Mathf.PI * u);
    private float Loop(int frames) => Mathf.Round(_t * 30f) % frames;
}
