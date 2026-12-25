using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StrategyBook
{
    public enum PointerPhase { Click, Begin, Move, End }

    /// <summary>
    /// 전략 책에서 누르거나 끌 수 있는 자리(메모지·배치 칸·말린 포스트잇). 무엇을 할지는 StrategyBookView가 정한다.
    /// </summary>
    public class StrategyPointer : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public event Action<PointerPhase, PointerEventData> Fired;

        public void OnPointerClick(PointerEventData e)
        {
            if (!e.dragging && e.button == PointerEventData.InputButton.Left) Fired?.Invoke(PointerPhase.Click, e);
        }

        public void OnBeginDrag(PointerEventData e) => Send(PointerPhase.Begin, e);
        public void OnDrag(PointerEventData e) => Send(PointerPhase.Move, e);
        public void OnEndDrag(PointerEventData e) => Send(PointerPhase.End, e);

        private void Send(PointerPhase phase, PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) Fired?.Invoke(phase, e);
        }
    }
}
