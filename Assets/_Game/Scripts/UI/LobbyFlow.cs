using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Archer
{
    /// <summary>
    /// 로비 [전투 시작] → ① 스테이지(챕터) 화면 → ② 캐릭터 선택 화면 → [출전] → 전투.
    /// 두 화면은 처음 열 때 코드로 만든다 (UiSkin 그림/글꼴 사용). 데이터는 GameConfig.lobby (LobbyData).
    /// </summary>
    public class LobbyFlow : MonoBehaviour
    {
        UIManager ui;
        GameManager gm;
        LobbyData data;
        UiSkin skin;

        GameObject stagePanel, heroPanel;
        Image stageBg, stageDim, heroFull;
        Text stageTitle, stageLock, stageHint, heroName, heroTitle, heroDesc;
        Button enterButton, prevButton, nextButton, sortieButton;
        readonly List<(HeroDef def, Image frame, Image lockDim, Text lockText)> cards = new();
        int chapter;
        string selected;

        // 3D 미리보기: 화면 밖(아래 멀리)에 모델을 세우고 전용 카메라로 찍어 RawImage 로 보여줌
        RawImage heroModelView;
        RectTransform skinRow;
        readonly List<(string id, Image img)> skinChips = new();
        DragRotate modelDrag;
        Transform previewRoot, previewTurntable;
        Camera previewCam;
        RenderTexture previewRT;
        readonly Dictionary<string, GameObject> previewModels = new();
        /// <summary>대기 모션의 이 지점에서 멈춘 자세로 (조각상처럼)</summary>
        const float PoseTime = 0.25f;
        /// <summary>초당 회전 각도 (12초에 한 바퀴)</summary>
        const float SpinSpeed = 30f;
        static readonly Vector2 ModelViewSize = new(540f, 680f);

        static readonly Color Navy = new(0.06f, 0.08f, 0.18f, 1f);
        static readonly Color Gold = new(1f, 0.84f, 0.38f);

        public void Init(UIManager owner, GameManager manager)
        {
            ui = owner;
            gm = manager;
            data = manager.config.lobby;
            skin = owner.skin;
        }

        // ───────── ① 스테이지 화면 ─────────

        public void ShowStage()
        {
            if (!data || data.chapters == null || data.chapters.Length == 0) { gm.StartRun(); return; }
            if (!stagePanel) BuildStage();
            chapter = Mathf.Clamp(SaveData.SelectedChapter, 0, data.chapters.Length - 1);
            RefreshStage();
            Go(ui.lobbyPanel, stagePanel, Style.Zoom, false);
        }

        void BuildStage()
        {
            stagePanel = Panel("StagePanel", Navy);
            var root = stagePanel.transform;

            // 배경: 섬 그림을 화면에 꽉 차게 (비율 유지, 넘치는 쪽은 잘림)
            stageBg = Img(root, "Island", null, Vector2.zero, Vector2.zero);
            Stretch(stageBg.rectTransform);
            var fit = stageBg.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = 9f / 16f;
            var tap = stageBg.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(EnterChapter);

            stageDim = Img(root, "LockDim", null, Vector2.zero, Vector2.zero);
            Stretch(stageDim.rectTransform);
            stageDim.color = new Color(0.02f, 0.03f, 0.08f, 0.72f);
            stageDim.raycastTarget = false;

            // 위쪽: 챕터 제목 배너
            var banner = Img(root, "TitleBanner", skin ? skin.banner : null, new Vector2(0f, 700f), new Vector2(760f, 260f), Top);
            stageTitle = Txt(banner.transform, "Title", "", 66, Gold, Vector2.zero, new Vector2(560f, 120f));

            // 가운데: 잠김 안내
            stageLock = Txt(root, "Lock", "", 60, Color.white, new Vector2(0f, 0f), new Vector2(760f, 200f));
            stageLock.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);

            // 좌우 화살표
            prevButton = Btn(root, "Prev", "<", skin ? skin.buttonNavy : null, new Vector2(-340f, 0f), new Vector2(110f, 140f), 64);
            nextButton = Btn(root, "Next", ">", skin ? skin.buttonNavy : null, new Vector2(340f, 0f), new Vector2(110f, 140f), 64);
            prevButton.onClick.AddListener(() => { chapter = Mathf.Max(0, chapter - 1); RefreshStage(); });
            nextButton.onClick.AddListener(() => { chapter = Mathf.Min(data.chapters.Length - 1, chapter + 1); RefreshStage(); });

            // 아래쪽: 안내 글 + 입장 버튼 + 뒤로
            stageHint = Txt(root, "Hint", "섬을 눌러 입장", 40, Color.white, new Vector2(0f, -560f), new Vector2(800f, 70f));
            stageHint.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.7f);
            enterButton = Btn(root, "Enter", "입장", skin ? skin.buttonGold : null, new Vector2(0f, -700f), new Vector2(520f, 165f), 62);
            enterButton.onClick.AddListener(EnterChapter);
            var back = Btn(root, "Back", "뒤로", skin ? skin.buttonNavy : null, new Vector2(110f, -110f), new Vector2(200f, 110f), 40, new Vector2(0f, 1f));
            back.onClick.AddListener(() => Go(stagePanel, ui.lobbyPanel, Style.Zoom, true));
        }

        void RefreshStage()
        {
            var c = data.chapters[chapter];
            SaveData.SelectedChapter = chapter;
            stageBg.sprite = c.island;
            stageBg.color = c.island ? Color.white : new Color(0.1f, 0.3f, 0.5f);
            stageTitle.text = $"{c.number}  {c.displayName}";
            stageDim.enabled = !c.unlocked;
            stageLock.text = c.unlocked ? "" : "잠김\n" + c.lockText;
            stageHint.enabled = c.unlocked;
            enterButton.interactable = c.unlocked;
            prevButton.gameObject.SetActive(chapter > 0);
            nextButton.gameObject.SetActive(chapter < data.chapters.Length - 1);
        }

        void EnterChapter()
        {
            if (transitioning || !data.chapters[chapter].unlocked) return;
            Sound.Play(Sfx.Button);
            ShowHeroes();
        }

        // ───────── ② 캐릭터 선택 화면 ─────────

        void ShowHeroes()
        {
            if (!heroPanel) BuildHeroes();
            selected = SaveData.SelectedHero;
            var cur = data.Hero(selected);
            if (cur == null || !cur.unlocked)
                foreach (var h in data.heroes) if (h.unlocked) { cur = h; break; }
            Select(cur);
            Go(stagePanel, heroPanel, Style.Slide, false);
        }

        void BuildHeroes()
        {
            heroPanel = Panel("HeroPanel", new Color(0.09f, 0.1f, 0.22f, 1f));
            var root = heroPanel.transform;

            // 배경 그림 (화면 꽉 차게, 비율 유지) — 가운데 단상 위에 캐릭터가 섬
            if (data.heroSelectBg)
            {
                var bg = Img(root, "Bg", data.heroSelectBg, Vector2.zero, Vector2.zero);
                Stretch(bg.rectTransform);
                var fit = bg.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = data.heroSelectBg.rect.width / data.heroSelectBg.rect.height;
            }

            // 위: 제목 리본
            // 리본 그림은 늘리지 않음 (원래 비율 그대로)
            var banner = Img(root, "TitleBanner", skin ? skin.banner : null, new Vector2(0f, 835f), new Vector2(560f, 190f));
            if (skin && skin.banner) banner.preserveAspect = true; else banner.color = new Color(0f, 0f, 0f, 0.4f);
            Txt(banner.transform, "Text", "캐릭터 선택", 50, Gold, new Vector2(0f, 4f), new Vector2(420f, 90f));

            // 가운데: 단상 위 전신 (발끝이 화면 가운데쯤)
            // 발밑 그림자 (부드러운 타원) — 캐릭터보다 먼저 만들어 뒤에 깔림
            var shadow = Img(root, "FootShadow", SoftEllipse(), new Vector2(0f, 72f), new Vector2(380f, 100f));
            // 곱하기 블렌드: 돌판 색을 살짝 어둡게 (보랏빛), 가장자리는 넓게 흐려짐
            shadow.material = Resources.Load<Material>("UI_ShadowMultiply");
            shadow.color = new Color(0.42f, 0.36f, 0.52f, 0.75f);

            heroFull = Img(root, "FullBody", null, new Vector2(0f, 408f), new Vector2(540f, 680f)); // 발바닥이 배경 돌판 가운데(y≈68)
            heroFull.preserveAspect = true;

            // 3D 모델 화면 (발끝이 아래 가장자리 조금 위 → 돌판 가운데 y≈68)
            var mv = new GameObject("HeroModel", typeof(RectTransform), typeof(RawImage)) { layer = 5 };
            mv.transform.SetParent(root, false);
            heroModelView = mv.GetComponent<RawImage>();
            heroModelView.raycastTarget = true; // 좌우로 드래그해서 직접 돌림
            Place(heroModelView.rectTransform, new Vector2(0f, 58f + ModelViewSize.y * 0.5f), ModelViewSize);
            modelDrag = mv.AddComponent<DragRotate>();
            heroModelView.enabled = false;

            // 이름표 + 설명
            var plate = Img(root, "NamePlate", skin ? skin.pill : null, new Vector2(0f, -60f), new Vector2(560f, 110f));
            if (skin && skin.pill) FitSliced(plate, 110f); else plate.color = new Color(0f, 0f, 0f, 0.55f);
            heroName = Txt(plate.transform, "Name", "", 56, Gold, new Vector2(0f, 4f), new Vector2(520f, 90f));
            heroTitle = Txt(root, "Title", "", 30, new Color(0.75f, 0.85f, 1f), new Vector2(0f, -140f), new Vector2(800f, 50f));
            heroDesc = Txt(root, "Desc", "", 30, Color.white, new Vector2(0f, -205f), new Vector2(820f, 90f));
            heroDesc.supportRichText = true;
            var sh = heroDesc.gameObject.AddComponent<Shadow>(); sh.effectDistance = new Vector2(2f, -2f);

            // 아래: 캐릭터 카드 판
            var tray = Img(root, "CardTray", skin ? skin.panel : null, new Vector2(0f, -440f), new Vector2(940f, 330f));
            if (skin && skin.panel) tray.type = Image.Type.Sliced; else tray.color = new Color(0f, 0f, 0f, 0.45f);
            const int Cols = 4;
            const float W = 190f, H = 230f, Gap = 18f;
            float x0 = -(Cols - 1) * (W + Gap) * 0.5f;
            for (int i = 0; i < data.heroes.Length; i++)
            {
                var h = data.heroes[i];
                var pos = new Vector2(x0 + (i % Cols) * (W + Gap), -440f - (i / Cols) * (H + Gap));
                var frame = Img(root, "Card_" + h.id, skin ? skin.card : null, pos, new Vector2(W, H));
                const float Ppu = 2.2f; // 카드 테두리 그림을 카드 크기에 맞게 얇게
                if (skin && skin.card) { frame.type = Image.Type.Sliced; frame.pixelsPerUnitMultiplier = Ppu; }
                frame.raycastTarget = true; // 눌러야 고를 수 있음

                // 테두리 안쪽 창: 여기 밖으로 나간 그림은 잘림
                var window = new GameObject("Window", typeof(RectTransform), typeof(RectMask2D)) { layer = 5 };
                window.transform.SetParent(frame.transform, false);
                Place((RectTransform)window.transform, Vector2.zero, new Vector2(W - 22f, H - 50f));

                // 얼굴: 창을 꽉 채우고(비율 유지) 넘치는 쪽은 잘림
                var face = Img(window.transform, "Face", h.portrait, Vector2.zero, Vector2.zero);
                Stretch(face.rectTransform);
                if (h.portrait)
                {
                    var ff = face.gameObject.AddComponent<AspectRatioFitter>();
                    ff.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    ff.aspectRatio = h.portrait.rect.width / h.portrait.rect.height;
                }
                else face.color = new Color(0.2f, 0.22f, 0.35f);

                // 카드엔 그림만 (이름은 위 이름표에 나옴)
                var dim = Img(window.transform, "Lock", null, Vector2.zero, Vector2.zero);
                Stretch(dim.rectTransform);
                dim.color = new Color(0f, 0f, 0f, 0.55f);
                var lt = Txt(dim.transform, "LockText", h.lockText, 28, Color.white, Vector2.zero, new Vector2(W, 80f));

                // 테두리를 맨 위에 한 번 더 (가운데는 비움) → 그림이 테두리 아래로 깔끔히 들어감
                if (skin && skin.card)
                {
                    var border = Img(frame.transform, "Border", skin.card, Vector2.zero, Vector2.zero);
                    Stretch(border.rectTransform);
                    border.type = Image.Type.Sliced; border.fillCenter = false; border.pixelsPerUnitMultiplier = Ppu;
                }
                dim.gameObject.SetActive(!h.unlocked);
                var btn = frame.gameObject.AddComponent<Button>();
                var def = h;
                btn.onClick.AddListener(() => { Sound.Play(Sfx.Button); Select(def); });
                cards.Add((h, frame, dim, lt));
            }

            sortieButton = Btn(root, "Sortie", "출전", skin ? skin.buttonGold : null, new Vector2(120f, -790f), new Vector2(440f, 160f), 60);
            sortieButton.onClick.AddListener(Sortie);
            var back = Btn(root, "Back", "뒤로", skin ? skin.buttonNavy : null, new Vector2(-250f, -790f), new Vector2(220f, 140f), 42);
            back.onClick.AddListener(() => Go(heroPanel, stagePanel, Style.Slide, true));
        }

        void Select(HeroDef h)
        {
            if (h == null) return;
            heroFull.sprite = h.fullBody ? h.fullBody : h.portrait;
            heroFull.color = h.unlocked ? Color.white : new Color(0.25f, 0.25f, 0.3f, 1f);
            heroFull.enabled = heroFull.sprite;
            // 해금된 영웅은 실제 3D 모델을 돌려서 보여줌 (없으면 2D 원화)
            bool show3D = h.unlocked && ShowPreview(h.ModelFor(SaveData.SelectedSkin(h.id)));
            BuildSkinChips(h);
            heroModelView.enabled = show3D;
            if (show3D) heroFull.enabled = false;
            heroName.text = h.displayName;
            heroTitle.text = h.title;
            heroDesc.text = h.unlocked ? h.description : h.description + "\n\n<color=#FFD36A>" + h.lockText + "</color>";
            heroDesc.supportRichText = true;
            if (h.unlocked) selected = h.id;
            sortieButton.interactable = h.unlocked;
            foreach (var c in cards)
            {
                bool on = c.def == h;
                c.frame.color = on ? Gold : Color.white;
                var border = c.frame.transform.Find("Border");
                if (border) border.GetComponent<Image>().color = on ? Gold : Color.white;
                c.frame.transform.localScale = Vector3.one * (on ? 1.08f : 1f);
            }
        }

        void Sortie()
        {
            if (string.IsNullOrEmpty(selected)) return;
            SaveData.SelectedHero = selected;
            sortieButton.interactable = false;
            // 구름(또는 페이드)이 화면을 다 덮은 뒤에 창을 닫아야 그 사이 로비 화면이 비치지 않음
            ui.fade.transform.SetAsLastSibling();
            gm.StartRun(() => { Close(heroPanel); Close(stagePanel); });
        }

        // ───────── 스킨 고르기 (오른쪽 세로 버튼) ─────────

        void BuildSkinChips(HeroDef h)
        {
            if (!skinRow)
            {
                var go = new GameObject("SkinRow", typeof(RectTransform)) { layer = 5 };
                go.transform.SetParent(heroPanel.transform, false);
                skinRow = (RectTransform)go.transform;
                Place(skinRow, new Vector2(400f, 470f), new Vector2(200f, 400f));
            }
            foreach (Transform c in skinRow) Destroy(c.gameObject);
            skinChips.Clear();
            bool any = h.unlocked && h.skins != null && h.skins.Length > 0;
            skinRow.gameObject.SetActive(any);
            if (!any) return;

            var title = Txt(skinRow, "Label", "스킨", 30, Gold, new Vector2(0f, 170f), new Vector2(200f, 50f));
            title.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0.1f, 0.8f);
            AddSkinChip(h, "", "기본", 0);
            for (int i = 0; i < h.skins.Length; i++)
                if (h.skins[i] != null) AddSkinChip(h, h.skins[i].id, h.skins[i].unlocked ? h.skins[i].displayName : "잠김", i + 1, h.skins[i].unlocked);
            RefreshSkinChips(h);
        }

        void AddSkinChip(HeroDef h, string skinId, string label, int index, bool unlocked = true)
        {
            var b = Btn(skinRow, "Skin_" + (skinId == "" ? "default" : skinId), label, skin ? skin.buttonNavy : null,
                new Vector2(0f, 100f - index * 90f), new Vector2(190f, 80f), 30);
            b.interactable = unlocked;
            b.onClick.AddListener(() =>
            {
                var cur = h.Skin(SaveData.SelectedSkin(h.id));
                if ((cur != null ? cur.id : "") == skinId || skinSwapping) return; // 이미 입은 스킨이면 아무것도 안 함
                StartCoroutine(SkinSwap(h, skinId));
            });
            skinChips.Add((skinId, b.GetComponent<Image>()));
        }

        void RefreshSkinChips(HeroDef h)
        {
            var cur = h.Skin(SaveData.SelectedSkin(h.id));
            string curId = cur != null ? cur.id : "";
            foreach (var (id, img) in skinChips)
            {
                bool on = id == curId;
                // 고른 스킨은 금색 버튼 + 진한 글씨, 나머지는 남색 버튼 + 흰 글씨
                if (skin) img.sprite = on ? skin.buttonGold : skin.buttonNavy;
                img.color = Color.white;
                img.transform.localScale = Vector3.one * (on ? 1.06f : 1f);
                var label = img.GetComponentInChildren<Text>();
                if (label) label.color = on ? new Color(0.28f, 0.1f, 0f) : Color.white;
            }
        }

        // ───────── 스킨 교체 연출 ─────────
        // ① 모델이 빠르게 돌며 작아짐 → ② 빛 기둥·발밑 고리·반짝이가 터지는 순간 새 스킨으로 바뀜
        // → ③ 통통 튀듯 커지며(살짝 넘쳤다 제자리) 돌다가 원래 회전으로

        bool skinSwapping;

        System.Collections.IEnumerator SkinSwap(HeroDef h, string skinId)
        {
            skinSwapping = true;
            Sound.Play(Sfx.Button);
            var tt = previewTurntable;

            // ① 작아지며 빨리 돎
            const float Shrink = 0.16f;
            for (float t = 0f; t < Shrink; t += Time.unscaledDeltaTime)
            {
                float k = t / Shrink;
                if (tt)
                {
                    tt.localScale = Vector3.one * Mathf.Lerp(1f, 0.05f, k * k);
                    tt.Rotate(0f, 1100f * Time.unscaledDeltaTime, 0f, Space.World);
                }
                yield return null;
            }

            // ② 바꿔 입는 순간: 빛 터짐
            SaveData.SetSelectedSkin(h.id, skinId);
            ShowPreview(h.ModelFor(skinId));
            RefreshSkinChips(h);
            tt = previewTurntable;
            StartCoroutine(SwapBurst());
            Sound.Play(Sfx.Heal);

            // ③ 통통 튀며 커짐 (뒤로 살짝 넘침), 회전은 점점 느려짐
            const float Grow = 0.42f;
            for (float t = 0f; t < Grow; t += Time.unscaledDeltaTime)
            {
                float k = t / Grow;
                const float c1 = 1.9f, c3 = c1 + 1f;
                float back = 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f); // easeOutBack
                if (tt)
                {
                    tt.localScale = Vector3.one * Mathf.Max(0.05f, back);
                    tt.Rotate(0f, Mathf.Lerp(900f, 30f, k) * Time.unscaledDeltaTime, 0f, Space.World);
                }
                yield return null;
            }
            if (tt) tt.localScale = Vector3.one;
            skinSwapping = false;
        }

        /// <summary>빛 기둥 + 발밑 고리 + 반짝이 (UI 위에서, 시간 정지와 무관)</summary>
        System.Collections.IEnumerator SwapBurst()
        {
            var root = heroPanel.transform;
            int at = heroModelView ? heroModelView.transform.GetSiblingIndex() + 1 : root.childCount;

            var pillar = Img(root, "SwapPillar", SoftEllipse(), new Vector2(0f, 400f), new Vector2(260f, 900f));
            var ring = Img(root, "SwapRing", SoftEllipse(), new Vector2(0f, 72f), new Vector2(380f, 100f));
            var flash = Img(root, "SwapFlash", SoftEllipse(), new Vector2(0f, 300f), new Vector2(200f, 200f));
            pillar.transform.SetSiblingIndex(at);
            ring.transform.SetSiblingIndex(at);
            flash.transform.SetSiblingIndex(at + 2);

            var sparks = new List<(RectTransform rt, Image img, Vector2 vel, float spin)>();
            for (int i = 0; i < 18; i++)
            {
                var sz = Random.Range(16f, 34f);
                var sp = Img(root, "SwapSpark", SoftEllipse(), new Vector2(Random.Range(-60f, 60f), Random.Range(120f, 420f)), new Vector2(sz, sz));
                sp.transform.SetSiblingIndex(at + 2);
                sp.color = Random.value < 0.5f ? new Color(1f, 0.92f, 0.55f, 1f) : new Color(0.75f, 0.95f, 1f, 1f);
                float a = Random.Range(0f, Mathf.PI * 2f);
                sparks.Add((sp.rectTransform, sp, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(250f, 650f), Random.Range(-1f, 1f)));
            }

            const float Dur = 0.65f;
            for (float t = 0f; t < Dur; t += Time.unscaledDeltaTime)
            {
                float k = t / Dur;
                float dt = Time.unscaledDeltaTime;
                // 빛 기둥: 가늘게 솟았다가 넓어지며 사라짐
                pillar.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(120f, 520f, k), Mathf.Lerp(700f, 1000f, k));
                pillar.color = new Color(1f, 0.97f, 0.85f, 0.85f * (1f - k) * Mathf.Min(1f, k * 8f));
                // 발밑 고리: 퍼져 나가며 흐려짐
                ring.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(380f, 900f, k), Mathf.Lerp(100f, 240f, k));
                ring.color = new Color(1f, 0.85f, 0.4f, 0.9f * (1f - k));
                // 섬광: 순간 크게 번쩍
                float f = Mathf.Clamp01(k / 0.35f);
                flash.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(150f, 700f, f);
                flash.color = new Color(1f, 1f, 1f, 0.95f * (1f - f));
                // 반짝이: 퍼져 나가며 작아짐
                foreach (var (rt, img, vel, spin) in sparks)
                {
                    rt.anchoredPosition += vel * dt * (1f - k * 0.7f);
                    rt.localScale = Vector3.one * Mathf.Lerp(1.2f, 0.2f, k);
                    var c = img.color; c.a = 1f - k * k; img.color = c;
                }
                yield return null;
            }
            Destroy(pillar.gameObject); Destroy(ring.gameObject); Destroy(flash.gameObject);
            foreach (var sp in sparks) Destroy(sp.rt.gameObject);
        }

        // ───────── 3D 미리보기 ─────────

        void Update()
        {
            bool on = heroPanel && heroPanel.activeInHierarchy && heroModelView && heroModelView.enabled;
            if (previewCam) previewCam.enabled = on;
            if (on && previewTurntable && (!modelDrag || modelDrag.AutoSpinAllowed)) previewTurntable.Rotate(0f, SpinSpeed * Time.unscaledDeltaTime, 0f, Space.World);
        }

        void BuildPreviewStage()
        {
            previewRoot = new GameObject("HeroPreviewStage").transform;
            previewRoot.position = new Vector3(0f, -1000f, 0f); // 게임 카메라에 안 보이는 곳
            previewTurntable = new GameObject("Turntable").transform;
            previewTurntable.SetParent(previewRoot, false);
            if (modelDrag) modelDrag.target = previewTurntable;

            const float ViewHeight = 2.8f; // 화면 세로에 담을 높이 (m) — 작을수록 캐릭터가 크게 보임
            // MSAA 렌더텍스처는 일부 기기·에뮬레이터(블루스택)에서 지원한다고 해 놓고 안 그려짐 → 쓰지 않음.
            // 대신 화면보다 1.5배 크게 그려서 줄이므로 가장자리는 충분히 부드럽다.
            var desc = new RenderTextureDescriptor(Mathf.RoundToInt(ModelViewSize.x * 1.5f), Mathf.RoundToInt(ModelViewSize.y * 1.5f), RenderTextureFormat.ARGB32, 24) { msaaSamples = 1 };
            previewRT = new RenderTexture(desc) { name = "HeroPreviewRT" };
            previewRT.Create();
            var camGo = new GameObject("PreviewCamera");
            camGo.transform.SetParent(previewRoot, false);
            camGo.transform.localPosition = new Vector3(0f, ViewHeight * 0.5f - 0.05f, 8f);
            camGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // 모델 정면(+Z)을 바라봄
            previewCam = camGo.AddComponent<Camera>();
            previewCam.orthographic = true;
            previewCam.orthographicSize = ViewHeight * 0.5f;
            previewCam.nearClipPlane = 1f;
            previewCam.farClipPlane = 16f;
            previewCam.clearFlags = CameraClearFlags.SolidColor;
            previewCam.backgroundColor = new Color(0f, 0f, 0f, 0f); // 투명 → 뒤 배경이 보임
            previewCam.targetTexture = previewRT;
            previewCam.enabled = false;
            var data = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            heroModelView.texture = previewRT;
        }

        /// <summary>Player 프리팹 안의 영웅 모델을 복사해 자세를 고정하고 돌림판에 올림</summary>
        bool ShowPreview(string modelName)
        {
            if (string.IsNullOrEmpty(modelName) || gm.config.player == null) return false;
            if (!previewModels.TryGetValue(modelName, out var go))
            {
                var model = gm.config.player.model ? gm.config.player.model : gm.config.player.transform;
                var src = model.Find(modelName);
                if (!src) return false;
                if (!previewRoot) BuildPreviewStage();
                go = Instantiate(src.gameObject, previewTurntable);
                go.name = "Preview_" + modelName;
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                foreach (var ca in go.GetComponentsInChildren<CharacterAnim>(true)) Destroy(ca);
                var shadow = go.transform.Find("SimpleShadow");
                if (shadow) Destroy(shadow.gameObject);
                go.SetActive(true);
                var anim = go.GetComponentInChildren<Animator>();
                if (anim)
                {
                    anim.Play("idle", 0, PoseTime);
                    anim.Update(0f);
                    anim.speed = 0f; // 자세 고정
                }
                previewModels[modelName] = go;
            }
            foreach (var kv in previewModels) kv.Value.SetActive(kv.Key == modelName);
            return true;
        }

        void OnDestroy()
        {
            if (previewRT) previewRT.Release();
            if (previewRoot) Destroy(previewRoot.gameObject);
        }

        // ───────── 공통 ─────────

        void Open(GameObject panel)
        {
            panel.SetActive(true);
            panel.transform.SetAsLastSibling(); // 로비 패널보다 위 (출전할 땐 닫은 뒤 페이드가 돈다)
        }

        void Close(GameObject panel)
        {
            if (panel) panel.SetActive(false);
            ResetPanel(panel);
        }

        // ───────── 화면 전환 연출 ─────────
        // 타이틀 ↔ 스테이지: 타이틀이 앞으로 확 다가오며(확대) 사라지고, 스테이지가 살짝 작은 데서 커지며 나타남 + 빛 번쩍
        // 스테이지 ↔ 캐릭터: 옆으로 밀어내기 (앞으로 갈 땐 왼쪽으로, 뒤로 갈 땐 오른쪽으로)
        // 시간 정지(로비)와 무관하게 unscaled 시간으로 움직이고, 도는 동안 버튼은 눌리지 않음

        enum Style { Zoom, Slide }
        bool transitioning;
        const float ZoomTime = 0.38f, SlideTime = 0.34f, ScreenW = 1080f;

        void Go(GameObject from, GameObject to, Style style, bool back)
        {
            if (transitioning || !to) return;
            StartCoroutine(Transition(from, to, style, back));
        }

        static CanvasGroup Group(GameObject g)
        {
            var cg = g.GetComponent<CanvasGroup>();
            return cg ? cg : g.AddComponent<CanvasGroup>();
        }

        static void SetX(GameObject g, float x)
        {
            var rt = (RectTransform)g.transform;
            rt.offsetMin = new Vector2(x, rt.offsetMin.y);
            rt.offsetMax = new Vector2(x, rt.offsetMax.y);
        }

        static void ResetPanel(GameObject g)
        {
            if (!g) return;
            g.transform.localScale = Vector3.one;
            SetX(g, 0f);
            var cg = g.GetComponent<CanvasGroup>();
            if (cg) { cg.alpha = 1f; cg.interactable = true; cg.blocksRaycasts = true; }
        }

        System.Collections.IEnumerator Transition(GameObject from, GameObject to, Style style, bool back)
        {
            transitioning = true;
            var fromCg = from ? Group(from) : null;
            var toCg = Group(to);
            if (fromCg) fromCg.interactable = false;
            toCg.interactable = false;

            bool toIsLobby = to == ui.lobbyPanel;
            to.SetActive(true);
            // 그려지는 순서: 들어오는 화면이 위. 단 타이틀로 돌아갈 땐 타이틀이 밑에 있고 스테이지가 걷혀 나가야 함
            if (!toIsLobby) to.transform.SetAsLastSibling();
            Sound.Play(Sfx.Button);

            if (style == Style.Zoom)
            {
                // back=false: 타이틀(확대·사라짐) → 스테이지(0.9→1, 나타남)
                // back=true : 스테이지(1→0.9, 사라짐) → 타이틀(1.25→1, 나타남)
                Image flash = null;
                if (!back)
                {
                    flash = Img(ui.canvas.transform, "ZoomFlash", SoftEllipse(), Vector2.zero, new Vector2(200f, 200f));
                    flash.transform.SetAsLastSibling();
                }
                for (float t = 0f; t < ZoomTime; t += Time.unscaledDeltaTime)
                {
                    float k = t / ZoomTime;
                    float e = 1f - Mathf.Pow(1f - k, 3f);
                    if (!back)
                    {
                        if (from) { from.transform.localScale = Vector3.one * Mathf.Lerp(1f, 1.3f, e); fromCg.alpha = 1f - e; }
                        to.transform.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, e);
                        toCg.alpha = Mathf.Clamp01(k * 1.6f);
                        float f = Mathf.Clamp01(k / 0.5f);
                        flash.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(300f, 2600f, f);
                        flash.color = new Color(1f, 0.97f, 0.88f, 0.75f * Mathf.Sin(f * Mathf.PI));
                    }
                    else
                    {
                        if (from) { from.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.9f, e); fromCg.alpha = 1f - e; }
                        to.transform.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, e);
                        toCg.alpha = 1f; // 타이틀은 밑에 깔려 있고 위의 스테이지가 걷히며 드러남
                    }
                    yield return null;
                }
                if (flash) Destroy(flash.gameObject);
            }
            else
            {
                // 앞으로: 새 화면이 오른쪽에서 들어오고 이전 화면은 왼쪽으로 밀려남. 뒤로: 반대
                float dir = back ? -1f : 1f;
                toCg.alpha = 1f;
                for (float t = 0f; t < SlideTime; t += Time.unscaledDeltaTime)
                {
                    float k = t / SlideTime;
                    float e = 1f - Mathf.Pow(1f - k, 3f);
                    SetX(to, Mathf.Lerp(ScreenW * dir, 0f, e));
                    if (from) SetX(from, Mathf.Lerp(0f, -ScreenW * dir * 0.35f, e)); // 밀려나는 화면은 불투명 유지 (밑의 타이틀이 비치지 않게)
                    yield return null;
                }
            }

            // 마무리: 나간 화면은 끄고(타이틀은 계속 켜 둠 — 스테이지 밑에 깔림) 모두 원래 크기·위치로
            if (from && from != ui.lobbyPanel) from.SetActive(false);
            ResetPanel(from);
            ResetPanel(to);
            if (toIsLobby && from) from.SetActive(false);
            transitioning = false;
        }

        static readonly Vector2 Center = new(0.5f, 0.5f);
        static readonly Vector2 Top = new(0.5f, 1f);

        GameObject Panel(string name, Color bg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)) { layer = 5 };
            go.transform.SetParent(ui.canvas.transform, false);
            Stretch((RectTransform)go.transform);
            var img = go.GetComponent<Image>();
            img.color = bg;
            img.raycastTarget = true;
            go.AddComponent<RectMask2D>();
            go.SetActive(false);
            return go;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static RectTransform Place(RectTransform rt, Vector2 pos, Vector2 size, Vector2? anchor = null)
        {
            var a = anchor ?? Center;
            rt.anchorMin = rt.anchorMax = a;
            rt.pivot = Center;
            // 위/아래에 붙인 것은 그 가장자리 기준 위치로
            rt.anchoredPosition = a == Top ? new Vector2(pos.x, pos.y - 960f) : pos;
            rt.sizeDelta = size;
            return rt;
        }

        Image Img(Transform parent, string name, Sprite s, Vector2 pos, Vector2 size, Vector2? anchor = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)) { layer = 5 };
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = s;
            img.raycastTarget = false;
            Place((RectTransform)go.transform, pos, size, anchor);
            return img;
        }

        static Sprite softEllipse;

        /// <summary>가운데가 진하고 가장자리로 갈수록 투명해지는 동그라미 (그림자용, 한 번만 만듦)</summary>
        static Sprite SoftEllipse()
        {
            if (softEllipse) return softEllipse;
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a; // 가운데부터 가장자리까지 넓게 흐려짐 (페더 크게)
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            softEllipse = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            return softEllipse;
        }

        /// <summary>좌우만 9분할된 그림(알약/버튼)을 낮게 쓸 때 양끝 장식이 세로로 찌그러지지 않게 같은 비율로 줄임</summary>
        static void FitSliced(Image img, float height)
        {
            img.type = Image.Type.Sliced;
            if (img.sprite && height > 0f) img.pixelsPerUnitMultiplier = Mathf.Max(1f, img.sprite.rect.height / height);
        }

        Text Txt(Transform parent, string name, string text, int size, Color c, Vector2 pos, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text)) { layer = 5 };
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = skin && skin.font ? skin.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = text;
            t.fontSize = size;
            t.color = c;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            Place((RectTransform)go.transform, pos, box);
            return t;
        }

        Button Btn(Transform parent, string name, string label, Sprite s, Vector2 pos, Vector2 size, int fontSize, Vector2? anchor = null)
        {
            var img = Img(parent, name, s, pos, size);
            if (anchor.HasValue)
            {
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = anchor.Value;
                rt.anchoredPosition = pos;
            }
            if (s) FitSliced(img, size.y); else img.color = new Color(0.2f, 0.25f, 0.45f);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            var t = Txt(img.transform, "Label", label, fontSize, s == (skin ? skin.buttonGold : null) ? new Color(0.28f, 0.1f, 0f) : Color.white, Vector2.zero, size);
            if (name != "Prev" && name != "Next") b.onClick.AddListener(() => Sound.Play(Sfx.Button));
            return b;
        }
    }
}
