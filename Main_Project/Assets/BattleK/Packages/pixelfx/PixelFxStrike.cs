using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BattleK.Scripts.AI;
using BattleK.Scripts.AI.Skill.Base.Logic.LogicBase;
using BattleK.Scripts.Combat.Damage;
using BattleK.Scripts.Manager;
using UnityEngine;

// 근접 평타: 상대 위치에 나온 순간 베기, 타격 이펙트를 띄움 (시전자에서 상대 쪽을 보게)
public class PixelFxStrike : MonoBehaviour
{
    [System.Serializable]
    public class Entry
    {
        public GameObject effect;
        public bool fromOwner;      // 켜면 시전자 발밑 기준 (무기 쪽), 끄면 상대 발밑 기준
        public Vector2 offset;      // 기준점에서 (x는 상대 쪽 방향, 월드)
        public float scale = 0.25f;
        public float delay;
        public float lifetime;      // 0이면 이펙트 길이대로
        public float fade;
        public float speed = 1f;    // 재생 속도
        public int sortingOrder = 60;
        public float maxTilt = -1f; // 0 이상이면 이 이펙트만 이 각도까지 기울임 (-1이면 컴포넌트 값)
        public float skip;          // 이펙트 앞부분을 이만큼 건너뛰고 시작 (초)
        public float fly;           // 0보다 크면 시전자 쪽에서 상대 발밑 쪽으로 이만큼 걸려 날아감 (초)
        public bool family;         // 켜면 시전자 가문 색으로 칠함 (PixelFxFamilyColors)
        public bool familyBig;      // 넓은 그림용 가문 색으로 (검투사 궁극기)
        public bool familyBow;      // 궁수 스킬용 가문 색으로
        public float once;          // 0보다 크면 같은 시전자가 이 시간 안에 다시 띄우지 않음 (여러 발 중 첫 발에만)
        public bool atTarget;       // 켜면 스킬 대상(아군 포함) 발밑 기준
        public bool allies;         // 켜면 시전자 편 전원 발밑에 하나씩
        public bool notSelf;        // allies일 때 시전자는 뺌
        public bool follow;         // 켜면 기준이 된 유닛을 따라다님
        public bool flip;           // 켜면 좌우를 뒤집어 반대쪽에서 (offset x도 반대로)
        public string[] onlyFor;    // 비어 있지 않으면 시전자 가문이 이 중 하나일 때만
        public string[] skipFor;    // 시전자 가문이 이 중 하나면 안 띄움 (가문 그림이 따로 있을 때)
        public float grow;          // 0보다 크면 이만큼 걸려 점에서 커짐 (블랙홀)
        public float shrink;        // 0보다 크면 lifetime이 끝나기 전 이만큼 동안 기준점으로 빨려들며 작아짐
        public float growCenter;    // 커지는 중심의 높이 (기준점 위, 다 컸을 때 월드)
        public Vector2 span;        // x가 0보다 크면 기준점에서 이만큼(시트 px, 아래가 +y) 떨어진 끝점이 상대에 닿게 늘이고 돌림 (번개 줄기)
        public float spanHeight;    // 끝점이 닿을 상대 높이 (유닛 기준점 위, 월드)
        public float arc;           // fly와 같이 쓰면 이만큼 위로 포물선을 그리며 상대를 따라가 spanHeight 높이에 떨어짐 (월드)
        public float followFor;     // 0보다 크면 이만큼만 따라다니고 그 자리에 남음 (땅에 꽂히는 것)
        public float aim;           // 0보다 크면 fly로 나는 방향을 바라봄. 그림이 이미 아래로 기울어진 각도 (도)
    }

    // 시전자 가문에 맞는 그림인지
    public static bool Allowed(Entry e, string family)
    {
        if (e.onlyFor != null && e.onlyFor.Length > 0 && !PixelFxFamilyColors.Has(e.onlyFor, family)) return false;
        return !PixelFxFamilyColors.Has(e.skipFor, family);
    }

    // 맞는 반응 (PixelFxHitReact). time은 이펙트 시작부터, push는 월드 거리
    [System.Serializable]
    public class Hit
    {
        public float time;
        public float flash = 0.06f;
        public float freeze = 0.12f;
        public float push = 0.035f;
        public string[] onlyFor; // 비어 있지 않으면 시전자 가문이 이 중 하나일 때만 (가문마다 맞는 시점이 다를 때)
    }

    private static readonly Dictionary<(Object, Object), float> Shown = new();

