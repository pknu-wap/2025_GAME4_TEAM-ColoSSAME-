using UnityEngine;
using UnityEngine.UI;

namespace Ending
{
    /// <summary>폭죽, 불씨, 색종이, 낙엽을 작은 네모로 그린다. 좌표는 왼쪽 위가 (0, 0)이고 아래로 갈수록 커진다.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class EndingParticles : MaskableGraphic
    {
        public enum Mode { Fireworks, Embers, Confetti, Leaves }

        [SerializeField] private Mode mode;

        private static readonly Color32[] Papers = { new(255, 217, 138, 255), new(226, 84, 60, 255), new(255, 243, 216, 255), new(127, 196, 184, 255) };
        private static readonly Color32[] Leaves = { new(143, 42, 32, 204), new(181, 82, 44, 204), new(109, 35, 32, 204) };
        private static readonly (float x, float y, float r, Color c, float delay)[] Bursts =
        {
            (330f, 250f, 190f, new Color32(255, 122, 90, 255), 0f), (1590f, 230f, 210f, new Color32(255, 212, 90, 255), .45f),
            (600f, 330f, 130f, new Color32(127, 212, 255, 255), .7f), (1330f, 330f, 130f, new Color32(255, 154, 208, 255), .25f)
        };

        public float Clock { get; set; }

        private void Update()
        {
            if (mode == Mode.Confetti) return; // 멈춘 그림
            Clock += Mathf.Min(Time.unscaledDeltaTime, .05f);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (mode == Mode.Fireworks) foreach (var b in Bursts) Burst(vh, b.x, b.y, b.r, b.c, (Clock * .5f + b.delay + .3f) % 1f);
            if (mode == Mode.Embers)
                for (int n = 0; n < 26; n++)
                    Quad(vh, Mathf.Repeat(n * 173 + Mathf.Sin(Clock + n) * 30f, 1920f), 1080f - Mathf.Repeat(Clock * (40 + n % 5 * 16) + n * 97, 1120f), 5f, 5f, new Color32(255, 180, 90, 128));
            if (mode == Mode.Confetti)
                for (int n = 0; n < 60; n++) Quad(vh, n * 223 % 1000, n * 137 % 560, 8 + n % 3 * 2, 6f, Papers[n % 4]);
            if (mode == Mode.Leaves)
                for (int n = 0; n < 34; n++)
                {
                    float size = n % 3 == 0 ? 12f : 8f, x = Mathf.Repeat(n * 233 - Clock * (46 + n % 4 * 14), 1980f) - 30f;
                    float y = Mathf.Repeat(n * 131 + Clock * (38 + n % 5 * 12), 1140f) - 30f + Mathf.Sin(Clock * 1.5f + n) * 14f;
                    Quad(vh, Mathf.Round(x / 4f) * 4f, Mathf.Round(y / 4f) * 4f, size, size * .5f, Leaves[n % 3]);
                }
        }

        private void Burst(VertexHelper vh, float x, float y, float radius, Color c, float phase)
        {
            float k = Mathf.Clamp01(.2f + phase * .8f), spread = 1f - Mathf.Pow(1f - k, 3f);
            for (int a = 0; a < 22; a++)
                for (int j = 0; j < 6; j++)
                {
                    float d = radius * spread * (1f - j * .13f) * (a % 2 == 1 ? 1f : .72f), angle = a / 22f * Mathf.PI * 2f + a % 2 * .05f, size = 8f - j;
                    Color dot = j < 2 ? new Color32(255, 246, 216, 255) : c;
                    dot.a = (1f - k * .55f) * (1f - j * .14f) * Mathf.Clamp01((1f - phase) * 5f);
                    Quad(vh, Mathf.Round((x + Mathf.Cos(angle) * d) / 4f) * 4f, Mathf.Round((y + Mathf.Sin(angle) * d + k * k * 26f) / 4f) * 4f, size, size, dot);
                }
        }

        private void Quad(VertexHelper vh, float x, float y, float w, float h, Color c)
        {
            Rect r = rectTransform.rect;
            c *= color;
            int i = vh.currentVertCount;
            float left = r.xMin + x, top = r.yMax - y;
            vh.AddVert(new Vector3(left, top), c, Vector2.zero);
            vh.AddVert(new Vector3(left + w, top), c, Vector2.zero);
            vh.AddVert(new Vector3(left + w, top - h), c, Vector2.zero);
            vh.AddVert(new Vector3(left, top - h), c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
