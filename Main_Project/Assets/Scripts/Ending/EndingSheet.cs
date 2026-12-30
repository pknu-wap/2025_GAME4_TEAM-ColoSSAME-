using UnityEngine;
using UnityEngine.UI;

namespace Ending
{
    /// <summary>쪽 그림을 넘어가는 종이 모양(네 꼭짓점)에 맞춰 기울여 그린다.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class EndingSheet : MaskableGraphic
    {
        private const int Steps = 12;

        private Texture page;
        private Vector2[] corners; // 왼위, 오른위, 오른아래, 왼아래

        public override Texture mainTexture => page != null ? page : s_WhiteTexture;

        public void Show(Texture texture, Vector2[] quad)
        {
            page = texture;
            corners = quad;
            SetAllDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (page == null || corners == null) return;
            for (int y = 0; y <= Steps; y++)
                for (int x = 0; x <= Steps; x++)
                {
                    float u = (float)x / Steps, v = (float)y / Steps;
                    Vector2 p = Vector2.Lerp(Vector2.Lerp(corners[0], corners[1], u), Vector2.Lerp(corners[3], corners[2], u), v);
                    vh.AddVert(p, color, new Vector2(u, 1f - v));
                    if (x == Steps || y == Steps) continue;
                    int i = y * (Steps + 1) + x;
                    vh.AddTriangle(i, i + 1, i + Steps + 2);
                    vh.AddTriangle(i, i + Steps + 2, i + Steps + 1);
                }
        }
    }
}
