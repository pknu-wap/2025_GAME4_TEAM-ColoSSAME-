using System.Reflection;
using BattleK.Scripts.AI.Skill.Base.Logic.LogicBase;
using BattleK.Scripts.AI;
using UnityEngine;

// 방패병 스킬 "군단의 환영": 스킬 프리팹에 붙이면 나오는 순간 장면(PixelFxLegionStage)을 따로 만들어 끝까지 진행
// 효과(데미지, 기절, 도발, 방어력, 무적)가 들어가는 시점은 PixelFxHitDelay가 맡고, 값은 impact와 같게 둠
public class PixelFxLegion : MonoBehaviour
{
    public enum Kind { Strike, Charge, Taunt, Wall, Shield }

    public Kind kind;
    public float impact = 1f;      // 그림이 닿는 순간 (나온 뒤 초)
    public float hold = 2f;        // 효과가 이어지는 시간 (기절, 방어력, 무적)
    public GameObject[] effects;   // 이름으로 찾아 씀 (lgn-*)
    public Sprite[] orbs;          // 아군을 도는 작은 방패 (앞 8, 뒤 8, 밝은 것 16)
    public Material phantom, part, ramp, flash;

    private static readonly FieldInfo OwnerField =
        typeof(LogicProcessor).GetField("_owner", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo TargetField =
        typeof(LogicProcessor).GetField("_targetTransform", BindingFlags.NonPublic | BindingFlags.Instance);

    private bool _started;

    private void OnEnable() => _started = false; // 풀에서 다시 나올 때

    // 시전자는 생성 직후 Initialize에서 들어오므로 첫 LateUpdate에서
    private void LateUpdate()
    {
        if (_started) return;
        _started = true;
        if (!TryGetComponent<LogicProcessor>(out var logic) || OwnerField?.GetValue(logic) is not StaticAICore owner || !owner) return;
        var target = TargetField?.GetValue(logic) as Transform;
        var foe = target ? target.GetComponent<StaticAICore>() : null;
        // 돌진은 앞쪽 상자 안에서 맞을 적을 고르므로, 노린 적이 아니라 실제로 맞는 적에게 달려감
        if (kind == Kind.Charge && TryGetComponent<PixelFxHitDelay>(out var hit) && hit.Struck) foe = hit.Struck;
        PixelFxLegionStage.Begin(this, owner, foe);
    }
}
