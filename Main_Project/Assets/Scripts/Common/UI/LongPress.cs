using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 꾹 누르면 한 번 알린다. 꾹 누른 뒤 손을 떼도 버튼의 onClick은 실행되지 않는다.
/// </summary>
[AddComponentMenu("UI/Long Press")]
public class LongPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [Tooltip("누르고 있어야 하는 시간(초)")]
    [SerializeField] private float duration = 0.4f;

    private PointerEventData press;
    private float held;

    public event Action Pressed;

    private void OnDisable() => press = null;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        press = eventData;
        held = 0f;
    }

    public void OnPointerUp(PointerEventData eventData) => press = null;

    public void OnPointerExit(PointerEventData eventData) => press = null;

    private void Update() => Tick(Time.unscaledDeltaTime);

    private void Tick(float deltaTime)
    {
        if (press == null) return;

        held += deltaTime;
        if (held < duration) return;

        press.eligibleForClick = false;
        press = null;
        Pressed?.Invoke();
    }
}
