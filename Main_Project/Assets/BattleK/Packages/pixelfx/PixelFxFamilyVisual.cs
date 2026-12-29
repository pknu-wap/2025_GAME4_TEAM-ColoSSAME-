using System.Reflection;
using BattleK.Scripts.AI.Skill.Base.Logic.LogicBase;
using UnityEngine;

// 투사체 그림, 타격 이펙트, 시전 이펙트를 시전자 가문 것으로 바꿈 (표에 없는 가문은 기본 그대로)
// PixelFxDescend가 첫 LateUpdate에 시전 이펙트를 띄우므로 그보다 먼저
[DefaultExecutionOrder(-10)]
public class PixelFxFamilyVisual : MonoBehaviour
{
    [System.Serializable]
    public class Variant
    {
        public string family;
        public RuntimeAnimatorController controller; // 날아가는 그림
        public Sprite sprite;                        // 첫 프레임
        public GameObject impact;
        public float impactScale = 0.7f, impactHeight, impactLifetime, impactFade, impactSkip;
        public GameObject cast; // 없으면 시전 이펙트 안 띄움
        public float castScale = 0.7f;
        public float visualScale = 1f; // 날아가는 그림 크기 (기본 그림의 몇 배)
        public float arc;              // 포물선 높이 (날아갈 거리의 몇 배, 0이면 직선)
        public GameObject extra;       // 맞을 때 같이 띄울 이펙트
        public float extraScale = 0.7f, extraHeight;
        public bool tint;              // 켜면 시전자 가문 색으로 칠함 (훈련병 공용)
    }

    public Animator visual;
    public Variant[] variants;

    private static readonly FieldInfo OwnerField =
        typeof(LogicProcessor).GetField("_owner", BindingFlags.NonPublic | BindingFlags.Instance);

    private PixelFxImpact _impact;
    private PixelFxDescend _descend;
    private RuntimeAnimatorController _controller;
    private Sprite _sprite;
    private Material _material;
    private GameObject _impactFx, _castFx;
    private float _impactScale, _impactHeight, _impactLifetime, _impactFade, _impactSkip, _castScale;
    private bool _saved, _picked;

    private void OnEnable() // 풀에서 다시 나올 때 기본으로 되돌림
    {
        _impact = GetComponent<PixelFxImpact>();
        _descend = GetComponent<PixelFxDescend>();
        if (!_saved) Save();
        else Restore();
        _picked = false;
    }

    // 시전자는 생성 직후 Initialize에서 들어오므로 첫 LateUpdate에서
    private void LateUpdate()
    {
        if (_picked) return;
        _picked = true;
        var owner = TryGetComponent<LogicProcessor>(out var logic) && OwnerField != null ? OwnerField.GetValue(logic) as Component : null;
        var family = PixelFxFamilyColors.FxKeyOf(owner);
        var v = variants == null || family == null ? null
            : System.Array.Find(variants, x => string.Equals(x.family, family, System.StringComparison.OrdinalIgnoreCase));
        if (v != null) Apply(v, v.tint ? PixelFxFamilyColors.MaterialOf(owner) : null);
    }

    private void Apply(Variant v, Material tint)
    {
        if (visual && v.controller)
        {
            visual.runtimeAnimatorController = v.controller;
            if (visual.TryGetComponent<SpriteRenderer>(out var sr))
            {
                if (v.sprite) sr.sprite = v.sprite;
                if (tint) sr.sharedMaterial = tint;
            }
        }
        if (_impact && v.impact)
        {
            _impact.effect = v.impact;
            _impact.scale = v.impactScale;
            _impact.height = v.impactHeight;
            _impact.lifetime = v.impactLifetime;
            _impact.fade = v.impactFade;
            _impact.skip = v.impactSkip;
            _impact.tint = tint;
            (_impact.extra, _impact.extraScale, _impact.extraHeight) = (v.extra, v.extraScale, v.extraHeight);
        }
        if (_descend)
        {
            _descend.sizeBy = v.visualScale > 0f ? v.visualScale : 1f;
            _descend.arc = v.arc;
            _descend.castEffect = v.cast;
            _descend.castScale = v.castScale;
        }
    }

    private void Save()
    {
        _saved = true;
        if (visual)
        {
            _controller = visual.runtimeAnimatorController;
            if (visual.TryGetComponent<SpriteRenderer>(out var sr)) (_sprite, _material) = (sr.sprite, sr.sharedMaterial);
        }
        if (_impact) (_impactFx, _impactScale, _impactHeight, _impactLifetime, _impactFade, _impactSkip) = (_impact.effect, _impact.scale, _impact.height, _impact.lifetime, _impact.fade, _impact.skip);
        if (_descend) (_castFx, _castScale) = (_descend.castEffect, _descend.castScale);
    }

    private void Restore()
    {
        if (visual)
        {
            visual.runtimeAnimatorController = _controller;
            if (visual.TryGetComponent<SpriteRenderer>(out var sr)) (sr.sprite, sr.sharedMaterial) = (_sprite, _material);
        }
        if (_impact) (_impact.effect, _impact.scale, _impact.height, _impact.lifetime, _impact.fade, _impact.skip) = (_impactFx, _impactScale, _impactHeight, _impactLifetime, _impactFade, _impactSkip);
        if (_impact) (_impact.extra, _impact.tint) = (null, null);
        if (_descend) (_descend.sizeBy, _descend.arc) = (1f, 0f);
        if (_descend) (_descend.castEffect, _descend.castScale) = (_castFx, _castScale);
    }
}
