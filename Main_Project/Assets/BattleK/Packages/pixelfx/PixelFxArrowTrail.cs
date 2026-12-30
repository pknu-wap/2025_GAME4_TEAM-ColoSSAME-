using System.Reflection;
using BattleK.Scripts.AI.Skill.Base.Logic.LogicBase;
using UnityEngine;

// 화살 꼬리가 활보다 뒤로 삐져나오지 않게 날아간 만큼만 길어지게 하고, 지나간 자리에 빛을 남김
// 빛은 짧은 조각을 이어 붙이며 놓으므로 어느 거리에서 맞아도 딱 거기까지만 남음
public class PixelFxArrowTrail : MonoBehaviour
{
    public GameObject piece;
    public float scale = 0.7f;
    public float length = 30f;  // 조각 하나의 길이 (시트 px)
    public float front = 0.35f; // 시전자에서 화살이 나오는 자리까지 (월드)
    public int sortingOrder = 60;
    public Art[] art = { };     // 화살과 그 그늘. 짧은 그림부터

    [System.Serializable]
    public class Art
    {
        public SpriteRenderer renderer;
        public Sprite[] sprites;
    }

    private static readonly FieldInfo OwnerField =
        typeof(LogicProcessor).GetField("_owner", BindingFlags.NonPublic | BindingFlags.Instance);

    private bool _started;
    private int _laid;
    private Vector3 _from, _dir;
    private float _side, _angle;
    private Material _tint;

    private void OnEnable() => _started = false; // 풀에서 다시 나올 때

    private void LateUpdate()
    {
        if (!_started) Begin();
        Stretch();
        Lay();
    }

    // 맞는 순간 화살이 바로 없어지므로 그 자리까지 마저 놓음
    private void OnDisable()
    {
        if (_started && gameObject.scene.isLoaded) Lay();
    }

    // 시전자와 날아가는 방향이 정해진 뒤
    private void Begin()
    {
        var owner = TryGetComponent<LogicProcessor>(out var logic) ? OwnerField?.GetValue(logic) as Component : null;
        if (!owner) return;
        _started = true;
        _laid = 0;
        _side = transform.lossyScale.x < 0f ? -1f : 1f;
        _dir = transform.right * _side;
        _angle = transform.eulerAngles.z;
        var gone = Vector3.Dot(transform.position - owner.transform.position, _dir);
        _from = transform.position - _dir * (gone - front); // 활이 있는 자리
        _tint = PixelFxFamilyColors.MaterialOf(owner, false, true);
    }

    // 활에서 촉까지의 길이에 들어가는 가장 긴 그림 (아직 활을 안 떠났으면 안 보임)
    private void Stretch()
    {
        foreach (var a in art)
        {
            if (!a.renderer) continue;
            var tip = _started ? Vector3.Dot(a.renderer.transform.position - _from, _dir) + 0.15f : 0f;
            Sprite best = null;
            foreach (var sp in a.sprites)
                if (sp && -sp.bounds.min.x * scale <= tip) best = sp;
            a.renderer.enabled = best;
            if (best) a.renderer.sprite = best;
        }
    }

    private void Lay()
    {
        if (!_started || !piece) return;
        var step = length * scale / 32f;
        var gone = Vector3.Dot(transform.position - _from, _dir);
        for (; (_laid + 1) * step <= gone && _laid < 60; _laid++)
            PixelFxFamilyColors.Paint(PixelFxImpact.Spawn(piece, _from + _dir * (_laid * step), scale, _side, sortingOrder, 0f, 0f, 1f, _angle), _tint);
    }
}
