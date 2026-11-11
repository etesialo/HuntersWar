using System.Collections.Generic;
using UnityEngine;

namespace Archer
{
    public enum OrbKind { Fire, Frost, Poison, Lightning }

    /// <summary>
    /// 구체 스킬 모음.
    /// - 고리에는 최대 6개까지만 돈다. 같은 구체를 다시 고르면 개수 대신 위력이 세진다 (레벨 1~3).
    /// - 화염: 닿으면 폭발 (주변 피해) / 얼음: 지나간 자리에 냉기 장판 (둔화) / 독: 독 웅덩이 꼬리 (중독)
    /// - 번개: 닿는 대신 주기적으로 근처 적에게 낙뢰 / 에너지: 빛을 모아 일직선 관통 광선
    /// - 구체능력: 확장(크기) · 가속(회전·빈도) · 사출(적에게 날아갔다 돌아옴) · 공명(원소 조합 보너스)
    /// </summary>
    public class PlayerOrbs : MonoBehaviour
    {
        PlayerController player;

        class Orb
        {
            public Transform t;
            public OrbKind kind;
            public Vector3 baseScale;
            public float cd;          // 번개 낙뢰 / 장판 떨어뜨리기 쿨다운
            // 사출
            public int launch;        // 0 = 고리, 1 = 날아가는 중, 2 = 돌아오는 중
            public float launchT;
            public Vector3 launchFrom;
            public Enemy launchTarget;
        }

        class Patch
        {
            public Transform t;
            public OrbKind kind;
            public float life, maxLife, radius, tick;
        }

        readonly List<Orb> orbs = new();
        readonly List<Patch> patches = new();
        readonly Dictionary<(Enemy, OrbKind), float> nextHit = new();
        static readonly Collider[] buf = new Collider[8];
        static readonly List<Enemy> chainExclude = new();
        float angle;

        // 레벨: 화염, 얼음, 독, 번개, 에너지 (0 = 없음)
        readonly int[] lv = new int[5];
        int[] counts = new int[4];
        /// <summary>구체 확장: 크기·도는 반경·닿는 범위 배율</summary>
        float sizeMul = 1f;
        int speedLv, launchLv;
        bool resonance;
        float launchCd = 2f;
        Vector3 energyBaseScale = Vector3.one;

        // 에너지 구체
        Transform energyOrb;
        int energyLevel;
        float energyCd;
        LineRenderer beam;
        float beamTime;

        public const int MaxRing = 6;
        const float Radius = 1.7f, Height = 0.7f, OrbHitRadius = 0.45f, HitInterval = 0.5f;
        const float BeamRange = 14f, BeamWidth = 0.7f, BeamShow = 0.35f;
        /// <summary>띠 그림 위아래에 빛 여백이 있어서 보이는 굵기는 판정보다 넓게</summary>
        const float BeamVisual = 3.4f;
        const float FireBlastRadius = 1.6f, StrikeRange = 6f;

        static readonly Color FrostCol = new(0.25f, 0.7f, 1f);
        static readonly Color PoisonCol = new(0.35f, 0.95f, 0.1f);
        static readonly Color LightningCol = new(0.55f, 0.6f, 1f);
        static readonly Color EnergyCol = new(0.4f, 0.85f, 1f); // 흰 중심 + 청록 빛 (기공탄 느낌)

        void Awake() => player = GetComponent<PlayerController>();

        // ───────── 설정 ─────────

        /// <summary>레벨 1/2/3 → 위력 1 / 1.5 / 2 배</summary>
        static float LvMul(int l) => l <= 0 ? 0f : 1f + 0.5f * (l - 1);
        /// <summary>공명: 구체가 2종 이상이면 모든 구체 피해 +20%</summary>
        float ResMul => resonance && KindCount >= 2 ? 1.2f : 1f;
        int KindCount { get { int n = 0; foreach (var l in lv) if (l > 0) n++; return n; } }
        /// <summary>가속: 회전 +30%/레벨</summary>
        float SpinMul => 1f + 0.3f * speedLv;
        /// <summary>가속: 쿨다운·타격 간격 -15%/레벨</summary>
        float CdMul => 1f - 0.15f * speedLv;

