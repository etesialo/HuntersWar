using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Archer
{
    /// <summary>
    /// 스테이지 진입 연출: 구름이 사방에서 몰려와 화면을 덮었다가(Cover) 사방으로 물러나며 걷힘(Part).
    /// 구름 그림 9장을 무작위로 섞어 크기·뒤집기·위치를 바꿔 배치한다. 시간은 timeScale 과 무관(unscaled).
    /// </summary>
    public class CloudTransition : MonoBehaviour
    {
        class Cloud
        {
            public RectTransform rt;
            public Vector2 home, dir;
            public float scale;
        }

        Sprite[] sprites;
        Image backing;
        readonly List<Cloud> clouds = new();

        /// <summary>구름 사이 틈을 메우는 바탕색 (구름 밝은 색과 비슷하게)</summary>
        static readonly Color BackingColor = new(0.9f, 0.91f, 0.99f, 1f);
        const float W = 1080f, H = 1920f;

        public static CloudTransition Create(Canvas canvas, Sprite[] sprites)
        {
            var go = new GameObject("CloudTransition", typeof(RectTransform)) { layer = 5 };
            go.transform.SetParent(canvas.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var ct = go.AddComponent<CloudTransition>();
            ct.sprites = sprites;
            ct.Build();
            go.SetActive(false);
            return ct;
        }

        void Build()
        {
            var bg = new GameObject("Backing", typeof(RectTransform), typeof(Image)) { layer = 5 };
            bg.transform.SetParent(transform, false);
            var brt = (RectTransform)bg.transform;
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = brt.offsetMax = Vector2.zero;
            backing = bg.GetComponent<Image>();
            backing.color = BackingColor;
            backing.raycastTarget = true; // 덮여 있는 동안 아래 버튼이 눌리지 않게

            // 화면을 빈틈없이 덮도록 엇갈린 격자 (3열 x 6행) + 사이사이 몇 개
            const int Cols = 3, Rows = 6;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols + (r % 2); c++)
                {
                    float x = (c + (r % 2 == 0 ? 0.5f : 0f)) / Cols * W - W * 0.5f;
                    float y = (r + 0.5f) / Rows * H - H * 0.5f;
                    AddCloud(new Vector2(x, y));
                }
            for (int i = 0; i < 5; i++) AddCloud(new Vector2(Random.Range(-W * 0.35f, W * 0.35f), Random.Range(-H * 0.35f, H * 0.35f)));
        }

        void AddCloud(Vector2 home)
        {
            var go = new GameObject("Cloud", typeof(RectTransform), typeof(Image)) { layer = 5 };
            go.transform.SetParent(transform, false);
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            var cl = new Cloud { rt = rt };
            Shuffle(cl, img, home);
            clouds.Add(cl);
        }

        /// <summary>그림·크기·뒤집기·흩어질 방향을 새로 섞음 (매번 다른 모양)</summary>
        void Shuffle(Cloud cl, Image img, Vector2 home)
        {
            var s = sprites[Random.Range(0, sprites.Length)];
            img.sprite = s;
            float w = Random.Range(620f, 900f);
            cl.rt.sizeDelta = new Vector2(w, w * s.rect.height / s.rect.width);
            cl.scale = Random.Range(0.9f, 1.15f);
            cl.rt.localScale = new Vector3(Random.value < 0.5f ? -cl.scale : cl.scale, cl.scale, 1f);
            cl.home = home + Random.insideUnitCircle * 60f;
            var d = cl.home.sqrMagnitude > 1f ? cl.home.normalized : Random.insideUnitCircle.normalized;
            // 가로로 긴 화면 밖까지 나가도록 옆 방향을 조금 더 강조
            cl.dir = new Vector2(d.x * 1.3f, d.y).normalized;
        }

        void Reshuffle()
        {
            foreach (var cl in clouds) Shuffle(cl, cl.rt.GetComponent<Image>(), cl.home);
            // 구름끼리 겹치는 순서도 섞음
            for (int i = 0; i < clouds.Count; i++) clouds[i].rt.SetSiblingIndex(1 + Random.Range(0, clouds.Count));
        }

        void Pose(float out01, float grow)
        {
            foreach (var cl in clouds)
            {
                cl.rt.anchoredPosition = cl.home + cl.dir * (1700f * out01);
                float s = cl.scale * (1f + grow);
                cl.rt.localScale = new Vector3(Mathf.Sign(cl.rt.localScale.x) * s, s, 1f);
            }
        }

        /// <summary>구름이 사방에서 몰려와 화면을 덮음</summary>
        public IEnumerator Cover(float duration)
        {
            Reshuffle();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            backing.raycastTarget = true;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = t / duration;
                float e = 1f - Mathf.Pow(1f - k, 3f); // 빠르게 왔다가 천천히 자리 잡음
                Pose(1f - e, 0f);
                backing.color = new Color(BackingColor.r, BackingColor.g, BackingColor.b, Mathf.Clamp01((k - 0.45f) / 0.45f));
                yield return null;
            }
            Pose(0f, 0f);
            backing.color = BackingColor;
        }

        /// <summary>구름이 사방으로 물러나며(조금 커지며) 걷힘</summary>
        public IEnumerator Part(float duration)
        {
            transform.SetAsLastSibling();
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = t / duration;
                float e = k * k * (3f - 2f * k);
                Pose(e, 0.45f * e);
                backing.color = new Color(BackingColor.r, BackingColor.g, BackingColor.b, 1f - Mathf.Clamp01(k / 0.3f));
                if (k > 0.3f) backing.raycastTarget = false;
                yield return null;
            }
            gameObject.SetActive(false);
        }
    }
}
