using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ending
{
    /// <summary>정해진 자리에 내 용병을 세운다. 축하 장면에서는 자리마다 다른 박자로 뛴다.</summary>
    public class EndingCast : MonoBehaviour
    {
        [Tooltip("앞에서부터 대표 용병, 나머지 순서")]
        [SerializeField] private Image[] seats;
        [SerializeField] private float leaderHop;
        [SerializeField] private float hop;

        private readonly List<Vector2> rest = new();
        private float clock;

        public void Seat(IReadOnlyList<Sprite> units)
        {
            for (int i = 0; i < seats.Length; i++)
            {
                seats[i].gameObject.SetActive(i < units.Count);
                if (i < units.Count) seats[i].sprite = units[i];
            }
        }

        private void Awake()
        {
            foreach (Image seat in seats) rest.Add(seat.rectTransform.anchoredPosition);
        }

        private void Update()
        {
            if (hop <= 0f && leaderHop <= 0f) return;
            clock += Mathf.Min(Time.unscaledDeltaTime, .05f);
            for (int i = 0; i < seats.Length; i++)
            {
                float beat = Mathf.Sin(clock * 4.2f + i * 1.3f);
                seats[i].rectTransform.anchoredPosition = rest[i] + Vector2.up * ((i == 0 ? leaderHop : hop) * Mathf.Abs(beat));
                if (i > 0) seats[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, -4f * beat);
            }
        }
    }
}
