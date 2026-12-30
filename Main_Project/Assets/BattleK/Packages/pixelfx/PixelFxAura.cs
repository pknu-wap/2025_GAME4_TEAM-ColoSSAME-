using System.Collections.Generic;
using System.Reflection;
using BattleK.Scripts.AI;
using BattleK.Scripts.AI.Skill.Base.Logic.LogicBase;
using UnityEngine;

// 버프를 받은 아군마다 몸을 감고 도는 그림 (앞뒤 두 장). 버프가 끝날 때 같이 사라짐
public class PixelFxAura : MonoBehaviour
{
    public GameObject front, back; // 반복 그림
    public float scale = 0.7f;
    public float start = 2f;       // 스킬이 나온 뒤 보이기 시작 (초)
    public float end = 5f;         // 버프가 끝나는 시점 (초)
    public float fadeIn = 0.4f, fadeOut = 0.4f;
    [Range(0f, 1f)] public float alpha = 0.9f;

    private static readonly FieldInfo OwnerField =
        typeof(LogicProcessor).GetField("_owner", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly Dictionary<Transform, Wrap> Shown = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetShown() => Shown.Clear();

    private bool _played;

    private void OnEnable() => _played = false; // 풀에서 다시 나올 때

    private void LateUpdate()
    {
        if (_played) return;
        _played = true;
        var owner = TryGetComponent<LogicProcessor>(out var logic) ? OwnerField?.GetValue(logic) as StaticAICore : null;
        if (!owner) return;
        var tint = PixelFxFamilyColors.MaterialOf(owner, false, true);
        foreach (var unit in FindObjectsOfType<StaticAICore>())
        {
            if (unit.gameObject.layer != owner.gameObject.layer || unit.IsDead) continue;
            // 이미 감고 있으면 겹치지 않게 시간만 늘림
            if (Shown.TryGetValue(unit.transform, out var old) && old) { old.Extend(end); continue; }
            var wrap = new GameObject("pixelfx-aura").AddComponent<Wrap>();
            Shown[unit.transform] = wrap;
            wrap.Begin(this, unit, tint);
        }
    }

    public class Wrap : MonoBehaviour
    {
        private StaticAICore _unit;
        private SpriteRenderer[] _art;
        private float _t, _start, _end, _in, _out, _alpha;

        public void Begin(PixelFxAura cfg, StaticAICore unit, Material tint)
        {
            (_unit, _start, _end, _in, _out, _alpha) = (unit, cfg.start, cfg.end, cfg.fadeIn, cfg.fadeOut, cfg.alpha);
            var phase = Random.value; // 아군마다 다른 박자로
            var list = new List<SpriteRenderer>();
            foreach (var (prefab, order) in new[] { (cfg.front, 60), (cfg.back, 3) })
            {
                if (!prefab) continue;
                var fx = PixelFxImpact.Spawn(prefab, transform.position, cfg.scale, 1f, order, 0f, 0f);
                fx.transform.SetParent(transform, false);
                fx.transform.localPosition = Vector3.zero;
                PixelFxFamilyColors.Paint(fx, tint);
                if (fx.TryGetComponent<Animator>(out var anim)) anim.Play(0, 0, phase);
                list.AddRange(fx.GetComponentsInChildren<SpriteRenderer>());
            }
            _art = list.ToArray();
            LateUpdate();
        }

        public void Extend(float more) => _end = Mathf.Max(_end, _t + more);

        private void Update()
        {
            _t += Time.deltaTime;
            if (_t >= _end || !_unit || _unit.IsDead || !_unit.gameObject.activeInHierarchy) Destroy(gameObject);
        }

        private void LateUpdate()
        {
            if (!_unit) return;
            transform.position = _unit.transform.position + new Vector3(0f, -0.25f, 0f); // 발밑
            var a = _alpha * Mathf.Clamp01((_t - _start) / _in) * Mathf.Clamp01((_end - _t) / _out);
            foreach (var sr in _art) sr.color = new Color(1f, 1f, 1f, a);
        }
    }
}
