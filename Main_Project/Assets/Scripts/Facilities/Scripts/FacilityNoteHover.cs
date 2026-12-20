using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 시설 쪽지에 마우스를 올리면 쪽지가 살짝 들리고 그림자가 짙어진다.
/// </summary>
public class FacilityNoteHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private RectTransform body;
    [SerializeField] private Shadow shadow;
    [SerializeField] private float lift = 6.3f;
    [SerializeField] private Vector2 shadowIdle = new Vector2(2.1f, -4.2f);
    [SerializeField] private Vector2 shadowHover = new Vector2(4.2f, -10.5f);

    private Vector2 basePos;
    private bool hasBase;

    private void Awake()
    {
        if (body != null) { basePos = body.anchoredPosition; hasBase = true; }
    }

    private void OnDisable() => Set(false);

    public void OnPointerEnter(PointerEventData eventData) => Set(true);

    public void OnPointerExit(PointerEventData eventData) => Set(false);

    private void Set(bool on)
    {
        if (body != null && hasBase) body.anchoredPosition = basePos + (on ? new Vector2(0f, lift) : Vector2.zero);
        if (shadow != null) shadow.effectDistance = on ? shadowHover : shadowIdle;
    }
}
