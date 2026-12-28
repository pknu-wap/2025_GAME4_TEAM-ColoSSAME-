using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BattleScreen
{
    /// <summary>경기장을 누른 화면 위치를 알려 준다.</summary>
    public class BattleTapArea : MonoBehaviour, IPointerClickHandler
    {
        public event Action<Vector2> Tapped;

        public void OnPointerClick(PointerEventData eventData) => Tapped?.Invoke(eventData.position);
    }
}
