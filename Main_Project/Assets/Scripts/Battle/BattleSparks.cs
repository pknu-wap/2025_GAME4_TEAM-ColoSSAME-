using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BattleScreen
{
    /// <summary>맞은 자리에서 튀는 네모 불꽃. 미리 만들어 둔 조각을 돌려 쓴다.</summary>
    public class BattleSparks : MonoBehaviour
    {
        private const int PoolSize = 72;
        private const float Life = .34f;

        private class Spark
        {
            public Image image;
            public Vector2 origin;
            public Vector2 offset;
            public float size;
            public float age = Life;
        }

        private readonly List<Spark> sparks = new List<Spark>();
        private int next;

        private void Awake()
        {
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("Spark", typeof(RectTransform));
                go.transform.SetParent(transform, false);
                var image = go.AddComponent<Image>();
                image.raycastTarget = false;
                image.enabled = false;
                sparks.Add(new Spark { image = image });
            }
        }

        public void Burst(Vector2 position, bool big)
        {
            int count = big ? 12 : 7;
            float radius = big ? 105f : 60f;
            float turn = Random.value * Mathf.PI;
            for (int i = 0; i < count; i++)
            {
                Spark spark = sparks[next];
                next = (next + 1) % sparks.Count;
                float angle = turn + i * 2f * Mathf.PI / count;
                spark.origin = position;
                spark.offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * .8f) * (radius * Random.Range(.7f, 1f));
                spark.size = big ? 18f : 12f;
                spark.age = 0f;
                spark.image.color = i % 3 == 0 ? Color.white : BattleStyle.Gold;
                spark.image.enabled = true;
            }
        }

        private void Update()
        {
            foreach (Spark spark in sparks)
            {
                if (!spark.image.enabled) continue;
                spark.age += Time.deltaTime;
                if (spark.age >= Life)
                {
                    spark.image.enabled = false;
                    continue;
                }
                float left = 1f - spark.age / Life;
                float k = 1f - left * left * left;
                spark.image.rectTransform.localPosition = spark.origin + spark.offset * k;
                spark.image.rectTransform.sizeDelta = Vector2.one * (spark.size * left + 4f);
            }
        }
    }
}