        /// <summary>
        /// fire~energy: 각 구체 레벨, size/speed/launch: 구체능력 레벨, res: 공명 보유.
        /// 바뀐 게 있을 때만 구체를 다시 만든다.
        /// </summary>
        public void Configure(int fire, int frost, int poison, int lightning, int energy, int sizeLevel, int speedLevel, int launchLevel, bool res)
        {
            lv[0] = fire; lv[1] = frost; lv[2] = poison; lv[3] = lightning; lv[4] = energy;
            sizeMul = 1f + 0.25f * sizeLevel;
            speedLv = speedLevel;
            launchLv = launchLevel;
            resonance = res;

            // 고리 자리: 에너지 구체가 있으면 한 자리 차지, 나머지를 원소마다 고르게 (원소당 최대 2개)
            int kinds = 0;
            for (int k = 0; k < 4; k++) if (lv[k] > 0) kinds++;
            int free = MaxRing - (energy > 0 ? 1 : 0);
            int per = kinds > 0 ? Mathf.Clamp(free / kinds, 1, 2) : 0;
            var want = new int[4];
            for (int k = 0; k < 4; k++) want[k] = lv[k] > 0 ? per : 0;

            bool changed = false;
            for (int i = 0; i < 4; i++) if (want[i] != counts[i]) changed = true;
            if (changed)
            {
                counts = want;
                Rebuild();
            }
            if (energy != energyLevel)
            {
                energyLevel = energy;
                if (energyLevel > 0 && !energyOrb)
                {
                    energyOrb = MakeSpriteOrb("EnergyOrb", 3, EnergyCol, 0.42f);
                    energyBaseScale = energyOrb.localScale;
                }
                if (energyLevel <= 0 && energyOrb) { Destroy(energyOrb.gameObject); energyOrb = null; }
            }
        }

        public void ResetHits()
        {
            nextHit.Clear();
            foreach (var p in patches) if (p.t) Destroy(p.t.gameObject);
            patches.Clear();
            foreach (var o in orbs) { o.launch = 0; o.launchTarget = null; }
        }

        void Rebuild()
        {
            foreach (var o in orbs) if (o.t) Destroy(o.t.gameObject);
            orbs.Clear();
            // 종류를 번갈아 섞어서 고리에 고르게 배치 (화염, 얼음, 독, 번개, 화염, ...)
            var left = (int[])counts.Clone();
            bool any = true;
            while (any)
            {
                any = false;
                for (int k = 0; k < 4; k++)
                {
                    if (left[k] <= 0) continue;
                    left[k]--;
                    any = true;
                    var t = MakeOrb((OrbKind)k);
                    orbs.Add(new Orb { kind = (OrbKind)k, t = t, baseScale = t.localScale, cd = Random.Range(0.2f, 0.8f) });
                }
            }
        }

        Transform MakeOrb(OrbKind kind)
        {
            if (kind == OrbKind.Fire)
            {
                var fx = GameManager.I.config.fireOrbFx;
                if (fx)
                {
                    var f = Instantiate(fx);
                    f.name = "FireOrb";
                    return f.transform;
                }
                return MakeGlowOrb("FireOrb", new Color(1f, 0.5f, 0.15f), 0.45f);
            }
            return kind switch
            {
                OrbKind.Frost => MakeSpriteOrb("FrostOrb", 0, FrostCol, 0.42f),
                OrbKind.Poison => MakeSpriteOrb("PoisonOrb", 1, PoisonCol, 0.42f),
                _ => MakeSpriteOrb("LightningOrb", 2, LightningCol, 0.4f),
            };
        }

