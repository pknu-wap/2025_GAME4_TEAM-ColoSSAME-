using System.Collections;
using System.Reflection;
using BattleK.Scripts.AI;
using BattleK.Scripts.AI.Skill.Base.Logic.LogicBase;
using UnityEngine;

// 투사체, 선딜 그림을 시전자 가문의 궁수 색으로 칠함 (파란 기준색 시트)
public class PixelFxFamilyTint : MonoBehaviour
{
    public SpriteRenderer[] targets;

    private static readonly FieldInfo OwnerField =
        typeof(LogicProcessor).GetField("_owner", BindingFlags.NonPublic | BindingFlags.Instance);

    private Material _plain;
    private bool _done;
    private (Vector3 pos, Vector3 scale)[] _last; // 마지막으로 보이던 자리와 방향 (치울 때 루트 크기가 먼저 되돌아감)

    private void Awake()
    {
        if (targets != null && targets.Length > 0 && targets[0]) _plain = targets[0].sharedMaterial;
    }

    private void OnEnable() => _done = false; // 풀에서 다시 나올 때

    // 시전자와 위치가 정해진 뒤, 그리기 전
    private void LateUpdate()
    {
        if (targets == null || targets.Length == 0 || !targets[0]) return;
        _last ??= new (Vector3, Vector3)[targets.Length];
        for (var i = 0; i < targets.Length; i++)
            if (targets[i]) _last[i] = (targets[i].transform.position, targets[i].transform.lossyScale);
        if (_done) return;
        _done = true;
        var mat = PixelFxFamilyColors.MaterialOf(Owner(), false, true);
        foreach (var sr in targets)
            if (sr) sr.sharedMaterial = mat ? mat : _plain;
    }

    // 선딜 그림은 쏘는 프레임보다 한 프레임 먼저 치워져 활이 깜빡이므로, 그 한 프레임만 남김
    private void OnDisable()
    {
        if (!_done || !gameObject.scene.isLoaded || TryGetComponent<LogicProcessor>(out _)) return;
        for (var i = 0; i < targets.Length; i++)
        {
            var sr = targets[i];
            if (!sr || !sr.sprite) continue;
            var copy = new GameObject("pixelfx-hold").AddComponent<SpriteRenderer>();
            copy.transform.position = _last[i].pos;
            copy.transform.localScale = _last[i].scale;
            (copy.sprite, copy.sharedMaterial, copy.color) = (sr.sprite, sr.sharedMaterial, sr.color);
            (copy.sortingLayerID, copy.sortingOrder) = (sr.sortingLayerID, sr.sortingOrder);
            PixelFxStrike.Later.StartCoroutine(Drop(copy.gameObject));
        }
    }

    private static IEnumerator Drop(GameObject copy)
    {
        yield return null;
        Destroy(copy);
    }

    // 선딜 그림은 판정이 없고 시전자 발밑에 생기므로 그 자리의 유닛
    private Component Owner()
    {
        if (TryGetComponent<LogicProcessor>(out var logic)) return OwnerField?.GetValue(logic) as Component;
        StaticAICore best = null;
        var bestD = 0.1f;
        foreach (var ai in FindObjectsOfType<StaticAICore>())
        {
            var d = Vector2.Distance(ai.transform.position, transform.position);
            if (d < bestD) (best, bestD) = (ai, d);
        }
        return best;
    }
}
