using System.Collections.Generic;
using UnityEngine;

namespace Ending
{
    /// <summary>UI 조각을 한 번 찍어 그림으로 만든다. 책장이 넘어갈 때 쪽 전체를 종이처럼 기울이려고 쓴다.</summary>
    public class EndingCamera : MonoBehaviour
    {
        [SerializeField] private Camera shotCamera;
        [SerializeField] private Canvas shotCanvas;

        private readonly List<RenderTexture> shots = new();

        /// <summary>target을 찍은 그림. 배경이 없는 부분은 투명하다. 글자 크기를 재야 하는 배치는 arrange에서 맞춘다.</summary>
        public RenderTexture Shoot(RectTransform target, System.Action arrange = null)
        {
            Transform parent = target.parent;
            int order = target.GetSiblingIndex();
            bool wasActive = target.gameObject.activeSelf;
            Vector2 min = target.anchorMin, max = target.anchorMax, pivot = target.pivot, position = target.anchoredPosition, delta = target.sizeDelta;
            Vector2 size = target.rect.size;
            float scale = Mathf.Clamp(Screen.height / 1080f, 1f, 2f);

            var shot = new RenderTexture(Mathf.RoundToInt(size.x * scale), Mathf.RoundToInt(size.y * scale), 24)
            {
                antiAliasing = 4,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            shots.Add(shot);

            var stage = (RectTransform)shotCanvas.transform;
            gameObject.SetActive(true);
            stage.sizeDelta = size;
            target.SetParent(stage, false);
            target.anchorMin = target.anchorMax = target.pivot = new Vector2(.5f, .5f);
            target.sizeDelta = size;
            target.anchoredPosition = Vector2.zero;
            target.gameObject.SetActive(true);
            arrange?.Invoke();
            Canvas.ForceUpdateCanvases();

            shotCamera.orthographicSize = size.y / 2f;
            shotCamera.aspect = size.x / size.y;
            shotCamera.targetTexture = shot;
            shotCamera.Render();
            shotCamera.targetTexture = null;

            target.SetParent(parent, false);
            target.SetSiblingIndex(order);
            target.anchorMin = min;
            target.anchorMax = max;
            target.pivot = pivot;
            target.sizeDelta = delta;
            target.anchoredPosition = position;
            target.gameObject.SetActive(wasActive);
            gameObject.SetActive(false);
            return shot;
        }

        private void OnDestroy()
        {
            foreach (RenderTexture shot in shots) if (shot != null) { shot.Release(); Destroy(shot); }
        }
    }
}
