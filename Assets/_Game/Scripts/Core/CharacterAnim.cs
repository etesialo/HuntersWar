using UnityEngine;

namespace Archer
{
    /// <summary>
    /// WAF 캐릭터 모델용 애니메이션 구동기. 컨트롤러에는 idle / move / attack / die 상태만 있고
    /// 전환은 전부 코드가 CrossFade 로 한다 (에디터의 CharacterModels 가 컨트롤러를 만든다).
    /// </summary>
    public class CharacterAnim : MonoBehaviour
    {
        static readonly int IdleId = Animator.StringToHash("idle");
        static readonly int MoveId = Animator.StringToHash("move");
        static readonly int AttackId = Animator.StringToHash("attack");
        static readonly int DieId = Animator.StringToHash("die");

        [Tooltip("공격 모션을 끝까지 안 보고 이동/대기로 돌아가는 최대 시간")]
        public float attackHold = 0.45f;
        [Tooltip("공격 클립을 이 지점부터 재생 (0~1, 클립 길이에 대한 비율). 앞의 준비 동작을 건너뛰고 바로 겨누기")]
        [Range(0f, 1f)] public float attackStartNormalized;
        [Tooltip("공격하는 동안 모델을 Y 축으로 이만큼 돌림 (옆으로 서서 쏘는 활 모션을 정면으로 맞출 때)")]
        public float attackYaw;

        Animator anim;
        int current;
        bool moving, dead;
        float attackTimer;
        float yawWeight;

        void Awake()
        {
            anim = GetComponentInChildren<Animator>();
        }

        void OnEnable()
        {
            current = 0;
        }

        public void SetMoving(bool value) => moving = value;

        /// <summary>빙결: 그 자세 그대로 멈춤</summary>
        public void SetFrozen(bool frozen)
        {
            if (anim) anim.speed = frozen ? 0f : 1f;
        }

        /// <summary>사망 모션 길이 (초). 클립 이름에 die 가 들어간 것</summary>
        public float DieLength
        {
            get
            {
                if (anim && anim.runtimeAnimatorController)
                    foreach (var c in anim.runtimeAnimatorController.animationClips)
                        if (c && c.name.Contains("die")) return c.length;
                return 0.8f;
            }
        }

        public void Attack()
        {
            if (dead || !anim) return;
            if (attackStartNormalized > 0f) anim.CrossFade(AttackId, 0.05f, 0, attackStartNormalized);
            else anim.CrossFadeInFixedTime(AttackId, 0.05f, 0, 0f);
            current = AttackId;
            attackTimer = attackHold;
        }

        public void Die()
        {
            if (dead || !anim) return;
            dead = true;
            anim.speed = 1f; // 얼어 있다가 죽어도 사망 모션은 움직이게
            anim.CrossFadeInFixedTime(DieId, 0.08f);
            current = DieId;
        }

        /// <summary>공격 중에만 모델을 attackYaw 만큼 부드럽게 돌렸다가 되돌림</summary>
        void UpdateYaw()
        {
            if (attackYaw == 0f) return;
            float target = !dead && attackTimer > 0f ? 1f : 0f;
            yawWeight = Mathf.MoveTowards(yawWeight, target, Time.deltaTime * 12f);
            transform.localRotation = Quaternion.Euler(0f, attackYaw * yawWeight, 0f);
        }

        public void ResetState()
        {
            dead = false;
            attackTimer = 0f;
            current = 0;
        }

        void Update()
        {
            UpdateYaw();
            if (dead || !anim) return;
            if (attackTimer > 0f)
            {
                attackTimer -= Time.deltaTime;
                // 공격 중에 움직이면 바로 이동 모션으로
                if (!moving) return;
                attackTimer = 0f;
            }
            int want = moving ? MoveId : IdleId;
            if (want == current) return;
            anim.CrossFadeInFixedTime(want, 0.12f);
            current = want;
        }
    }
}
