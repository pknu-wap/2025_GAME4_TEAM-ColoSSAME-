using System.Collections.Generic;
using System.Reflection;
using BattleK.Scripts.AI;
using BattleK.Scripts.AI.Attack;
using BattleK.Scripts.AI.Skill.Base.Logic.Ski;
using UnityEngine;

// 판정 프로세서가 없는 투사체(척후병 궁극기 회오리)에 붙임: 나오는 순간 그림만 따로 재생
// 바람 화살을 interval초 간격으로 여러 발, 화살 끝에 작은 회오리가 감겨 날아가며 grow초 동안 커져 땅에 내려앉음
// 회오리마다 닿은 적에게 touch, life초 뒤 그 자리에서 end. 그림은 투사체와 따로 움직여 투사체가 먼저 사라져도 끝까지 나옴
public class PixelFxProjectileFx : MonoBehaviour
{
    public PixelFxStrike.Entry shot, arrow, tornado, touch; // 활 앞 충격파 (시전자 기준), 화살, 회오리, 닿은 적
    public PixelFxStrike.Entry[] end; // 첫 번째는 회오리마다, 나머지는 첫 회오리에서만
    public PixelFxStrike.Hit react; // 닿은 순간 반응
    public Material flashMaterial;

    public float[] sizes = { 1f, 0.85f, 0.9f }; // 회오리마다 크기 (개수)
    public float[] shotSizes = { 0.8f, 0.6f, 0.6f };
    public float interval = 0.45f, grow = 0.8f, speed = 3.5f, life = 2.2f;
    public float bow = 0.3f, arrowHeight = 0.25f; // 시전자 발밑에서 활까지 (앞, 위)
    public float wrap = 0.96f, lead = 0.13f; // 작은 회오리가 화살을 감을 때 발밑을 내리는 높이, 화살 촉을 회오리 앞으로 (크기 1 기준)
    public float endHeight = 0.66f; // 회오리 발밑에서 터지는 자리까지 (크기 1 기준)
    public float touchRange = 0.4f;

