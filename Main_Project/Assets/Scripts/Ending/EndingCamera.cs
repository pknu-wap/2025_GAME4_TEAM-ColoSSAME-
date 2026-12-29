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

        /// <summary>target을 찍은 그림. 배경이 없는 부분은 투명하다. 글자 크기를 재야 하는 배치는 arrange에서 맞춘다.
        /// area를 주면 그 부분만 찍는다. 좌표는 target의 왼쪽 위가 (0, 0)이고 아래로 갈수록 커진다.</summary>
        public RenderTexture Shoot(RectTransform target, System.Action arrange = null, Rect? area = null)
        {
            Transform parent = target.parent;
            int order = target.GetSiblingIndex();
            bool wasActive = target.gameObject.activeSelf;
            Vector2 min = target.anchorMin, max = target.anchorMax, pivot = target.pivot, position = target.anchoredPosition, delta = target.sizeDelta;
            Vector2 full = target.rect.size;
            Rect part = area ?? new Rect(Vector2.zero, full);
            Vector2 size = part.size;
            float scale = Mathf.Clamp(Screen.height / 1080f, 1f, 2f);

            int width = Mathf.RoundToInt(size.x * scale), height = Mathf.RoundToInt(size.y * scale);

            // 찍을 때만 무거운 그림판(깊이 버퍼, MSAA)을 쓰고, 보관은 가벼운 그림으로 한다
            RenderTexture board = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.Default, RenderTextureReadWrite.Default, 4);
            var shot = new RenderTexture(width, height, 0)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            shots.Add(shot);

            var stage = (RectTransform)shotCanvas.transform;
            gameObject.SetActive(true);
            stage.sizeDelta = size;
            target.SetParent(stage, false);
            target.anchorMin = target.anchorMax = target.pivot = new Vector2(.5f, .5f);
            target.sizeDelta = full;
            target.anchoredPosition = new Vector2(full.x / 2f - part.center.x, part.center.y - full.y / 2f);
            target.gameObject.SetActive(true);
            arrange?.Invoke();
            Canvas.ForceUpdateCanvases();

            shotCamera.orthographicSize = size.y / 2f;
            shotCamera.aspect = size.x / size.y;
            shotCamera.targetTexture = board;
            shotCamera.Render();
            shotCamera.targetTexture = null;
            Graphics.Blit(board, shot);
            RenderTexture.ReleaseTemporary(board);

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

        /// <summary>다 쓴 그림을 먼저 지운다.</summary>
        public void Release(RenderTexture shot)
        {
            shots.Remove(shot);
            shot.Release();
            Destroy(shot);
        }

        private void OnDestroy()
        {
            foreach (RenderTexture shot in shots) if (shot != null) { shot.Release(); Destroy(shot); }
        }
    }
}
