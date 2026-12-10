using BattleK.Scripts.AI;
using UnityEngine;

// 선딜 그림 중 시전자 가문 것만 켬. keys는 자식 순서대로 가문 키, 빈 칸은 기본 그림 (가문 그림이 없을 때)
public class PixelFxFamilyPick : MonoBehaviour
{
    public string[] keys;
    private bool _picked;

    private void OnEnable() // 풀에서 다시 나올 때
    {
        _picked = false;
        Show(null, false);
    }

    // 생성 위치가 정해진 뒤 첫 LateUpdate에서 (그리기 전)
    private void LateUpdate()
    {
        if (_picked) return;
        _picked = true;
        var family = PixelFxFamilyColors.KeyOf(Owner());
        Show(family, PixelFxFamilyColors.Has(keys, family));
    }

    private void Show(string family, bool has)
    {
        for (var i = 0; i < transform.childCount; i++)
        {
            var key = keys != null && i < keys.Length ? keys[i] : "";
            var on = _picked && (has ? string.Equals(key, family, System.StringComparison.OrdinalIgnoreCase) : string.IsNullOrEmpty(key));
            transform.GetChild(i).gameObject.SetActive(on);
        }
    }

    // 선딜 프리팹은 시전자 발밑에 생기므로 그 자리의 유닛
    private StaticAICore Owner()
    {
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
