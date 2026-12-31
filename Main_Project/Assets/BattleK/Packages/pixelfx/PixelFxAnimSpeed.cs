using System.Collections.Generic;
using UnityEngine;

// PixelFxHitReact, PixelFxHold, PixelFxWindupPose가 동시에 Animator.speed를 덮어써
// speed=0f로 영구 고정되는 문제를 막는 공용 배속 잠금 컴포넌트
public class PixelFxAnimSpeed : MonoBehaviour
{
    private Animator _anim;
    private float _baseSpeed = 1f;
    private readonly Dictionary<object, float> _overrides = new();

    public static void Set(Animator anim, object token, float speed)
    {
        if (!anim || token == null) return;
        if (!anim.TryGetComponent<PixelFxAnimSpeed>(out var ctrl))
            ctrl = anim.gameObject.AddComponent<PixelFxAnimSpeed>();

        ctrl._anim = anim;
        if (ctrl._overrides.Count == 0)
            ctrl._baseSpeed = anim.speed > 0f ? anim.speed : 1f;

        ctrl._overrides[token] = Mathf.Max(0f, speed);
        ctrl.Apply();
    }

    public static void Release(Animator anim, object token)
    {
        if (!anim || token == null) return;
        if (!anim.TryGetComponent<PixelFxAnimSpeed>(out var ctrl)) return;

        if (ctrl._overrides.Remove(token))
            ctrl.Apply();
    }

    private void Apply()
    {
        if (!_anim) return;
        if (_overrides.Count == 0)
        {
            _anim.speed = _baseSpeed;
            return;
        }

        var min = float.PositiveInfinity;
        foreach (var v in _overrides.Values)
            if (v < min) min = v;
        _anim.speed = min;
    }
}
