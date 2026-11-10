using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Archer.EditorTools
{
    /// <summary>
    /// 새 주인공(Higgsfield/Tripo 로 만든 3D 모델, Art/Characters/Hero/*.glb)을 Player 프리팹에 넣는다.
    /// - GLB 4개(Idle/Run/Attack/Die)는 같은 뼈대라 애니메이션만 뽑아 .anim 으로 복사 (대기/달리기는 반복)
    /// - idle/move/attack/die 상태를 가진 Hero.controller 를 만든다 (CharacterAnim 이 이 이름으로 CrossFade)
    /// - Player/Model 아래 예전 WAF 모델(chr_betty1)은 끄고, 새 모델을 같은 자리에 넣는다 (그림자도 옮김)
    /// 다시 실행해도 같은 결과. 예전 모델로 되돌리려면 Hero 를 끄고 chr_betty1 을 켜면 된다.
    /// </summary>
    public static class HeroModelSetup
    {
        /// <summary>캐릭터 하나 설정 (GLB 폴더/파일 접두어/프리팹 안 이름/컨트롤러/머티리얼)</summary>
        enum BowStyle { Wood, Candy, Street }

        class Spec
        {
            public string dir, prefix, child, controller, material, label;
            /// <summary>활 모양: 기본 나무 / 캔디(지팡이사탕) / 스트리트(검정+형광)</summary>
            public BowStyle bow = BowStyle.Wood;
            public bool defaultActive;
        }

        static readonly Spec Luke = new() { dir = "Assets/_Game/Art/Characters/Hero", prefix = "Hero", child = "Hero",
            controller = "Assets/_Game/Art/Controllers/Hero.controller", material = "Assets/_Game/Art/Characters/Hero/M_Hero.mat", label = "루크", defaultActive = true };
        static readonly Spec Lia = new() { dir = "Assets/_Game/Art/Characters/Heroine", prefix = "Heroine", child = "Heroine",
            controller = "Assets/_Game/Art/Controllers/Heroine.controller", material = "Assets/_Game/Art/Characters/Heroine/M_Heroine.mat", label = "세실", defaultActive = false };

        // 스킨: 같은 방식으로 Player 프리팹 Model 아래 자식으로 들어가고, 기본은 꺼 둠
        static readonly Spec LukeStreet = new() { dir = "Assets/_Game/Art/Characters/HeroStreet", prefix = "HeroStreet", child = "HeroStreet",
            controller = "Assets/_Game/Art/Controllers/HeroStreet.controller", material = "Assets/_Game/Art/Characters/HeroStreet/M_HeroStreet.mat", label = "루크 스트리트 스킨", defaultActive = false, bow = BowStyle.Street };
        static readonly Spec CecilCandy = new() { dir = "Assets/_Game/Art/Characters/HeroineCandy", prefix = "HeroineCandy", child = "HeroineCandy",
            controller = "Assets/_Game/Art/Controllers/HeroineCandy.controller", material = "Assets/_Game/Art/Characters/HeroineCandy/M_HeroineCandy.mat", label = "세실 캔디 스킨", defaultActive = false, bow = BowStyle.Candy };

        [MenuItem("Archer/스킨 모델 추가 (루크 스트리트 · 세실 캔디)", false, 31)]
        public static void SetupSkins()
        {
            Build(LukeStreet);
            Build(CecilCandy);
        }

        /// <summary>활 메시/재질은 두 캐릭터가 같이 씀</summary>
        const string Dir = "Assets/_Game/Art/Characters/Hero";
        const string PlayerPath = "Assets/_Game/Prefabs/Player.prefab";
        /// <summary>모델 높이 약 0.95m → 예전 캐릭터(약 2m)보다 조금 크게</summary>
        const float Scale = 2.6f;
        /// <summary>활쏘기 클립(5초) 중 2.3초~4초가 겨누고 쏘는 구간: 거기서 시작해 4배속 (0.45초 안에 끝남)</summary>
        const float AttackSpeed = 4f;
        const float AttackStart = 2.3f;
        /// <summary>활 모션은 옆으로 서서 왼쪽(-X)을 겨누므로 공격 중에 모델을 90도 돌려 정면을 겨누게</summary>
        const float AttackYaw = 90f;
        /// <summary>머티리얼은 예전 베티 캐릭터 것을 복사해 텍스처만 바꿈 (몬스터와 같은 WAF 캐릭터 셰이더)</summary>
        const string BettyMat = "Assets/_Game/Art/WAF/01.WorkData/Characters/Player/chr_betty1/Materials/chr_betty1_01.mat";
        /// <summary>활 길이 (월드 m)</summary>
        const float BowLength = 1.0f;

        [MenuItem("Archer/주인공 모델 교체 (새 3D 영웅)", false, 30)]
        public static void Setup() => Build(Luke);

        [MenuItem("Archer/여자 주인공 모델 추가 (세실)", false, 30)]
        public static void SetupHeroine() => Build(Lia);

        static void Build(Spec sp)
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("플레이 중에는 할 수 없어요."); return; }
            var animDir = sp.dir + "/Anim";
            if (!AssetDatabase.IsValidFolder(animDir)) AssetDatabase.CreateFolder(sp.dir, "Anim");
            foreach (var n in new[] { "Idle", "Run", "Attack", "Die" }) UseMecanim($"{sp.dir}/{sp.prefix}_{n}.glb");

            var lower = sp.prefix.ToLowerInvariant();
            var idle = CopyClip(sp, "Idle", lower + "_idle", true);
            var run = CopyClip(sp, "Run", lower + "_move", true);
            var attack = CopyClip(sp, "Attack", lower + "_attack", false);
            var die = CopyClip(sp, "Die", lower + "_die", false);
            var ctrl = BuildController(sp.controller, idle, run, attack, die);

            var root = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                var model = root.transform.Find("Model");
                var old = model.Find("chr_betty1");
                var existing = model.Find(sp.child);
                if (existing) Object.DestroyImmediate(existing.gameObject);

                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{sp.dir}/{sp.prefix}_Idle.glb");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(src, model);
                go.name = sp.child;
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one * Scale;

                var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var ca = go.GetComponent<CharacterAnim>() ?? go.AddComponent<CharacterAnim>();
                ca.attackStartNormalized = attack ? AttackStart / attack.length : 0f;
                ca.attackYaw = AttackYaw;
                var mat = HeroMaterial(src, sp.material);
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    smr.updateWhenOffscreen = true; // 공격/사망 모션이 바운드 밖으로 나가도 안 사라지게
                    if (mat) smr.sharedMaterial = mat;
                }
                AttachBow(go.transform, sp.bow);

                // 바닥 그림자(동그란 원)는 예전 모델에서 가져옴
                if (old)
                {
                    var shadow = old.Find("SimpleShadow");
                    if (shadow && !go.transform.Find("SimpleShadow"))
                    {
                        var s = Object.Instantiate(shadow.gameObject, go.transform);
                        s.name = "SimpleShadow";
                        s.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                        s.transform.localRotation = shadow.localRotation;
                        s.transform.localScale = shadow.localScale * (old.localScale.x / Scale);
                    }
                    old.gameObject.SetActive(false);
                }
                // 기본으로 켜 둘 캐릭터는 루크 하나 (게임 중엔 캐릭터 선택 화면에서 고른 것만 켬)
                go.SetActive(sp.defaultActive);

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPath);
                Debug.Log($"[Archer] {sp.label} 모델을 Player 프리팹에 넣었어요 (Model/{sp.child}).");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }

        /// <summary>glTFast 가져오기 설정: 애니메이션을 Mecanim 으로 (기본은 Legacy)</summary>
        static void UseMecanim(string path)
        {
            var imp = AssetImporter.GetAtPath(path);
            if (!imp) return;
            var so = new SerializedObject(imp);
            var prop = so.FindProperty("importSettings.animationMethod");
            if (prop == null) return;
            int idx = System.Array.IndexOf(prop.enumNames, "Mecanim");
            if (idx < 0 || prop.enumValueIndex == idx) return;
            prop.enumValueIndex = idx;
            so.ApplyModifiedPropertiesWithoutUndo();
            imp.SaveAndReimport();
        }

        // ───────── 머티리얼: 베티 머티리얼 복사 + 텍스처 교체 ─────────

        static Material HeroMaterial(GameObject glb, string matPath)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat)
            {
                if (!AssetDatabase.CopyAsset(BettyMat, matPath)) { Debug.LogError("[Archer] 베티 머티리얼을 찾지 못했어요: " + BettyMat); return null; }
                mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            }
            // 같은 폴더에 UV 섬 패딩을 넣은 텍스처(T_<접두어>.png, 2048)가 있으면 그걸 쓰고,
            // 없으면 GLB 에 들어 있는 기본색 텍스처(4096 무압축)를 꺼내 쓴다
            var dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(glb)).Replace('\\', '/');
            var prefix = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(glb)).Split('_')[0];
            var padded = PaddedTexture($"{dir}/T_{prefix}.png");
            var tex = padded ? padded : AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(glb)).OfType<Texture2D>().FirstOrDefault();
            if (tex) mat.SetTexture("_MainTex", tex);
            mat.SetColor("_Color", Color.white);

            // 베티 머티리얼에 딸려 온 마스크/발광 맵은 베티의 UV 배치용이라 새 모델에선 얼룩이 됨 → 단색 마스크로 바꾸고 발광은 끔
            // 매트캡 마스크 RGBA 는 R/G/B/A 매트캡 중 어느 것을 쓸지: 몸 전체에 G(Toon_skin2) 를 고르게
            mat.SetTexture("_MatCapMask", SolidTexture("T_MatcapMask_Toon", new Color(0f, 1f, 0f, 0f)));
            mat.SetTexture("_MatCapWeightMask", SolidTexture("T_MatcapWeight_Full", Color.white));
            mat.SetTexture("_EmissionMap", null);
            mat.SetFloat("_UseEmission", 0f);
            mat.DisableKeyword("_USEEMISSION_ON");
            mat.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>4x4 단색 텍스처 (Art/Characters 에 한 번 만들어 두 캐릭터가 같이 씀)</summary>
        static Texture2D SolidTexture(string name, Color c)
        {
            var path = $"Assets/_Game/Art/Characters/{name}.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex) return tex;
            var t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var px = new Color[16]; for (int i = 0; i < px.Length; i++) px[i] = c;
            t.SetPixels(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.sRGBTexture = false;
            ti.alphaIsTransparency = false;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>패딩 텍스처 가져오기 설정: 2048, 모바일 압축, 밉맵 (패딩 덕에 멀리서도 섬끼리 색이 안 섞임)</summary>
        static Texture2D PaddedTexture(string path)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) return null;
            if (ti.maxTextureSize != 2048 || !ti.mipmapEnabled || ti.textureCompression != TextureImporterCompression.Compressed)
            {
                ti.textureType = TextureImporterType.Default;
                ti.maxTextureSize = 2048;
                ti.mipmapEnabled = true;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ───────── 활: 코드로 만든 가벼운 메시를 왼손 뼈에 붙임 ─────────

        static void AttachBow(Transform hero, BowStyle style = BowStyle.Wood)
        {
            var hand = hero.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "LeftHand");
            if (!hand) { Debug.LogWarning("[Archer] LeftHand 뼈를 못 찾아서 활을 못 붙였어요."); return; }
            var old = hand.Find("Bow");
            if (old) Object.DestroyImmediate(old.gameObject);

            var bow = new GameObject("Bow");
            bow.transform.SetParent(hand, false);
            float s = BowLength / Mathf.Max(hand.lossyScale.x, 1e-5f);
            bow.transform.localScale = Vector3.one * s;
            // 손 뼈의 위(+Y)는 팔 방향, 앞(+Z)은 겨눌 때 하늘쪽 → 활의 길이(Y)를 손 +Z 에, 휘는 쪽(Z)을 팔 방향(+Y)에
            bow.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            bow.transform.localPosition = new Vector3(0f, 0.06f / hand.lossyScale.x, 0f); // 손바닥 쪽으로 조금
            bow.AddComponent<MeshFilter>().sharedMesh = BowMesh();
            var r = bow.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            switch (style)
            {
                case BowStyle.Candy:
                {
                    // 분홍·흰 줄무늬가 감긴 지팡이사탕 활대 + 하늘색 리본 손잡이 + 양 끝 막대사탕
                    var stripe = StripeTexture("T_CandyStripe", new Color(1f, 0.42f, 0.66f), new Color(1f, 0.97f, 0.97f));
                    var limb = BowMat("M_BowCandy", Color.white, stripe);
                    r.sharedMaterials = new[] { limb, BowMat("M_BowCandyGrip", new Color(0.55f, 0.82f, 1f)), BowMat("M_BowCandyString", new Color(1f, 0.95f, 0.98f)) };
                    var pop = BowMat("M_BowCandyPop", new Color(1f, 0.5f, 0.72f), stripe);
                    BowTip(bow.transform, -0.5f, PrimitiveType.Sphere, new Vector3(0.13f, 0.13f, 0.05f), pop);
                    BowTip(bow.transform, 0.5f, PrimitiveType.Sphere, new Vector3(0.13f, 0.13f, 0.05f), pop);
                    break;
                }
                case BowStyle.Street:
                {
                    // 검정 활대 + 형광 라임 손잡이·시위·끝 장식 (현대식 컴파운드 보우 느낌)
                    var lime = BowMat("M_BowLime", new Color(0.75f, 1f, 0.1f));
                    r.sharedMaterials = new[] { BowMat("M_BowStreet", new Color(0.08f, 0.08f, 0.09f)), lime, lime };
                    BowTip(bow.transform, -0.5f, PrimitiveType.Cube, new Vector3(0.05f, 0.09f, 0.05f), lime);
                    BowTip(bow.transform, 0.5f, PrimitiveType.Cube, new Vector3(0.05f, 0.09f, 0.05f), lime);
                    break;
                }
                default:
                    r.sharedMaterials = new[] { BowMat("M_BowWood", new Color(0.55f, 0.32f, 0.16f)), BowMat("M_BowGrip", new Color(0.45f, 0.12f, 0.1f)), BowMat("M_BowString", new Color(0.95f, 0.9f, 0.8f)) };
                    break;
            }
        }

        /// <summary>활 끝(y=±0.5)에 붙는 장식 (콜라이더 없음, 그림자 없음)</summary>
        static void BowTip(Transform bow, float y, PrimitiveType type, Vector3 scale, Material mat)
        {
            var t = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(t.GetComponent<Collider>());
            t.name = "Tip";
            t.transform.SetParent(bow, false);
            float yy = Mathf.Sign(y) * 0.49f;
            t.transform.localPosition = new Vector3(0f, yy, 0.15f * (1f - 4f * yy * yy) - 0.02f * Mathf.Pow(2f * Mathf.Abs(yy), 6f));
            t.transform.localRotation = Quaternion.identity;
            t.transform.localScale = scale;
            var r = t.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>대각선 줄무늬 텍스처 (활대에 감기면 나선 무늬)</summary>
        static Texture2D StripeTexture(string name, Color a, Color b)
        {
            var path = $"{Dir}/{name}.png";
            if (!System.IO.File.Exists(path))
            {
                const int N = 64;
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                        tex.SetPixel(x, y, ((x + y) / 16) % 2 == 0 ? a : b);
                tex.Apply();
                System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material BowMat(string name, Color c, Texture2D tex = null)
        {
            var path = $"{Dir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", c);
            if (tex) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", new Vector2(1f, 6f)); }
            m.SetFloat("_Smoothness", tex ? 0.4f : 0.1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// 길이 1 (Y -0.5~0.5) 의 활. 활대는 +Z 쪽으로 휘고 끝으로 갈수록 가늘어짐, 가운데는 손잡이(다른 재질), 양 끝을 잇는 시위.
        /// 서브메시 0 = 나무, 1 = 손잡이, 2 = 시위
        /// </summary>
        static Mesh BowMesh()
        {
            var path = $"{Dir}/Bow.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh) { mesh = new Mesh { name = "Bow" }; AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear();
            var v = new System.Collections.Generic.List<Vector3>();
            var n = new System.Collections.Generic.List<Vector3>();
            uvs.Clear();
            var wood = new System.Collections.Generic.List<int>();
            var grip = new System.Collections.Generic.List<int>();
            var str = new System.Collections.Generic.List<int>();
            const int Seg = 18, Sides = 7;
            System.Func<float, Vector3> curve = y => new Vector3(0f, y, 0.15f * (1f - 4f * y * y) - 0.02f * Mathf.Pow(2f * Mathf.Abs(y), 6f));
            // 활대: 손잡이 구간(|y|<0.07)은 따로
            for (int part = 0; part < 3; part++)
            {
                float y0 = part == 0 ? -0.5f : part == 1 ? -0.07f : 0.07f;
                float y1 = part == 0 ? -0.07f : part == 1 ? 0.07f : 0.5f;
                Tube(v, n, part == 1 ? grip : wood, Seg / (part == 1 ? 3 : 1), Sides, y0, y1, curve,
                    y => Mathf.Lerp(0.032f, 0.012f, Mathf.Abs(y) / 0.5f) * (Mathf.Abs(y) < 0.07f ? 1.25f : 1f));
            }
            // 시위: 양 끝을 잇는 직선 (z = 끝점의 z)
            var a = curve(-0.49f); var b = curve(0.49f);
            Tube(v, n, str, 1, 4, -0.49f, 0.49f, y => new Vector3(0f, y, a.z), y => 0.004f);
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 3;
            mesh.SetTriangles(wood, 0); mesh.SetTriangles(grip, 1); mesh.SetTriangles(str, 2);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static readonly System.Collections.Generic.List<Vector2> uvs = new();

        static void Tube(System.Collections.Generic.List<Vector3> v, System.Collections.Generic.List<Vector3> n, System.Collections.Generic.List<int> tris,
                         int seg, int sides, float y0, float y1, System.Func<float, Vector3> center, System.Func<float, float> radius)
        {
            int start = v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float y = Mathf.Lerp(y0, y1, (float)i / seg);
                var c = center(y);
                var t = (center(Mathf.Min(y + 0.01f, 0.5f)) - center(Mathf.Max(y - 0.01f, -0.5f))).normalized;
                var side = Vector3.Cross(t, Vector3.forward).normalized;
                if (side == Vector3.zero) side = Vector3.right;
                var up = Vector3.Cross(side, t);
                float r = radius(y);
                for (int k = 0; k < sides; k++)
                {
                    float ang = k * Mathf.PI * 2f / sides;
                    var dir = side * Mathf.Cos(ang) + up * Mathf.Sin(ang);
                    v.Add(c + dir * r); n.Add(dir);
                    uvs.Add(new Vector2((float)k / sides, y + 0.5f)); // 둘레 / 길이 → 줄무늬가 나선으로 감김
                }
            }
            for (int i = 0; i < seg; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a0 = start + i * sides + k, a1 = start + i * sides + (k + 1) % sides;
                    int b0 = a0 + sides, b1 = a1 + sides;
                    tris.Add(a0); tris.Add(b0); tris.Add(a1);
                    tris.Add(a1); tris.Add(b0); tris.Add(b1);
                }
        }

        /// <summary>GLB 안의 클립을 .anim 으로 복사 (가져온 클립은 반복 설정을 저장할 수 없어서)</summary>
        static AnimationClip CopyClip(Spec sp, string kind, string name, bool loop)
        {
            var glb = $"{sp.prefix}_{kind}";
            var src = AssetDatabase.LoadAllAssetsAtPath($"{sp.dir}/{glb}.glb").OfType<AnimationClip>().FirstOrDefault();
            if (!src) { Debug.LogError($"[Archer] {glb}.glb 에 애니메이션이 없어요 (glTFast 가져오기 설정 Animation = Mecanim 확인)"); return null; }
            var path = $"{sp.dir}/Anim/{name}.anim";
            var clip = Object.Instantiate(src);
            clip.name = name;
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing) { EditorUtility.CopySerialized(clip, existing); Object.DestroyImmediate(clip); return existing; }
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        static AnimatorController BuildController(string controllerPath, AnimationClip idle, AnimationClip move, AnimationClip attack, AnimationClip die)
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath)
                       ?? AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var s in sm.states.ToArray()) sm.RemoveState(s.state);
            State(sm, "idle", idle, 1f);
            State(sm, "move", move, 1f);
            State(sm, "attack", attack, AttackSpeed);
            State(sm, "die", die, 1f);
            sm.defaultState = sm.states.First(s => s.state.name == "idle").state;
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static void State(AnimatorStateMachine sm, string name, AnimationClip clip, float speed)
        {
            var st = sm.AddState(name);
            st.motion = clip;
            st.speed = speed;
            st.writeDefaultValues = true;
        }
    }
}
