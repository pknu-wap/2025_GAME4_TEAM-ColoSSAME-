using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BattleK.Scripts.AI;
using BattleK.Scripts.AI.Skill.Base.Logic.ExecuteLogic;
using BattleK.Scripts.AI.Skill.Base.Logic.LogicBase;
using UnityEngine;

// 투사체에 붙임: 이 투사체가 맞힌 상대마다 그 자리에 이펙트와 맞는 반응
// 맞히자마자 투사체가 없어질 수 있어서 꺼질 때도 한 번 더 확인
public class PixelFxOnHit : MonoBehaviour
{
    public PixelFxStrike.Entry[] effects;
    public PixelFxStrike.Hit react; // time 무시, 맞은 순간
    public Material flashMaterial;
    public float delay;            // 맞은 뒤 이만큼 있다가 맞는 반응과 흔들림 (박힌 화살이 터지는 순간)
    public Vector2 shake;          // 그때 화면 흔들림 (세기, 길이)
    public PixelFxStrike.Entry[] again; // 있으면 effects가 몸에 박혀 남고, 같은 상대에게 또 박히면 이 그림으로
    public bool release;           // 켜면 delay 뒤에 이 상대에게 박혀 있던 것이 모두 사라짐 (같이 터짐)

    // 시전자가 상대에게 박아 둔 화살들 (한 발에 그림 여러 장)
    private static readonly Dictionary<(Component, Component), List<GameObject[]>> Stuck = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStuck() => Stuck.Clear();

    private static readonly FieldInfo HitField =
        typeof(ColliderLogicHandler).GetField("_hitTargets", BindingFlags.NonPublic | BindingFlags.Instance);

    private static readonly FieldInfo OwnerField =
        typeof(LogicProcessor).GetField("_owner", BindingFlags.NonPublic | BindingFlags.Instance);

    private ColliderLogicHandler _handler;
    private readonly HashSet<StaticAICore> _done = new();

    private void OnEnable() => _done.Clear(); // 풀에서 다시 나올 때

    private void LateUpdate() => Check();

    private void OnDisable()
    {
        if (gameObject.scene.isLoaded) Check(); // 씬을 닫는 중에는 만들지 않음
    }

    private void Check()
    {
        if (!_handler) _handler = GetComponent<ColliderLogicHandler>();
        if (!_handler || HitField?.GetValue(_handler) is not HashSet<StaticAICore> hits) return;
        var owner = OwnerField?.GetValue(_handler) as StaticAICore; // 가문 색
        foreach (var target in hits)
        {
            if (!target || !_done.Add(target)) continue;
            // 빠른 화살은 상대를 살짝 지나친 뒤 맞기도 하므로 쏜 쪽 기준
            var to = (Vector2)(target.transform.position - (owner ? owner.transform : transform).position);
            var dir = Mathf.Abs(to.x) > 0.01f ? Mathf.Sign(to.x) : Mathf.Sign(transform.lossyScale.x);
            var stay = again != null && again.Length > 0;
            var pins = stay || release ? Pins(owner, target) : null;
            var art = stay && pins.Count % 2 == 1 ? again : effects;
            if (art != null)
            {
                var made = new List<GameObject>();
                foreach (var e in art)
                    if (e.effect) made.Add(PixelFxStrike.Spawn(e, target.transform.position, dir, 0f, null, owner));
                if (stay) pins.Add(made.ToArray());
                if (stay || release) // 상대가 움직여도 몸에 붙어 있게
                    foreach (var fx in made)
                    {
                        var follow = fx.AddComponent<PixelFxStrike.Follow>();
                        (follow.target, follow.offset) = (target.transform, fx.transform.position - target.transform.position);
                    }
            }
            if (release)
            {
                foreach (var fx in pins.SelectMany(x => x).Where(x => x)) Destroy(fx, delay);
                pins.Clear();
            }
            PixelFxCameraShake.Play(shake.x, shake.y, delay);
            if (react != null && (react.flash > 0f || react.freeze > 0f || react.push > 0f))
                PixelFxHitReact.Play(target.transform, new Vector2(dir, 0f), delay, react.flash, react.freeze, react.push, flashMaterial);
        }
    }

    private static List<GameObject[]> Pins(Component owner, Component target)
    {
        var key = (owner, target);
        if (!Stuck.TryGetValue(key, out var list)) Stuck[key] = list = new List<GameObject[]>();
        list.RemoveAll(x => x.All(g => !g)); // 이미 사라진 것
        return list;
    }
}
