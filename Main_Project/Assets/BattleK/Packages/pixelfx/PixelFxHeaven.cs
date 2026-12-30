using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BattleK.Scripts.AI;
using BattleK.Scripts.AI.Skill.Base.Logic.AttackSkillLogics;
using BattleK.Scripts.AI.Skill.Base.Logic.LogicBase;
using BattleK.Scripts.Combat.Damage;
using UnityEngine;

// 척후병 궁극기 "천공의 일격": 화살 한 발이 일직선을 꿰뚫고, 뒤따라 나온 빛의 매가 맞은 적들을 두 번 덮침
// 쏘는 순간 앞쪽 길 위의 적이 모두 정해지고, 데미지는 화살, 첫 번째 매, 두 번째 매가 닿을 때 나눠 들어감
public class PixelFxHeaven : LogicProcessor
{
    public float[] shares = { 0.2f, 0.3f, 0.5f }; // 화살, 매, 매가 나눠 갖는 비율 (총 데미지는 스킬 데이터의 공식)
    public float knockback = 3f;        // 첫 번째 매가 미는 힘 (예전 회오리와 같음)
    public float length = 7.7f;         // 닿는 길이와 폭 (예전 회오리가 지나가던 길)
    public float width = 1f;
    public GameObject[] effects;        // 이름으로 찾아 씀 (ski-u-*)
    public Sprite[] hawk;
    public Material flash;

    private static readonly FieldInfo LogicsField = typeof(LogicProcessor).GetField("_logics", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo SpecField = typeof(DealDamageLogic).GetField("_spec", BindingFlags.NonPublic | BindingFlags.Instance);

    // 스킬 데이터(SO)에 적힌 데미지 공식
    public DamageSpec Spec()
    {
        var deal = (LogicsField?.GetValue(this) as List<ISkillLogic>)?.OfType<DealDamageLogic>().FirstOrDefault();
        return deal != null ? SpecField?.GetValue(deal) as DamageSpec : null;
    }

    public override void StartProcess()
    {
        if (!_owner) return;
        Vector2 from = transform.position;
        var side = _owner.transform.localScale.x < 0f ? 1f : -1f; // 유닛은 x 스케일이 음수면 오른쪽을 봄
        var dir = _targetTransform ? (Vector2)_targetTransform.position - from : Vector2.zero;
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : new Vector2(side, 0f);
        var foes = Physics2D.OverlapBoxAll(from + dir * (length * 0.5f), new Vector2(length + width, width), Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg, _owner.TargetLayer)
            .Select(c => c.GetComponentInParent<StaticAICore>()).Where(u => u && u != _owner && !u.IsDead).Distinct().ToList();
        new GameObject("pixelfx-heaven").AddComponent<PixelFxHeavenStage>().Begin(this, _owner, foes, _targetTransform, Mathf.Abs(dir.x) > 0.05f ? Mathf.Sign(dir.x) : side);
    }
}

// 쏜 뒤의 장면. 거리는 시트 px (x는 쏘는 쪽, y는 아래가 +), 시간은 쏜 뒤 초. 스킬 프리팹이 먼저 치워져도 끝까지
[DefaultExecutionOrder(1000)] // 다른 스크립트가 유닛 그림을 정한 뒤에 띄움
public class PixelFxHeavenStage : MonoBehaviour
{
    private const float Px = 0.7f / 32f, Feet = -0.25f;
    private const float Born = 0.28f, Rake = 0.57f, Stoop = 1.25f, Gone = 1.8f; // 매가 나옴, 첫 번째, 두 번째, 사라짐
    private const float Near = 110f, Far = 165f; // 시안에서 두 적이 서 있던 자리. 실제 적의 자리에 맞춰 늘이고 줄임

    // 매가 지나는 길 (30fps, 그림 한 장에 한 점)
    private static readonly int[] PathX = { 17, 21, 28, 37, 48, 61, 73, 86, 100, 116, 136, 157, 173, 186, 199, 209, 217, 223, 227, 230, 230, 226, 221, 216, 210, 203, 195, 187, 179, 167, 143, 115, 98, 84, 70, 60, 52, 44, 37, 31, 28, 26, 24, 23, 22, 21, 20, 20, 20, 20 };
    private static readonly int[] PathY = { -23, -27, -31, -35, -38, -40, -38, -34, -30, -27, -26, -28, -33, -40, -49, -59, -69, -80, -92, -102, -110, -116, -121, -123, -120, -110, -95, -78, -52, -31, -23, -24, -28, -35, -45, -54, -64, -75, -86, -96, -102, -106, -111, -115, -118, -121, -123, -123, -123, -123 };

    private static readonly IDamageSourceProfile Profile = new SimpleDamageSourceProfile("Skill.HeavenStrike", "Skill");