        /// <summary>
        /// 화염 구체 연출(소용돌이 그림 + 빛 입자)을 복사해 그림만 바꾼 구체. 불꽃 입자는 끄고 빛은 속성 색으로.
        /// texIndex: GameConfig.orbTextures 순서 (얼음, 독, 번개, 에너지). 그림이 없으면 빛나는 공으로 대신함
        /// </summary>
        Transform MakeSpriteOrb(string name, int texIndex, Color c, float fallbackSize)
        {
            var cfg = GameManager.I.config;
            var fx = cfg.fireOrbFx;
            var tex = cfg.orbTextures != null && texIndex < cfg.orbTextures.Length ? cfg.orbTextures[texIndex] : null;
            if (!fx || !tex) return MakeGlowOrb(name, c, fallbackSize);

            var o = Instantiate(fx);
            o.name = name;
            var sprite = o.transform.Find("Sprite");
            if (sprite && sprite.TryGetComponent<Renderer>(out var r))
            {
                var m = new Material(r.sharedMaterial) { mainTexture = tex };
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                r.sharedMaterial = m;
            }
            var flames = o.transform.Find("Flames");
            if (flames) flames.gameObject.SetActive(false); // 불꽃 조각은 화염 전용
            var glow = o.transform.Find("Glow");
            if (glow && glow.TryGetComponent<ParticleSystem>(out var ps))
            {
                var main = ps.main;
                main.startColor = new Color(c.r, c.g, c.b, main.startColor.color.a);
            }
            return o.transform;
        }

        static Material unlitBase;

        /// <summary>밝게 빛나는 공 (그림이 없을 때 대신)</summary>
        Transform MakeGlowOrb(string name, Color c, float size)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            o.name = name;
            Destroy(o.GetComponent<Collider>());
            o.transform.localScale = Vector3.one * size;
            if (!unlitBase)
            {
                var sh = Shader.Find("Universal Render Pipeline/Unlit");
                unlitBase = new Material(sh ? sh : Shader.Find("Sprites/Default"));
            }
            var r = o.GetComponent<Renderer>();
            var m = new Material(unlitBase);
            var hdr = c * 1.25f; hdr.a = 1f;
            m.color = hdr;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", hdr);
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return o.transform;
        }

