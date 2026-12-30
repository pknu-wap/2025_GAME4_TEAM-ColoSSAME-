using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ending
{
    /// <summary>회상 아래의 라운드 진행선. 회상 장면이 있는 라운드는 큰 점으로 표시한다.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class EndingRoundLine : MaskableGraphic
    {
        [SerializeField] private Color restColor = new Color32(90, 53, 32, 255);

        private readonly List<float> marks = new();
        private int rounds = 27;
        private float now = 1f;

        public void SetRounds(int count, IEnumerable<float> moments)
        {
            rounds = count;
            marks.Clear();
            marks.AddRange(moments);
            SetVerticesDirty();
        }

        public void SetNow(float round)
        {
            now = round;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            float X(float round) => r.xMin + (rounds > 1 ? (round - 1f) / (rounds - 1) : 0f) * r.width;
            Box(vh, r.center.x, r.width, 4f, restColor);
            float done = X(now) - r.xMin;
            Box(vh, r.xMin + done / 2f, done, 4f, color);
            for (int i = 1; i <= rounds; i++) Box(vh, X(i), 6f, 8f, i <= now + .01f ? color : restColor);
            foreach (float m in marks) Box(vh, X(m), 14f, 14f, m <= now + .05f ? color : restColor);
            Box(vh, X(now), 20f, 20f, new Color(1f, .94f, .78f, color.a));
        }

        private void Box(VertexHelper vh, float x, float w, float h, Color c)
        {
            float y = rectTransform.rect.center.y;
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(x - w / 2f, y + h / 2f), c, Vector2.zero);
            vh.AddVert(new Vector3(x + w / 2f, y + h / 2f), c, Vector2.zero);
            vh.AddVert(new Vector3(x + w / 2f, y - h / 2f), c, Vector2.zero);
            vh.AddVert(new Vector3(x - w / 2f, y - h / 2f), c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