    private class Foe
    {
        public StaticAICore Unit;
        public Transform Visual;
        public Vector2 At; // 시전자 발밑에서 (px)
        public float Hop, HopTime, HopFrom = -9f;
        public int[] Damage; // 쏘는 순간의 공격력으로 정해 둔 몫
    }

    private readonly List<Foe> _foes = new();
    private readonly List<(float at, Action run)> _cues = new();
    private readonly List<(Transform t, Vector3 by)> _moved = new();
    private Dictionary<string, GameObject> _effects;
    private Sprite[] _hawk;
    private Material _flash;
    private DamageSpec _spec;
    private float _knockback, _dir, _t;
    private StaticAICore _me;
    private Vector3 _origin;
    private SpriteRenderer _bird;
    private Vector2 _near, _far; // 매가 덮칠 앞쪽 끝과 뒤쪽 끝

    public void Begin(PixelFxHeaven cfg, StaticAICore owner, List<StaticAICore> foes, Transform aim, float dir)
    {
        // 스킬 프리팹은 먼저 풀로 돌아가므로 값을 옮겨 둠
        (_me, _dir, _hawk, _flash, _spec, _knockback) = (owner, dir, cfg.hawk, cfg.flash, cfg.Spec(), cfg.knockback);
        _effects = cfg.effects.Where(e => e).ToDictionary(e => e.name);
        _origin = owner.transform.position + Vector3.up * Feet;
        foreach (var u in foes)
        {
            var a = u.GetComponentInChildren<Animator>();
            _foes.Add(new Foe { Unit = u, Visual = a ? a.transform : null, At = Local(u.transform.position), Damage = Split(_spec?.Evaluate(owner, u) ?? 0, cfg.shares) });
        }
        var to = aim ? Local(aim.position) : new Vector2(Near, 0f);
        (_near, _far) = Reach(to);

        _bird = new GameObject("pixelfx-hawk").AddComponent<SpriteRenderer>();
        _bird.transform.SetParent(transform, false);
        _bird.transform.localScale = new Vector3(0.7f * dir, 0.7f, 1f);
        (_bird.sortingOrder, _bird.enabled) = (61, false);
        PixelFxFamilyColors.Apply(_bird.gameObject, owner, false, true);

        // 화살은 노린 적 쪽으로 살짝 기울임
        var tilt = Mathf.Clamp(Mathf.Atan2(-_near.y, Mathf.Max(40f, _near.x)) * Mathf.Rad2Deg, -15f, 15f) * dir;
        Play("loose-back", _origin, 3, tilt);
        Play("loose", _origin, 60, tilt);
        PixelFxCameraShake.Play(0.046f, 0.22f);

        foreach (var f in _foes)
        {
            var foe = f;
            Cue(Mathf.Max(0f, (f.At.x - 27f) / 1300f), () => Strike(foe, 0, "pierce", 0f, 0f));
            var u = _foes.Count > 1 ? Mathf.InverseLerp(_near.x, _far.x, f.At.x) : 0.5f;
            Cue(Rake + 0.09f * u, () => Strike(foe, 1, "rake", 9f, 0.36f));
            Cue(Stoop + 0.07f * (1f - u), () => Strike(foe, 2, "stoop", 19f, 0.5f));
        }
        if (_foes.Count > 0)
        {
            Cue(Rake, () => PixelFxCameraShake.Play(0.046f, 0.22f));
            Cue(Stoop, () => PixelFxCameraShake.Play(0.093f, 0.24f));
        }
        Cue(Gone, () => Play("end", World(Along(PathX[^1], PathY[^1])), 61));
        LateUpdate();
    }

    private void OnDestroy() => PutBack();

    private void Update()
    {
        PutBack();
        _t += Time.deltaTime;
        if (_t > Gone + 0.3f) { Destroy(gameObject); return; }
        if (_t < Gone + 0.05f) PixelFxDim.Keep(0.52f);

        // 적이 움직이면 매도 따라감
        foreach (var f in _foes)
            if (f.Unit && f.Unit.gameObject.activeInHierarchy && !f.Unit.IsDead) f.At = Local(f.Unit.transform.position);
        if (_foes.Count > 0)
        {
            var (n, r) = Reach(_near);
            var k = 1f - Mathf.Exp(-Time.deltaTime * 12f);
            (_near, _far) = (Vector2.Lerp(_near, n, k), Vector2.Lerp(_far, r, k));
        }

        for (var i = 0; i < _cues.Count; i++)
        {
            if (_t < _cues[i].at) continue;
            var run = _cues[i].run;
            _cues.RemoveAt(i--);
            run();
        }
    }