    // 이 시전자가 gap초 안에 처음 쓰는 것인지 (여러 발 쏘는 스킬에서 첫 발만)
    public static bool First(Object owner, Object what, float gap)
    {
        if (!owner) return true;
        var key = (owner, what);
        if (Shown.TryGetValue(key, out var at) && Time.time >= at && Time.time - at < gap) return false;
        Shown[key] = Time.time;
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetShown() => Shown.Clear();

    private static bool Allowed(Hit h, string family) =>
        h.onlyFor == null || h.onlyFor.Length == 0 || PixelFxFamilyColors.Has(h.onlyFor, family);

    public Entry[] effects;
    public Entry[] onHit; // reactAll일 때 맞은 상대마다 맞는 순간에 띄움
    public Hit[] hits;
    public Material flashMaterial;
    public float maxTilt = 45f; // 대각선 상대 쪽으로 기울이는 최대 각도

    private static readonly FieldInfo OwnerField =
        typeof(LogicProcessor).GetField("_owner", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo TargetField =
        typeof(LogicProcessor).GetField("_targetTransform", BindingFlags.NonPublic | BindingFlags.Instance);

    public bool reactAll; // 켜면 실제로 맞은 상대 전원에게 반응 (범위 스킬). 끄면 대상 한 명만

    private LogicProcessor _logic;
    private bool _played;
    private float _enabledAt;
    private CombatEvents _events;
    private readonly HashSet<StaticAICore> _reacted = new();

    private void OnEnable() // 풀에서 다시 나올 때
    {
        _played = false;
        _enabledAt = Time.time;
        _reacted.Clear();
        // 생기자마자(StartProcess) 맞히므로 미리 구독
        if (reactAll && _events == null && AI_Manager.Instance && AI_Manager.Instance.Combat != null)
        {
            _events = AI_Manager.Instance.Combat.Events;
            _events.Damaged += OnDamaged;
        }
    }

    private void OnDisable()
    {
        if (_events != null) _events.Damaged -= OnDamaged;
        _events = null;
    }

    private void OnDamaged(DamageResult r)
    {
        if (hits == null || !r.Target || r.Evaded) return;
        if (!_logic) _logic = GetComponent<LogicProcessor>();
        var owner = _logic && OwnerField != null ? OwnerField.GetValue(_logic) as StaticAICore : null;
        if (!owner || r.Attacker != owner || !_reacted.Add(r.Target)) return;

        // 데미지는 먼저 들어가도 반응은 그림에서 베는 순간에
        var to = (Vector2)(r.Target.transform.position - owner.transform.position);
        var push = to.sqrMagnitude > 0.0001f ? to.normalized : Vector2.right;
        var age = Time.time - _enabledAt;
        var hitFamily = PixelFxFamilyColors.FxKeyOf(owner);
        foreach (var h in hits)
            if (Allowed(h, hitFamily)) PixelFxHitReact.Play(r.Target.transform, push, Mathf.Max(0f, h.time - age), h.flash, h.freeze, h.push, flashMaterial);

        if (onHit == null || onHit.Length == 0) return;
        var wait = hits.Length > 0 ? Mathf.Max(0f, hits[0].time - age) : 0f;
        var dir = push.x < 0f ? -1f : 1f;
        var family = PixelFxFamilyColors.FxKeyOf(owner);
        foreach (var e in onHit)
        {
            if (!e.effect || !Allowed(e, family)) continue;
            var at = e.fromOwner ? owner.transform : r.Target.transform;
            if (wait + e.delay <= 0f) Spawn(e, at.position, dir, 0f, null, owner);
            else Later.StartCoroutine(SpawnAt(e, at, wait + e.delay, dir, owner));
        }
    }

    // 맞는 반응과 같이 나오게, 그때의 위치에서
    private static IEnumerator SpawnAt(Entry e, Transform at, float wait, float dir, Component owner)
    {
        if (wait > 0f) yield return new WaitForSeconds(wait);
        if (at) Spawn(e, at.position, dir, 0f, null, owner);
    }

    // 시전자는 생성 직후 Initialize에서 들어오므로 첫 LateUpdate에서 재생
    private void LateUpdate()
    {
        if (_played) return;
        _played = true;
        if (effects == null) return;

        if (!_logic) _logic = GetComponent<LogicProcessor>();
        var owner = _logic && OwnerField != null ? OwnerField.GetValue(_logic) as Component : null;
        var target = transform.position;
        var self = owner ? owner.transform.position : target;
        var victim = _logic && TargetField != null ? TargetField.GetValue(_logic) as Transform : null;

        // 상대 쪽으로 기울이되 옆으로 휘두르는 모션과 너무 어긋나지 않게 maxTilt까지만
        // 스킬은 시전자 자리에서 생기므로 방향은 상대 기준
        var to = (Vector2)((victim ? victim.position : target) - self);
        var dir = to.x < 0f ? -1f : 1f;
        // 상대가 없거나 같은 자리(자기 버프, 순간이동)면 시전자가 보는 쪽 (유닛은 x 스케일이 음수면 오른쪽을 봄)
        if (Mathf.Abs(to.x) < 0.01f && owner) dir = owner.transform.localScale.x < 0f ? 1f : -1f;
        var aim = to.sqrMagnitude > 0.0001f ? Mathf.Atan2(to.y, Mathf.Abs(to.x)) * Mathf.Rad2Deg : 0f;
        var family = PixelFxFamilyColors.FxKeyOf(owner);

        foreach (var e in effects)
        {
            if (!e.effect || !Allowed(e, family)) continue;
            if (e.once > 0f && !First(owner, e.effect, e.once)) continue;
            var limit = e.maxTilt >= 0f ? e.maxTilt : maxTilt;
            var tilt = Mathf.Clamp(aim, -limit, limit);
            var dest = victim ? victim.position : target;
            if (e.allies)
            {
                foreach (var ally in Allies(owner))
                    if (!e.notSelf || ally != owner) SpawnOn(e, ally.transform, dir, owner);
                continue;
            }
            // 대상에 붙이거나, 시전자를 따라다니는 것만 유닛 기준 (나머지는 예전처럼 위치 기준)
            var anchor = e.atTarget ? victim : e.follow && e.fromOwner && owner ? owner.transform : null;
            if (anchor) { SpawnOn(e, anchor, dir, owner); continue; }
            var origin = e.fromOwner ? self : target;
            if (e.delay > 0f) { Later.StartCoroutine(SpawnLater(e, origin, dir, tilt, dest, owner, victim)); continue; }
            Chase(Spawn(e, origin, dir, tilt, dest, owner), e, victim);
        }

        if (reactAll || hits == null || hits.Length == 0) return;
        var push = to.sqrMagnitude > 0.0001f ? to.normalized : new Vector2(dir, 0f);
        foreach (var h in hits)
            if (Allowed(h, family)) PixelFxHitReact.Play(victim, push, h.time, h.flash, h.freeze, h.push, flashMaterial);
    }

    // 유닛 발밑에 (follow면 따라다니게)
    private void SpawnOn(Entry e, Transform at, float dir, Component owner)
    {
        if (e.delay > 0f) Later.StartCoroutine(SpawnOnLater(e, at, dir, owner));
        else SpawnOnNow(e, at, dir, owner);
    }

    private static IEnumerator SpawnOnLater(Entry e, Transform at, float dir, Component owner)
    {
        yield return new WaitForSeconds(e.delay);
        if (at && at.gameObject.activeInHierarchy) SpawnOnNow(e, at, dir, owner);
    }

    private static void SpawnOnNow(Entry e, Transform at, float dir, Component owner)
    {
        var fx = Spawn(e, at.position, dir, 0f, null, owner);
        if (!e.follow || !fx) return;
        var follow = fx.AddComponent<Follow>();
        follow.target = at;
        follow.offset = fx.transform.position - at.position;
        follow.time = e.followFor;
    }

    // 시전자와 같은 편(레이어)의 살아 있는 유닛 (AllAllyProcessor와 같은 기준)
    private static List<StaticAICore> Allies(Component owner)
    {
        var list = new List<StaticAICore>();
        if (!owner) return list;
        foreach (var unit in FindObjectsOfType<StaticAICore>())
            if (unit.gameObject.layer == owner.gameObject.layer && !unit.IsDead) list.Add(unit);
        return list;
    }

    // 시트의 기준점->끝점(span)이 from->to가 되게: 길이 방향으로만 늘리고 돌림 (시트 1px = scale/32 월드)
    private static void Stretch(Transform fx, Entry e, Vector3 from, Vector3 to)
    {
        var v = (Vector2)(to - from);
        var d = v.x < 0f ? -1f : 1f;
        var px = e.scale / 32f;
        var sy = -e.span.y * px;
        var k = Mathf.Sqrt(Mathf.Max(0.0001f, v.sqrMagnitude - sy * sy)) / (e.span.x * px);
        var rot = Mathf.Atan2(v.y, v.x) - Mathf.Atan2(sy, d * e.span.x * px * k);
        fx.SetPositionAndRotation(from, Quaternion.Euler(0f, 0f, rot * Mathf.Rad2Deg));
        fx.localScale = new Vector3(e.scale * d * k, e.scale, 1f);
    }

    // 늦게 띄우는 이펙트는 스킬 프리팹이 아니라 따로 둔 오브젝트에서 기다림
    // (스킬 프리팹은 ActiveTime이 지나면 풀로 돌아가며 꺼져서, 그 위의 코루틴도 같이 멈춤)
    private class Runner : MonoBehaviour { }
    private static Runner _runner;
    internal static MonoBehaviour Later
    {
        get
        {
            if (_runner) return _runner;
            var go = new GameObject("PixelFxStrike.Later") { hideFlags = HideFlags.HideAndDontSave };
            if (Application.isPlaying) DontDestroyOnLoad(go);
            return _runner = go.AddComponent<Runner>();
        }
    }

    private static IEnumerator SpawnLater(Entry e, Vector3 origin, float dir, float tilt, Vector3 dest, Component owner, Transform victim)
    {
        yield return new WaitForSeconds(e.delay);
        Chase(Spawn(e, origin, dir, tilt, victim ? victim.position : dest, owner), e, victim);
    }

    // 포물선으로 던진 것은 움직이는 상대를 따라감
    private static void Chase(GameObject fx, Entry e, Transform victim)
    {
        if (e.arc > 0f && fx.TryGetComponent<Fly>(out var fly)) fly.target = victim;
    }

    public static GameObject Spawn(Entry e, Vector3 origin, float dir, float tilt, Vector3? dest = null, Component owner = null)
    {
        if (e.flip) dir = -dir;
        // 좌우 반전된 그림은 반대로 돌려야 같은 쪽으로 기울어짐
        var angle = tilt * dir;
        var pos = origin + Quaternion.Euler(0f, 0f, angle) * new Vector3(e.offset.x * dir, e.offset.y, 0f);
        var fx = PixelFxImpact.Spawn(e.effect, pos, e.scale, dir, e.sortingOrder, e.lifetime, e.fade, e.speed, angle);
        if (e.skip > 0f && fx.TryGetComponent<Animator>(out var anim)) anim.Update(e.skip / Mathf.Max(0.01f, e.speed));
        if (e.family) PixelFxFamilyColors.Apply(fx, owner, e.familyBig, e.familyBow);
        if (e.grow > 0f || e.shrink > 0f)
        {
            var grow = fx.AddComponent<Grow>();
            grow.time = e.grow;
            grow.shrink = e.shrink;
            grow.life = e.lifetime;
            grow.center = new Vector3(0f, e.growCenter, 0f);
        }
        if (e.span.x > 0f && dest.HasValue) Stretch(fx.transform, e, pos, dest.Value + new Vector3(0f, e.spanHeight, 0f));
        if (e.fly > 0f && dest.HasValue)
        {
            var fly = fx.AddComponent<Fly>();
            fly.from = pos;
            fly.height = e.arc > 0f ? e.spanHeight : e.offset.y;
            fly.to = dest.Value;
            fly.time = e.fly;
            fly.arc = e.arc;
            if (e.aim > 0f)
            {
                var v = dest.Value + Vector3.up * fly.height - pos;
                fx.transform.rotation = Quaternion.Euler(0f, 0f, (Mathf.Atan2(v.y, Mathf.Abs(v.x)) * Mathf.Rad2Deg + e.aim) * dir);
            }
        }
        return fx;
    }

    // 붙은 유닛을 따라다님 (유닛이 사라지면 그 자리에 머묾)
    public class Follow : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset;
        public float time; // 0보다 크면 이만큼만
        private float _t;

        private void LateUpdate()
        {
            _t += Time.deltaTime;
            if (time > 0f && _t > time) return;
            if (target && target.gameObject.activeInHierarchy) transform.position = target.position + offset;
        }
    }

    // 중심의 한 점에서 천천히 커짐 (빠르게 시작해서 느려짐). shrink가 있으면 끝에 다시 작아짐
    public class Grow : MonoBehaviour
    {
        public float time = 1f;
        public float shrink, life;
        public Vector3 center; // 기준점에서 중심까지 (다 컸을 때)
        private Vector3 _scale, _pos;
        private float _t;

        private void Start()
        {
            _scale = transform.localScale;
            _pos = transform.position;
            Apply();
        }

        private void Update()
        {
            _t += Time.deltaTime;
            Apply();
        }

        private void Apply()
        {
            var k = time > 0f ? 1f - Mathf.Pow(1f - Mathf.Clamp01(_t / time), 2f) : 1f;
            if (shrink > 0f && life > 0f) k = Mathf.Min(k, Mathf.Clamp01((life - _t) / shrink));
            var s = 0.08f + 0.92f * k;
            transform.localScale = _scale * s;
            transform.position = _pos + center * (1f - s); // 중심은 제자리
        }
    }

    // 시전자 앞에서 상대 쪽으로 날아감 (도착하면 그 자리에 머묾)
    public class Fly : MonoBehaviour
    {
        public Vector3 from, to;
        public float time, height, arc;
        public Transform target; // 있으면 날아가는 동안 움직인 만큼 따라감
        private float _t;

        private void Update()
        {
            _t += Time.deltaTime;
            if (target && target.gameObject.activeInHierarchy) to = target.position;
            var k = Mathf.Clamp01(_t / time);
            transform.position = Vector3.Lerp(from, to + Vector3.up * height, k) + Vector3.up * (4f * arc * k * (1f - k));
        }
    }
}
