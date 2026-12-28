using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 숫자 입력칸 위에 덮는 투명한 칸. 좌우로 끌면 숫자가 바뀌고, 그냥 누르면 원래대로 숫자를 입력한다.
/// 값의 최소·최대는 Bind로 받은 set이 맞춘다.
/// </summary>
[RequireComponent(typeof(Graphic))]
[AddComponentMenu("UI/Number Drag")]
public class NumberDrag : MonoBehaviour, IPointerClickHandler, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private TMP_InputField input;
    [Tooltip("1만큼 바뀌는 거리(화면 배치 기준 px)")]
    [SerializeField] private float pixelsPerStep = 14f;
    [Tooltip("이만큼 바뀐 뒤부터는 더 크게 바뀐다")]
    [SerializeField] private int fineSteps = 10;
    [SerializeField] private int coarseMultiplier = 5;

    private Graphic area;
    private Canvas canvas;
    private Func<int> get;
    private Action<int> set;
    private bool dragging;
    private int startValue;
    private int lastOffset;

    private void Awake() => area = GetComponent<Graphic>();

    public void Bind(Func<int> getValue, Action<int> setValue)
    {
        get = getValue;
        set = setValue;
    }

    private void OnDisable() => dragging = false;

    // 숫자를 입력하는 동안에는 입력칸이 직접 누름을 받는다.
    private void Update() => area.raycastTarget = input == null || !input.isFocused;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (dragging || eventData.dragging || input == null || !input.IsInteractable()) return;
        input.ActivateInputField();
    }

    public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = true;

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || get == null || input == null || !input.IsInteractable()) return;
        dragging = true;
        startValue = get();
        lastOffset = 0;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!dragging) return;
        if (canvas == null) canvas = GetComponentInParent<Canvas>();
        float scale = canvas != null ? canvas.scaleFactor : 1f;
        int offset = OffsetFor((eventData.position.x - eventData.pressPosition.x) / Mathf.Max(scale, 0.01f));
        if (offset == lastOffset) return;
        lastOffset = offset;
        set(startValue + offset);
    }

    public void OnEndDrag(PointerEventData eventData) => dragging = false;

    private int OffsetFor(float distance)
    {
        int n = Mathf.FloorToInt(Mathf.Abs(distance) / pixelsPerStep);
        if (n > fineSteps) n = fineSteps + (n - fineSteps) * coarseMultiplier;
        return distance < 0f ? -n : n;
    }
}
