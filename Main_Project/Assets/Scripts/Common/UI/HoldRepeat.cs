using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 버튼을 길게 누르면 onClick을 이어서 부른다. 짧게 누르면 원래대로 한 번만 실행된다.
/// - 손을 떼거나, 버튼 밖으로 나가거나, 버튼이 비활성·꺼짐이 되면 멈춘다
/// - 처음 속도와 최고 속도를 같게 두면 일정한 속도로 반복한다
/// </summary>
[RequireComponent(typeof(Button))]
[AddComponentMenu("UI/Hold Repeat")]
public class HoldRepeat : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private const int MaxPerFrame = 5;

    [Tooltip("반복을 시작할 때까지 누르는 시간(초)")]
    [SerializeField] private float delay = 0.4f;
    [Tooltip("처음 속도(1초에 몇 번)")]
    [SerializeField] private float startRate = 8f;
    [Tooltip("최고 속도(1초에 몇 번)")]
    [SerializeField] private float maxRate = 40f;
    [Tooltip("최고 속도까지 걸리는 시간(초)")]
    [SerializeField] private float rampTime = 2f;

    private Button button;
    private PointerEventData press;
    private float held;
    private float steps;

    private void Awake() => button = GetComponent<Button>();

    private void OnDisable() => press = null;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || !button.IsInteractable()) return;
        press = eventData;
        held = 0f;
        steps = 1f; // 반복이 시작되는 순간 바로 한 번
    }

    public void OnPointerUp(PointerEventData eventData) => press = null;

    public void OnPointerExit(PointerEventData eventData) => press = null;

    private void Update() => Tick(Time.unscaledDeltaTime);

    private void Tick(float deltaTime)
    {
        if (press == null) return;

        held += deltaTime;
        if (held < delay) return;

        // 반복한 뒤 손을 뗄 때 클릭이 한 번 더 실행되지 않게 한다.
        press.eligibleForClick = false;

        float t = rampTime > 0f ? Mathf.Clamp01((held - delay) / rampTime) : 1f;
        steps = Mathf.Min(steps + Mathf.Lerp(startRate, maxRate, t) * deltaTime, MaxPerFrame);
        while (steps >= 1f)
        {
            if (!button.IsActive() || !button.IsInteractable())
            {
                press = null;
                return;
            }
            steps -= 1f;
            button.onClick.Invoke();
            if (press == null) return;
        }
    }
}