        // ───────── 매 프레임 ─────────

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || player == null) return;
            if (player.IsDead)
            {
                SetVisible(false);
                return;
            }
            SetVisible(true);
            UpdateRing(dt);
            UpdateLaunch(dt);
            UpdatePatches(dt);
            UpdateEnergy(dt);
        }

        bool visible = true;
        void SetVisible(bool v)
        {
            if (visible == v) return;
            visible = v;
            foreach (var o in orbs) if (o.t) o.t.gameObject.SetActive(v);
            if (energyOrb) energyOrb.gameObject.SetActive(v);
        }

        Vector3 RingPos(int slot, int slots) =>
            transform.position + Quaternion.Euler(0f, angle + 360f * slot / slots, 0f) * Vector3.forward * (Radius * sizeMul) + Vector3.up * Height;

        void UpdateRing(float dt)
        {
            int slots = orbs.Count + (energyOrb ? 1 : 0);
            if (slots == 0) return;
            angle += 200f * SpinMul * dt;
            float atk = player.Attack;
            // 에너지 구체는 고리의 마지막 자리에서 같이 돈다 (닿아도 피해는 없음, 광선 담당)
            if (energyOrb) energyOrb.position = RingPos(orbs.Count, slots);
            for (int i = 0; i < orbs.Count; i++)
            {
                var orb = orbs[i];
                orb.t.rotation = Quaternion.Euler(0f, -angle * 2.5f, 0f); // 소용돌이 그림이 빙글빙글 돈다
                orb.t.localScale = orb.baseScale * sizeMul;
                if (orb.launch != 0) continue; // 사출 중엔 UpdateLaunch 가 움직임
                var p = RingPos(i, slots);
                orb.t.position = p;

                // 얼음·독: 지나간 자리에 장판을 남김
                if (orb.kind == OrbKind.Frost || orb.kind == OrbKind.Poison)
                {
                    orb.cd -= dt;
                    if (orb.cd <= 0f)
                    {
                        orb.cd = 0.3f;
                        DropPatch(orb.kind, new Vector3(p.x, 0.06f, p.z));
                    }
                }
                // 번개: 닿는 대신 주기적으로 근처 적에게 낙뢰
                if (orb.kind == OrbKind.Lightning)
                {
                    orb.cd -= dt;
                    if (orb.cd <= 0f)
                    {
                        var e = Nearest(p, StrikeRange * sizeMul);
                        if (e != null)
                        {
                            Strike(p, e, atk);
                            orb.cd = (lv[3] >= 3 ? 0.8f : lv[3] == 2 ? 1.1f : 1.4f) * CdMul;
                        }
                        else orb.cd = 0.2f;
                    }
                    continue;
                }

                int n = Physics.OverlapSphereNonAlloc(p, OrbHitRadius * sizeMul, buf, ~0, QueryTriggerInteraction.Collide);
                for (int j = 0; j < n; j++)
                {
                    var e = buf[j].GetComponentInParent<Enemy>();
                    if (e == null || !e.IsActive) continue;
                    var key = (e, orb.kind);
                    if (nextHit.TryGetValue(key, out float t) && Time.time < t) continue;
                    nextHit[key] = Time.time + HitInterval * CdMul;
                    HitWith(orb.kind, e, atk, p);
                }
            }
        }

        /// <summary>구체가 적에게 닿았을 때 (사출로 날아가 맞혔을 때도)</summary>
        void HitWith(OrbKind kind, Enemy e, float atk, Vector3 at)
        {
            float mul = ResMul;
            switch (kind)
            {
                case OrbKind.Fire:
                {
                    float m = LvMul(lv[0]) * mul;
                    // 공명(화염+얼음): 얼어 있거나 느려진 적에게는 증기 폭발 (1.6배)
                    bool steam = resonance && lv[1] > 0 && e.IsChilled;
                    if (steam) m *= 1.6f;
                    e.TakeDamage(atk * 0.5f * m, steam, DamageColors.Fire);
                    FireBlast(e, atk * 0.4f * m, steam);
                    break;
                }
                case OrbKind.Frost: // 느려짐 + 가끔 빙결
                    e.ApplyHit(new ShotData { damage = atk * 0.3f * LvMul(lv[1]) * mul, frost = true, fromPlayer = true });
                    break;
                case OrbKind.Poison: // 중독 누적
                    e.ApplyHit(new ShotData { damage = atk * 0.3f * LvMul(lv[2]) * mul, poison = true, fromPlayer = true });
                    break;
                case OrbKind.Lightning:
                    Strike(at, e, atk);
                    break;
            }
        }

        /// <summary>화염 구체 폭발: 주변 적에게 피해 + 불 타격 연출을 크게</summary>
        void FireBlast(Enemy center, float dmg, bool steam)
        {
            var at = center.transform.position;
            float r = FireBlastRadius * sizeMul * (steam ? 1.3f : 1f);
            var arrow = GameManager.I.config.arrow;
            var fx = arrow ? (arrow.hitFire ? arrow.hitFire : arrow.hitSpark) : null;
            if (fx)
            {
                var s = Pool.Spawn(fx, at + Vector3.up * 0.4f, Quaternion.identity);
                s.transform.localScale = Vector3.one * r * 0.9f;
                s.Play(steam ? new Color(0.85f, 0.95f, 1f) : Color.white);
            }
            foreach (var e in GameManager.I.stage.Enemies.ToArray())
            {
                if (e == null || e == center || !e.IsActive) continue;
                if (Combat.Flat(e.transform.position - at).sqrMagnitude > r * r) continue;
                e.TakeDamage(dmg, false, DamageColors.Fire);
            }
        }

        /// <summary>번개 낙뢰: 구체에서 적으로 번개가 꽂히고 주변으로 튐 (공명: 중독된 적이면 한 번 더 튐)</summary>
        void Strike(Vector3 from, Enemy e, float atk)
        {
            float dmg = atk * 0.7f * LvMul(Mathf.Max(1, lv[3])) * ResMul;
            LightningArc.Spawn(from, e.transform.position + Vector3.up * 0.6f);
            e.TakeDamage(dmg, false, DamageColors.Lightning);
            chainExclude.Clear();
            chainExclude.Add(e);
            LightningArc.Chain(e, dmg, chainExclude);
            if (resonance && lv[2] > 0 && e.IsPoisoned) LightningArc.Chain(e, dmg, chainExclude);
            Sound.Play(Sfx.Stun);
        }

        // ───────── 냉기 장판 · 독 웅덩이 ─────────

        void DropPatch(OrbKind kind, Vector3 at)
        {
            var cfg = GameManager.I.config;
            int tex = kind == OrbKind.Frost ? 0 : 1;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = kind == OrbKind.Frost ? "FrostPatch" : "PoisonPuddle";
            Destroy(q.GetComponent<Collider>());
            q.transform.SetPositionAndRotation(at, Quaternion.Euler(90f, Random.Range(0f, 360f), 0f));
            float radius = 0.75f * sizeMul;
            q.transform.localScale = Vector3.one * radius * 2.4f;
            var r = q.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = PatchMat(tex, cfg);
            int l = lv[kind == OrbKind.Frost ? 1 : 2];
            float life = kind == OrbKind.Frost ? 1.0f + 0.4f * l : 1.4f + 0.5f * l;
            patches.Add(new Patch { t = q.transform, kind = kind, life = life, maxLife = life, radius = radius, tick = 0f });
        }

        static readonly Material[] patchMats = new Material[2];

        static Material PatchMat(int tex, GameConfig cfg)
        {
            if (patchMats[tex]) return patchMats[tex];
            var fx = cfg.fireOrbFx ? cfg.fireOrbFx.transform.Find("Sprite") : null;
            var t = cfg.orbTextures != null && tex < cfg.orbTextures.Length ? cfg.orbTextures[tex] : null;
            Material m;
            if (fx && fx.TryGetComponent<Renderer>(out var fr) && t)
            {
                m = new Material(fr.sharedMaterial) { mainTexture = t };
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            }
            else m = new Material(Shader.Find("Sprites/Default")) { color = tex == 0 ? FrostCol : PoisonCol };
            patchMats[tex] = m;
            return m;
        }

        void UpdatePatches(float dt)
        {
            if (patches.Count == 0) return;
            float atk = player.Attack;
            for (int i = patches.Count - 1; i >= 0; i--)
            {
                var p = patches[i];
                p.life -= dt;
                if (p.life <= 0f || !p.t)
                {
                    if (p.t) Destroy(p.t.gameObject);
                    patches.RemoveAt(i);
                    continue;
                }
                // 처음엔 커지고 끝에선 작아지며 사라짐 (가산 재질이라 크기로 흐려짐을 표현)
                float k = p.life / p.maxLife;
                float s = Mathf.Min(1f, (1f - k) * 6f) * Mathf.Lerp(0.4f, 1f, k);
                p.t.localScale = Vector3.one * p.radius * 2.4f * s;
                p.t.Rotate(0f, 0f, 40f * dt, Space.Self);

                p.tick -= dt;
                if (p.tick > 0f) continue;
                p.tick = 0.25f;
                foreach (var e in GameManager.I.stage.Enemies)
                {
                    if (e == null || !e.IsActive) continue;
                    if (Combat.Flat(e.transform.position - p.t.position).sqrMagnitude > p.radius * p.radius) continue;
                    if (p.kind == OrbKind.Frost) e.Chill(0.5f);
                    else e.AddPoison(atk * 0.15f * LvMul(lv[2]) * ResMul);
                }
            }
        }

        // ───────── 사출 (구체가 적에게 날아갔다 돌아옴) ─────────

        const float LaunchOut = 0.25f, LaunchBack = 0.3f;

        void UpdateLaunch(float dt)
        {
            if (launchLv > 0 && orbs.Count > 0)
            {
                launchCd -= dt;
                if (launchCd <= 0f)
                {
                    launchCd = (launchLv >= 2 ? 2f : 3f) * CdMul;
                    var o = orbs[Random.Range(0, orbs.Count)];
                    var target = o.launch == 0 ? Nearest(o.t.position, 9f) : null;
                    if (target != null)
                    {
                        o.launch = 1; o.launchT = 0f; o.launchFrom = o.t.position; o.launchTarget = target;
                    }
                }
            }

            int slots = orbs.Count + (energyOrb ? 1 : 0);
            for (int i = 0; i < orbs.Count; i++)
            {
                var o = orbs[i];
                if (o.launch == 0) continue;
                o.launchT += dt;
                if (o.launch == 1)
                {
                    var to = o.launchTarget && o.launchTarget.IsActive ? o.launchTarget.transform.position + Vector3.up * Height : o.launchFrom;
                    float k = Mathf.Clamp01(o.launchT / LaunchOut);
                    o.t.position = Vector3.Lerp(o.launchFrom, to, k * k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.8f;
                    if (k >= 1f)
                    {
                        if (o.launchTarget && o.launchTarget.IsActive)
                            HitWith(o.kind, o.launchTarget, player.Attack * 1.5f, o.t.position); // 사출 명중은 1.5배
                        o.launch = 2; o.launchT = 0f; o.launchFrom = o.t.position;
                    }
                }
                else
                {
                    float k = Mathf.Clamp01(o.launchT / LaunchBack);
                    o.t.position = Vector3.Lerp(o.launchFrom, RingPos(i, slots), 1f - (1f - k) * (1f - k));
                    if (k >= 1f) { o.launch = 0; o.launchTarget = null; }
                }
            }
        }

        // ───────── 에너지 구체 ─────────

        // 광선 상태
        enum BeamPhase { Idle, Charge, Fire }
        BeamPhase phase;
        float phaseTime;
        Enemy beamTarget;
        Vector3 beamStart, beamDir;
        float beamLen;
        ParticleSystem sparks;

        const float ChargeTime = 0.35f;   // 구체가 부풀며 빛을 모으는 시간
        const float ExtendTime = 0.12f;   // 광선이 구체에서 끝까지 뻗어 나가는 시간

        void UpdateEnergy(float dt)
        {
            if (!energyOrb) return;
            energyOrb.rotation = Quaternion.Euler(0f, -Time.time * 300f, 0f);
            float swell = 1f;

            switch (phase)
            {
                case BeamPhase.Idle:
                    energyCd -= dt;
                    if (energyCd <= 0f)
                    {
                        beamTarget = Nearest(energyOrb.position, BeamRange);
                        if (beamTarget == null) energyCd = 0.2f;
                        else { phase = BeamPhase.Charge; phaseTime = 0f; }
                    }
                    break;

                case BeamPhase.Charge:
                {
                    phaseTime += dt;
                    float k = Mathf.Clamp01(phaseTime / ChargeTime);
                    swell = 1f + 0.7f * k * k + Mathf.Sin(phaseTime * 60f) * 0.06f * k; // 부풀며 떨림
                    // 주변에서 빛 알갱이가 구체로 빨려 들어감
                    if (Random.value < 0.6f) EmitInward(energyOrb.position);
                    if (k >= 1f)
                    {
                        if (beamTarget == null || !beamTarget.IsActive) beamTarget = Nearest(energyOrb.position, BeamRange);
                        if (beamTarget == null) { phase = BeamPhase.Idle; energyCd = 0.2f; break; }
                        StartBeam(beamTarget);
                        phase = BeamPhase.Fire;
                        phaseTime = 0f;
                    }
                    break;
                }

                case BeamPhase.Fire:
                {
                    phaseTime += dt;
                    swell = Mathf.Lerp(1.5f, 1f, Mathf.Clamp01(phaseTime / 0.2f));
                    float grow = Mathf.Clamp01(phaseTime / ExtendTime);
                    float ease = 1f - (1f - grow) * (1f - grow);
                    float fade = Mathf.Clamp01((phaseTime - ExtendTime) / BeamShow);
                    float w = BeamWidth * BeamVisual * sizeMul * Mathf.Lerp(1f, 0.15f, fade * fade);
                    beam.SetPosition(0, beamStart);
                    beam.SetPosition(1, beamStart + beamDir * Mathf.Max(0.05f, beamLen * ease));
                    beam.widthMultiplier = w;
                    var c = new Color(1f, 1f, 1f, 1f - fade);
                    beam.startColor = c; beam.endColor = c;
                    // 광선을 따라 빛 입자가 흩날림
                    if (fade < 0.6f) EmitAlong(beamStart, beamDir, beamLen * ease, 3);
                    if (fade >= 1f)
                    {
                        beam.enabled = false;
                        phase = BeamPhase.Idle;
                        energyCd = (energyLevel >= 3 ? 1.3f : energyLevel == 2 ? 1.7f : 2.2f) * CdMul;
                    }
                    break;
                }
            }
            energyOrb.localScale = energyBaseScale * sizeMul * swell;
        }

        Enemy Nearest(Vector3 from, float range)
        {
            Enemy best = null;
            float bd = range * range;
            foreach (var e in GameManager.I.stage.Enemies)
            {
                if (e == null || !e.IsActive) continue;
                float d = Combat.Flat(e.transform.position - from).sqrMagnitude;
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        /// <summary>목표 쪽으로 일직선 광선: 그 선 위의 적 모두에게 피해 (벽은 통과하지 않음)</summary>
        void StartBeam(Enemy target)
        {
            var start = energyOrb.position;
            var flatDir = Combat.Flat(target.transform.position - start);
            if (flatDir.sqrMagnitude < 0.0001f) flatDir = transform.forward;
            flatDir.Normalize();
            float len = BeamRange;
            // 벽에 막히면 거기까지
            var origin = new Vector3(start.x, 0.6f, start.z);
            if (Physics.Raycast(origin, flatDir, out var wh, BeamRange, ~0, QueryTriggerInteraction.Collide))
                if (wh.collider.GetComponent<Wall>() != null) len = wh.distance;

            float dmg = player.Attack * (energyLevel >= 3 ? 1.8f : energyLevel == 2 ? 1.4f : 1.1f) * ResMul;
            foreach (var e in GameManager.I.stage.Enemies.ToArray())
            {
                if (e == null || !e.IsActive) continue;
                var to = Combat.Flat(e.transform.position - origin);
                float along = Vector3.Dot(to, flatDir);
                if (along < 0f || along > len) continue;
                float side = (to - flatDir * along).magnitude;
                if (side > BeamWidth * sizeMul + 0.4f) continue;
                e.TakeDamage(dmg, false, EnergyCol);
            }

            if (!beam) beam = MakeBeam();
            beamStart = start;
            beamDir = flatDir;
            beamLen = len;
            beam.SetPosition(0, start);
            beam.SetPosition(1, start + flatDir * 0.05f);
            beam.enabled = true;
            beam.widthMultiplier = BeamWidth * BeamVisual * sizeMul;
            beam.startColor = Color.white; beam.endColor = Color.white;
            EmitMuzzle(start, flatDir);
            Sound.Play(Sfx.Shoot);
        }

        // ───────── 빛 입자 ─────────

        static readonly Color[] SparkCols =
        {
            new(1f, 1f, 1f), new(0.5f, 0.95f, 1f), new(0.3f, 0.6f, 1f), new(1f, 0.75f, 0.3f), new(1f, 0.45f, 0.3f),
        };

        ParticleSystem Sparks()
        {
            if (sparks) return sparks;
            var go = new GameObject("EnergySparks");
            sparks = go.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            var em = sparks.emission; em.enabled = false;
            var sh = sparks.shape; sh.enabled = false;
            var col = sparks.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // 화염 구체의 빛(동그란 번짐) 재질을 그대로 빌려 씀
            var fx = GameManager.I.config.fireOrbFx;
            var glow = fx ? fx.transform.Find("Glow") : null;
            if (glow && glow.TryGetComponent<ParticleSystemRenderer>(out var gr) && gr.sharedMaterial) r.sharedMaterial = gr.sharedMaterial;
            else r.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            sparks.Play();
            return sparks;
        }

        void Emit(Vector3 pos, Vector3 vel, float size, float life, Color c)
        {
            var ep = new ParticleSystem.EmitParams
            {
                position = pos, velocity = vel, startSize = size * sizeMul, startLifetime = life, startColor = c,
                applyShapeToPosition = false,
            };
            Sparks().Emit(ep, 1);
        }

        /// <summary>충전: 주변에서 구체 쪽으로 빨려 드는 알갱이</summary>
        void EmitInward(Vector3 center)
        {
            var off = Random.onUnitSphere * Random.Range(0.8f, 1.3f) * sizeMul;
            Emit(center + off, -off * 3.2f, Random.Range(0.12f, 0.22f), 0.3f, SparkCols[Random.Range(0, 3)]);
        }

        /// <summary>발사 순간: 구체에서 앞쪽으로 퍼지는 섬광 + 알갱이</summary>
        void EmitMuzzle(Vector3 pos, Vector3 dir)
        {
            Emit(pos, Vector3.zero, 2.2f, 0.18f, new Color(0.8f, 0.95f, 1f, 1f)); // 큰 섬광
            for (int i = 0; i < 26; i++)
            {
                var v = (dir * Random.Range(2f, 8f) + Random.insideUnitSphere * 4f);
                Emit(pos, v, Random.Range(0.12f, 0.3f), Random.Range(0.25f, 0.5f), SparkCols[Random.Range(0, SparkCols.Length)]);
            }
        }

        /// <summary>광선 위 아무 데서나 옆으로 튀는 빛 알갱이</summary>
        void EmitAlong(Vector3 start, Vector3 dir, float len, int count)
        {
            var side = Vector3.Cross(Vector3.up, dir);
            for (int i = 0; i < count; i++)
            {
                var pos = start + dir * Random.Range(0f, len) + side * Random.Range(-0.3f, 0.3f) * sizeMul + Vector3.up * Random.Range(-0.2f, 0.2f);
                var v = side * Random.Range(-2.5f, 2.5f) + Vector3.up * Random.Range(0.5f, 2f) + dir * Random.Range(0f, 2f);
                Emit(pos, v, Random.Range(0.1f, 0.25f), Random.Range(0.3f, 0.6f), SparkCols[Random.Range(0, SparkCols.Length)]);
            }
        }

        LineRenderer MakeBeam()
        {
            var go = new GameObject("EnergyBeam");
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.numCapVertices = 0;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch; // 띠 그림을 길이 방향으로 늘림 → 곧은 일자 광선
            var cfg = GameManager.I.config;
            Material mat = null;
            // 화염 구체 그림과 같은 가산(빛 더하기) 재질에 광선 띠 그림만 바꿔 끼움
            var fx = cfg.fireOrbFx ? cfg.fireOrbFx.transform.Find("Sprite") : null;
            if (fx && fx.TryGetComponent<Renderer>(out var fr) && cfg.energyBeam)
            {
                mat = new Material(fr.sharedMaterial) { mainTexture = cfg.energyBeam };
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", cfg.energyBeam);
            }
            lr.sharedMaterial = mat ? mat : new Material(Shader.Find("Sprites/Default"));
            lr.startColor = Color.white;
            lr.endColor = Color.white;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.enabled = false;
            return lr;
        }

        void OnDestroy()
        {
            foreach (var o in orbs) if (o.t) Destroy(o.t.gameObject);
            if (energyOrb) Destroy(energyOrb.gameObject);
            if (beam) Destroy(beam.gameObject);
            if (sparks) Destroy(sparks.gameObject);
            foreach (var pt in patches) if (pt.t) Destroy(pt.t.gameObject);
        }
    }
}