    private void LateUpdate()
    {
        var k = Mathf.FloorToInt((_t - Born) * 30f + 0.01f);
        _bird.enabled = k >= 0 && k < _hawk.Length && k < PathX.Length;
        if (_bird.enabled)
        {
            _bird.sprite = _hawk[k];
            _bird.transform.position = World(Along(PathX[k], PathY[k]));
        }
        foreach (var f in _foes) // 덮칠 때마다 그림이 떴다 내려옴 (유닛 위치는 그대로)
        {
            var u = f.HopTime > 0f ? (_t - f.HopFrom) / f.HopTime : 1f;
            if (u <= 0f || u >= 1f || !f.Visual || !f.Unit || f.Unit.IsDead) continue;
            var up = Vector3.up * (4f * f.Hop * u * (1f - u) * Px);
            Move(f.Visual, up);
            var shadow = f.Visual.Find("Shadow");
            if (shadow) Move(shadow, -up);
        }
    }

    private void Strike(Foe f, int step, string effect, float hop, float hopTime)
    {
        if (!f.Unit || !f.Unit.gameObject.activeInHierarchy || f.Unit.IsDead) return;
        var feet = f.Unit.transform.position + Vector3.up * Feet;
        Play(effect + "-back", feet, 3);
        Play(effect, feet, 60);
        if (hopTime > 0f) (f.Hop, f.HopTime, f.HopFrom) = (hop, hopTime, _t);
        PixelFxHitReact.Play(f.Unit.transform, new Vector2(step == 2 ? -_dir : _dir, 0f), 0f, 0.07f, 0.06f, 0.04f, _flash);
        if (!_me || step >= f.Damage.Length) return;
        if (step == 1 && f.Unit.TryGetComponent<Rigidbody2D>(out var rb)) rb.AddForce(new Vector2(_dir * _knockback, 0f), ForceMode2D.Impulse);
        f.Unit.ReceiveDamage(Profile.CreateRequest(_me, f.Unit, f.Damage[step], _spec?.Type ?? DamageType.Physical, _spec?.Flags ?? DamageFlags.None));
    }

    // 반올림해도 합이 총 데미지와 같게 나눔
    private static int[] Split(int total, float[] shares)
    {
        var (sum, done) = (0f, 0);
        return shares.Select(x =>
        {
            sum += x;
            var upTo = Mathf.RoundToInt(total * sum);
            var part = upTo - done;
            done = upTo;
            return part;
        }).ToArray();
    }

    private void Cue(float at, Action run) => _cues.Add((at, run));

    private Vector2 Local(Vector3 world) => new Vector2((world.x - _origin.x) * _dir, _origin.y - world.y - Feet) / Px;
    private Vector3 World(Vector2 p) => _origin + new Vector3(p.x * _dir, -p.y, 0f) * Px;

    // 맞는 적들의 앞쪽 끝과 뒤쪽 끝. 한 명이면 그 앞뒤로 조금 벌림
    private (Vector2, Vector2) Reach(Vector2 alone)
    {
        var live = _foes.Where(f => f.Unit && !f.Unit.IsDead).Select(f => f.At).DefaultIfEmpty(_foes.Count > 0 ? _foes[0].At : alone).ToList();
        var n = live.OrderBy(p => p.x).First();
        var r = live.OrderBy(p => p.x).Last();
        if (r.x - n.x < 40f)
        {
            var mid = (n + r) * 0.5f;
            (n, r) = (mid - new Vector2(20f, 0f), mid + new Vector2(20f, 0f));
        }
        n.x = Mathf.Max(n.x, 40f);
        r.x = Mathf.Max(r.x, n.x + 40f);
        return (n, r);
    }

    // 시안의 자리를 실제 적의 자리로 (앞쪽 끝까지, 두 적 사이, 그 너머)
    private Vector2 Along(float x, float y)
    {
        if (x <= Near) { var u = x / Near; return new Vector2(_near.x * u, y + _near.y * u); }
        if (x >= Far) return new Vector2(_far.x + x - Far, y + _far.y);
        var v = (x - Near) / (Far - Near);
        return new Vector2(Mathf.Lerp(_near.x, _far.x, v), y + Mathf.Lerp(_near.y, _far.y, v));
    }

    private void Play(string effect, Vector3 pos, int order, float angle = 0f)
    {
        if (!_effects.TryGetValue("ski-u-" + effect, out var prefab)) return;
        PixelFxFamilyColors.Apply(PixelFxImpact.Spawn(prefab, pos, 0.7f, _dir, order, 0f, 0f, 1f, angle), _me, false, true);
    }

    private void Move(Transform t, Vector3 by)
    {
        t.position += by;
        _moved.Add((t, by));
    }

    private void PutBack()
    {
        for (var i = _moved.Count - 1; i >= 0; i--)
            if (_moved[i].t) _moved[i].t.position -= _moved[i].by;
        _moved.Clear();
    }
}
