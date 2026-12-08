using UnityEngine;
using UnityEngine.UI;

namespace Archer
{
    /// <summary>
    /// 임시 빌드용 '무적' 버튼 (HUD 왼쪽 아래). 누를 때마다 켜기/끄기.
    /// 켜면 체력을 가득 채우고 무적(PlayerController.GodMode) — 초록, 끄면 빨강.
    /// HUD 아래에 붙어서 로비에선 안 보이고 전투에 들어가면 보인다.
    /// 새 판에서 플레이어가 다시 만들어져도 켜 둔 상태를 그대로 입힌다.
    /// </summary>
    public class GodModeButton : MonoBehaviour
    {
        static readonly Color OnColor = new(0.30f, 0.72f, 0.30f);
        static readonly Color OffColor = new(0.85f, 0.24f, 0.20f);
        static readonly Color Ink = new(0.15f, 0.10f, 0.07f);

        Image bg;
        Text label;
        bool on;
        PlayerController applied;

        /// <summary>HUD 왼쪽 아래에 버튼을 만든다</summary>
        public static GodModeButton Create(Transform hud, Font font, bool startOn)
        {
            var go = new GameObject("GodModeButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(hud, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(36f, 150f);
            rt.sizeDelta = new Vector2(190f, 84f);

            var gb = go.AddComponent<GodModeButton>();
            gb.bg = go.GetComponent<Image>();
            gb.bg.sprite = RoundedSprite();
            gb.bg.type = Image.Type.Sliced;
            var outline = go.GetComponent<Outline>();
            outline.effectColor = Ink;
            outline.effectDistance = new Vector2(4f, -4f);

            var t = new GameObject("Label", typeof(RectTransform), typeof(Text));
            t.layer = 5;
            var trt = (RectTransform)t.transform;
            trt.SetParent(rt, false);
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            gb.label = t.GetComponent<Text>();
            gb.label.font = font ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            gb.label.fontSize = 36;
            gb.label.alignment = TextAnchor.MiddleCenter;
            gb.label.color = Color.white;
            gb.label.raycastTarget = false;

            var btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.None; // 색은 켜짐/꺼짐으로만
            btn.onClick.AddListener(gb.Toggle);

            gb.on = startOn;
            gb.Refresh();
            return gb;
        }

        void Toggle()
        {
            Sound.Play(Sfx.Button);
            on = !on;
            var p = Player;
            if (p)
            {
                p.GodMode = on;
                if (on) p.Heal(p.MaxHp); // 켤 때 체력 가득
            }
            Refresh();
        }

        static PlayerController Player => GameManager.I ? GameManager.I.Player : null;

        void Update()
        {
            // 새 판에서 플레이어가 바뀌면 켜 둔 상태를 다시 입힘
            var p = Player;
            if (p && p != applied)
            {
                applied = p;
                p.GodMode = on;
            }
        }

        void Refresh()
        {
            bg.color = on ? OnColor : OffColor;
            label.text = on ? "무적 ON" : "무적 OFF";
        }

        static Sprite rounded;

        /// <summary>둥근 사각 흰 그림 (9슬라이스, 색은 Image.color 로)</summary>
        static Sprite RoundedSprite()
        {
            if (rounded) return rounded;
            const int n = 64, r = 24;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, n - r), cy = Mathf.Clamp(y + 0.5f, r, n - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(r - d + 0.5f) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            rounded = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            return rounded;
        }
    }
}
