using UnityEngine;
using UnityEngine.EventSystems;

namespace Archer
{
    /// <summary>
    /// UI 위를 좌우로 드래그하면 target 을 Y축으로 돌림 (캐릭터 선택 화면의 3D 모델).
    /// 손을 떼면 남은 속도로 조금 더 돌다가 멈추고, 잠시 뒤 자동 회전이 다시 시작됨 (AutoSpinAllowed).
    /// </summary>
    public class DragRotate : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerDownHandler
    {
        public Transform target;
        /// <summary>화면 1픽셀(캔버스 단위) 드래그당 회전 각도</summary>
        public float degreesPerPixel = 0.45f;
        /// <summary>손 뗀 뒤 관성이 줄어드는 정도 (클수록 빨리 멈춤)</summary>
        public float damping = 5f;
        /// <summary>손 뗀 뒤 자동 회전을 다시 시작하기까지 (초)</summary>
        public float resumeDelay = 2f;

        bool dragging;
        float velocity;   // 도/초
        float idle = 999f; // 마지막으로 만진 뒤 지난 시간
        Canvas canvas;

        /// <summary>지금 자동으로 돌려도 되는지 (드래그 중이거나 막 놓은 직후엔 false)</summary>
        public bool AutoSpinAllowed => !dragging && idle >= resumeDelay && Mathf.Abs(velocity) < 1f;

        void Awake() => canvas = GetComponentInParent<Canvas>();

        public void OnPointerDown(PointerEventData e)
        {
            velocity = 0f; // 누르면 바로 멈춤
            idle = 0f;
        }

        public void OnBeginDrag(PointerEventData e)
        {
            dragging = true;
            idle = 0f;
        }

        public void OnDrag(PointerEventData e)
        {
            if (!target) return;
            float scale = canvas ? canvas.scaleFactor : 1f;
            float deg = -e.delta.x / Mathf.Max(0.01f, scale) * degreesPerPixel;
            target.Rotate(0f, deg, 0f, Space.World);
            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
            velocity = Mathf.Lerp(velocity, deg / dt, 0.5f);
            idle = 0f;
        }

        public void OnEndDrag(PointerEventData e)
        {
            dragging = false;
            idle = 0f;
        }

        void Update()
        {
            if (dragging) return;
            float dt = Time.unscaledDeltaTime;
            idle += dt;
            if (Mathf.Abs(velocity) > 0.01f && target)
            {
                target.Rotate(0f, velocity * dt, 0f, Space.World);
                velocity = Mathf.Lerp(velocity, 0f, 1f - Mathf.Exp(-damping * dt));
            }
        }
    }
}