    private static readonly FieldInfo DirField =
        typeof(ProjectileBase).GetField("_direction", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo TornadoOwner =
        typeof(TornadoHitLogic).GetField("_owner", BindingFlags.NonPublic | BindingFlags.Instance);

    private bool _started;

    private void OnEnable() => _started = false; // 풀에서 다시 나올 때

    // 방향과 시전자는 생성 직후 Init에서 들어오므로 첫 LateUpdate에서
    private void LateUpdate()
    {
        if (_started) return;
        _started = true;
        var dir = FindDir();
        var owner = FindOwner(dir.x < 0f ? -1f : 1f);
        new GameObject("pixelfx-volley").AddComponent<Volley>().Begin(this, owner, dir);
    }

    private Vector2 FindDir()
    {
        if (TryGetComponent<ProjectileBase>(out var move) && DirField?.GetValue(move) is Vector2 d && d.sqrMagnitude > 0.0001f)
            return d.normalized;
        return new Vector2(transform.lossyScale.x < 0f ? -1f : 1f, 0f);
    }

    // TornadoHitLogic에 시전자가 들어와 있으면 그것, 아니면 나온 자리 뒤쪽(시전자 앞에서 생기므로)의 가장 가까운 유닛
    private StaticAICore FindOwner(float side)
    {
        if (TryGetComponent<TornadoHitLogic>(out var hit) && TornadoOwner?.GetValue(hit) is StaticAICore o && o) return o;
        StaticAICore best = null;
        var bestD = 2f;
        foreach (var ai in FindObjectsOfType<StaticAICore>())
        {
            var to = ai.transform.position - transform.position;
            if (to.x * side > 0.05f) continue;
            var d = to.magnitude;
            if (d < bestD) (best, bestD) = (ai, d);
        }
        return best;
    }

    // 실제 재생 (투사체가 풀로 돌아가도 남도록 따로 만든 오브젝트)
    private class Volley : MonoBehaviour
    {
        private class Shot
        {
            public float at, size;
            public bool fired, done;
            public GameObject arrow, tornado;
            public Vector3 feet;
            public readonly HashSet<StaticAICore> touched = new();
        }

        private PixelFxProjectileFx _cfg;
        private StaticAICore _owner;
        private Vector2 _dir;
        private float _side, _start;
        private Vector3 _bow;
        private readonly List<Shot> _shots = new();
        private readonly List<StaticAICore> _enemies = new();

        public void Begin(PixelFxProjectileFx cfg, StaticAICore owner, Vector2 dir)
        {
            _cfg = cfg;
            _owner = owner;
            _dir = dir;
            _side = dir.x < 0f ? -1f : 1f;
            _start = Time.time;
            var origin = owner ? owner.transform.position : cfg.transform.position;
            _bow = origin + new Vector3(cfg.bow * _side, -0.25f, 0f); // 활 아래 발밑 높이
            for (var i = 0; i < cfg.sizes.Length; i++) _shots.Add(new Shot { at = i * cfg.interval, size = cfg.sizes[i] });
            foreach (var ai in FindObjectsOfType<StaticAICore>())
                if (ai != owner && (!owner || ((1 << ai.gameObject.layer) & owner.TargetLayer) != 0)) _enemies.Add(ai);
        }

        private void Update()
        {
            if (!_cfg) { Destroy(gameObject); return; }
            var t = Time.time - _start;
            var left = false;
            for (var i = 0; i < _shots.Count; i++)
            {
                var s = _shots[i];
                if (s.done) continue;
                left = true;
                var a = t - s.at;
                if (a < 0f) continue;
                if (!s.fired) Fire(s, i);
                if (a >= _cfg.life) { End(s, i); continue; }
                Move(s, a);
                Touch(s, a);
            }
            if (!left) Destroy(gameObject);
        }

        private void Fire(Shot s, int i)
        {
            s.fired = true;
            if (_cfg.shot != null && _cfg.shot.effect)
            {
                var k = i < _cfg.shotSizes.Length ? _cfg.shotSizes[i] : 0.6f;
                var from = (_owner ? _owner.transform.position : _bow) + new Vector3(_cfg.shot.offset.x * _side, _cfg.shot.offset.y, 0f);
                PixelFxImpact.Spawn(_cfg.shot.effect, from, _cfg.shot.scale * k, _side, _cfg.shot.sortingOrder, 0f, 0f);
            }
            if (_cfg.arrow != null && _cfg.arrow.effect)
                s.arrow = PixelFxImpact.Spawn(_cfg.arrow.effect, _bow, _cfg.arrow.scale, _side, _cfg.arrow.sortingOrder, _cfg.grow, _cfg.grow * 0.6f);
            if (_cfg.tornado != null && _cfg.tornado.effect)
            {
                s.tornado = PixelFxImpact.Spawn(_cfg.tornado.effect, _bow, _cfg.tornado.scale, _side, _cfg.tornado.sortingOrder, 0f, 0f);
                if (s.tornado.TryGetComponent<Animator>(out var anim)) anim.Update(i * 0.6f); // 셋이 같은 모양으로 돌지 않게
            }
        }

        // 화살 높이에서 작게 감겨 있다가 커지며 땅으로
        private void Move(Shot s, float a)
        {
            var g = Mathf.Clamp01(a / _cfg.grow);
            var e = g * g * (3f - 2f * g);
            var k = s.size * (0.12f + 0.88f * e);
            var ground = _bow + (Vector3)(_dir * (_cfg.speed * a));
            var tip = ground + Vector3.up * _cfg.arrowHeight;
            s.feet = ground;
            var feet = Vector3.Lerp(tip + Vector3.down * (_cfg.wrap * k), ground, e);
            if (s.tornado)
            {
                s.tornado.transform.position = feet - new Vector3(_cfg.lead * k * _side, 0f, 0f);
                s.tornado.transform.localScale = new Vector3(_cfg.tornado.scale * k * _side, _cfg.tornado.scale * k, 1f);
            }
            if (s.arrow) s.arrow.transform.position = tip + new Vector3(_cfg.lead * _side, 0f, 0f);
        }

        private void Touch(Shot s, float a)
        {
            if (a < _cfg.grow * 0.3f) return;
            foreach (var ai in _enemies)
            {
                if (!ai || ai.IsDead || s.touched.Contains(ai)) continue;
                var d = ai.transform.position + Vector3.down * 0.25f - s.feet;
                if (Mathf.Abs(d.x) > _cfg.touchRange * s.size || Mathf.Abs(d.y) > 0.6f) continue;
                s.touched.Add(ai);
                if (_cfg.touch != null && _cfg.touch.effect) PixelFxStrike.Spawn(_cfg.touch, ai.transform.position, _side, 0f);
                var r = _cfg.react;
                if (r != null && (r.flash > 0f || r.freeze > 0f || r.push > 0f))
                    PixelFxHitReact.Play(ai.transform, new Vector2(_side, 0f), 0f, r.flash, r.freeze, r.push, _cfg.flashMaterial);
            }
        }

        private void End(Shot s, int i)
        {
            s.done = true;
            if (s.tornado) Destroy(s.tornado);
            if (s.arrow) Destroy(s.arrow);
            if (_cfg.end == null) return;
            var at = s.feet + Vector3.up * (_cfg.endHeight * s.size);
            for (var j = 0; j < _cfg.end.Length; j++)
            {
                var e = _cfg.end[j];
                if (!e.effect || (j > 0 && i > 0)) continue;
                PixelFxImpact.Spawn(e.effect, at, e.scale * s.size, _side, e.sortingOrder, e.lifetime, e.fade);
            }
        }

        private void OnDestroy()
        {
            foreach (var s in _shots)
            {
                if (s.tornado) Destroy(s.tornado);
                if (s.arrow) Destroy(s.arrow);
            }
        }
    }
}
