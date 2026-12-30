using System.Collections.Generic;
using System.Reflection;
using BattleK.Scripts.AI;
using BattleK.Scripts.AI.Skill.Base.Logic.LogicBase;
using UnityEngine;

// 스킬 프리팹에 붙임: 나온 뒤 delay초부터 interval초마다 시전자 모습을 그대로 복사해 색을 입힌 잔상을 남김 (fade초 동안 사라짐)
// 투사체가 먼저 없어져도 끝까지 남도록 따로 만든 오브젝트가 찍음
// 판정 프로세서가 없으면 붙어 있는 유닛이 시전자 (SkillSO BackStepPrefab)
public class PixelFxAfterimage : MonoBehaviour
{
    public int count = 4;
    public float delay = 0.03f, interval = 0.05f, fade = 0.3f;
    public Color tint = new(0.45f, 1f, 0.62f, 0.55f); // 원래 색에 곱함, a는 처음 투명도

    public bool family; // 켜면 색은 시전자 가문의 밝은 색 (tint는 투명도만)

    private static readonly FieldInfo OwnerField =
        typeof(LogicProcessor).GetField("_owner", BindingFlags.NonPublic | BindingFlags.Instance);

    private bool _started;

    private void OnEnable() => _started = false; // 풀에서 다시 나올 때

    // 시전자는 생성 직후 Initialize에서 들어오므로 첫 LateUpdate에서
    private void LateUpdate()
    {
        if (_started) return;
        _started = true;
        Component owner = null;
        if (TryGetComponent<LogicProcessor>(out var logic)) owner = OwnerField?.GetValue(logic) as Component;
        else owner = GetComponentInParent<StaticAICore>();
        if (!owner) return;
        new GameObject("pixelfx-afterimage").AddComponent<Stamper>().Begin(this, owner.transform);
    }

    private class Stamper : MonoBehaviour
    {
        private Transform _owner;
        private int _left;
        private float _next, _interval, _fade;
        private Color _tint;

        public void Begin(PixelFxAfterimage cfg, Transform owner)
        {
            _owner = owner;
            _left = cfg.count;
            _next = Time.time + cfg.delay;
            _interval = cfg.interval;
            _fade = cfg.fade;
            _tint = cfg.tint;
            if (!cfg.family) return;
            var light = PixelFxFamilyColors.LightOf(owner);
            _tint = new Color(light.r, light.g, light.b, _tint.a);
        }

        private void Update()
        {
            if (_left <= 0 || !_owner || !_owner.gameObject.activeInHierarchy) { Destroy(gameObject); return; }
            if (Time.time < _next) return;
            _next += _interval;
            _left--;
            Stamp();
        }

        private void Stamp()
        {
            var ghost = new GameObject("pixelfx-ghost");
            var parts = new List<SpriteRenderer>();
            foreach (var sr in _owner.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!sr.enabled || !sr.sprite || sr.color.a <= 0.01f) continue;
                var go = new GameObject(sr.name);
                go.transform.SetParent(ghost.transform, false);
                go.transform.SetPositionAndRotation(sr.transform.position, sr.transform.rotation);
                go.transform.localScale = sr.transform.lossyScale;
                var copy = go.AddComponent<SpriteRenderer>();
                copy.sprite = sr.sprite;
                copy.flipX = sr.flipX;
                copy.flipY = sr.flipY;
                copy.sortingLayerID = sr.sortingLayerID;
                copy.sortingOrder = sr.sortingOrder;
                copy.sharedMaterial = sr.sharedMaterial;
                var c = sr.color;
                copy.color = new Color(c.r * _tint.r, c.g * _tint.g, c.b * _tint.b, c.a * _tint.a);
                parts.Add(copy);
            }
            ghost.AddComponent<Fade>().Begin(parts, _fade);
        }
    }

    private class Fade : MonoBehaviour
    {
        private List<SpriteRenderer> _parts;
        private float[] _alpha;
        private float _time, _age;

        public void Begin(List<SpriteRenderer> parts, float time)
        {
            _parts = parts;
            _time = Mathf.Max(0.01f, time);
            _alpha = new float[parts.Count];
            for (var i = 0; i < parts.Count; i++) _alpha[i] = parts[i].color.a;
            Destroy(gameObject, _time);
        }

        private void Update()
        {
            _age += Time.deltaTime;
            var k = Mathf.Clamp01(1f - _age / _time);
            for (var i = 0; i < _parts.Count; i++)
            {
                if (!_parts[i]) continue;
                var c = _parts[i].color;
                c.a = _alpha[i] * k;
                _parts[i].color = c;
            }
        }
    }
}
