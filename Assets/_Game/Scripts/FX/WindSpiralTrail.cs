using System.Collections.Generic;
using UnityEngine;

namespace Archer
{
    /// <summary>
    /// 바람 화살 궤적: 날아온 길을 축으로 바람 줄기 몇 가닥이 나선형으로 감기며 따라온다 (회오리).
    /// 지나온 경로를 기록하고, 그 경로를 따라 원을 그리며 도는 점들로 LineRenderer 를 긋는다.
    /// 나선은 시간에 따라 계속 돌고, 꼬리 쪽은 가늘고 투명해진다.
    /// </summary>
    public class WindSpiralTrail : MonoBehaviour
    {
        [Tooltip("궤적이 남아 있는 시간 (초)")] public float life = 0.28f;
        [Tooltip("궤적 최대 길이 (m)")] public float maxLength = 3.4f;
        [Tooltip("나선 반지름 (머리 쪽, m)")] public float radius = 0.28f;
        [Tooltip("1m 당 감기는 바퀴 수")] public float turnsPerMeter = 1.6f;
        [Tooltip("초당 회전 바퀴 수")] public float spinSpeed = 3.5f;
        [Range(1, 4)] public int strands = 2;
        [Tooltip("한 가닥을 몇 점으로 그릴지")] public int points = 40;
        public Color color = new(0.88f, 1f, 0.96f, 0.95f);
        public float width = 0.07f;
        public Material material;

        struct P { public Vector3 pos; public float t; }
        readonly List<P> path = new();
        LineRenderer[] lines;
        Vector3[] buf;
        static Material fallback;

        void Awake() => Build();

        void Build()
        {
            if (lines != null) return;
            var mat = material;
            if (!mat)
            {
                if (!fallback) fallback = new Material(Shader.Find("Sprites/Default")) { name = "WindSpiralTrail (auto)" };
                mat = fallback;
            }
            lines = new LineRenderer[strands];
            for (int i = 0; i < strands; i++)
            {
                var go = new GameObject("Spiral" + i);
                go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.numCapVertices = 2;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.sharedMaterial = mat;
                lr.positionCount = 0;
                lr.startColor = new Color(color.r, color.g, color.b, 0f); // 꼬리
                lr.endColor = color;                                      // 머리
                lr.widthCurve = AnimationCurve.Linear(0f, width * 0.2f, 1f, width);
                lines[i] = lr;
            }
        }

        /// <summary>풀에서 다시 쏠 때: 예전 궤적 지우기</summary>
        public void ResetTrail()
        {
            Build();
            path.Clear();
            foreach (var l in lines) l.positionCount = 0;
        }

        void OnEnable() => ResetTrail();

        void LateUpdate()
        {
            float now = Time.time;
            var head = transform.position;
            if (path.Count == 0 || (head - path[path.Count - 1].pos).sqrMagnitude > 0.0004f)
                path.Add(new P { pos = head, t = now });
            while (path.Count > 0 && now - path[0].t > life) path.RemoveAt(0);
            float len = 0f;
            for (int i = path.Count - 1; i > 0; i--)
            {
                len += (path[i].pos - path[i - 1].pos).magnitude;
                if (len > maxLength) { path.RemoveRange(0, i - 1); break; }
            }
            Draw(now);
        }

        void Draw(float now)
        {
            if (path.Count < 2)
            {
                foreach (var l in lines) l.positionCount = 0;
                return;
            }
            float total = 0f;
            for (int i = 1; i < path.Count; i++) total += (path[i].pos - path[i - 1].pos).magnitude;
            if (total < 0.05f) { foreach (var l in lines) l.positionCount = 0; return; }

            var fwd = path[path.Count - 1].pos - path[0].pos;
            fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : transform.forward;
            var side = Vector3.Cross(Vector3.up, fwd);
            if (side.sqrMagnitude < 1e-6f) side = Vector3.right;
            side.Normalize();
            var up = Vector3.Cross(fwd, side);

            int n = Mathf.Max(4, points);
            if (buf == null || buf.Length != n) buf = new Vector3[n];
            float spin = now * spinSpeed * Mathf.PI * 2f;
            for (int s = 0; s < lines.Length; s++)
            {
                float phase = Mathf.PI * 2f * s / lines.Length;
                for (int k = 0; k < n; k++)
                {
                    float u = (float)k / (n - 1);       // 0 = 꼬리, 1 = 머리
                    float d = total * u;
                    var c = Sample(d);
                    // 머리 바로 앞은 좁게 모였다가 몸통 쪽에서 넓어지고 꼬리에서 다시 가늘어짐
                    float r = radius * Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI * 0.92f + 0.12f);
                    float a = (total - d) * turnsPerMeter * Mathf.PI * 2f + spin + phase;
                    buf[k] = c + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * r;
                }
                lines[s].positionCount = n;
                lines[s].SetPositions(buf);
            }
        }

        Vector3 Sample(float dist)
        {
            for (int i = 1; i < path.Count; i++)
            {
                float d = (path[i].pos - path[i - 1].pos).magnitude;
                if (dist <= d || i == path.Count - 1)
                    return Vector3.Lerp(path[i - 1].pos, path[i].pos, d > 1e-5f ? Mathf.Clamp01(dist / d) : 1f);
                dist -= d;
            }
            return path[path.Count - 1].pos;
        }
    }
}
