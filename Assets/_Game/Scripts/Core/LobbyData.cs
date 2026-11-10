using UnityEngine;

namespace Archer
{
    /// <summary>캐릭터 선택 화면에 나오는 영웅 한 명</summary>
    [System.Serializable]
    public class HeroDef
    {
        public string id = "hero";
        public string displayName = "영웅";
        [Tooltip("이름 위 작은 글씨 (예: 숲의 사냥꾼)")] public string title = "";
        [TextArea(2, 5)] public string description = "";
        [Tooltip("카드에 들어가는 얼굴")] public Sprite portrait;
        [Tooltip("위쪽 크게 보이는 전신")] public Sprite fullBody;
        [Tooltip("Player 프리팹 Model 아래에서 켤 자식 이름 (비면 고를 수 없음)")] public string modelName = "";
        public bool unlocked = true;
        [Tooltip("잠겼을 때 카드에 쓰는 글")] public string lockText = "잠김";
        public Color cardColor = new(0.35f, 0.55f, 0.95f);
        [Tooltip("기본 모습 말고 고를 수 있는 스킨들")] public SkinDef[] skins;

        /// <summary>id 로 스킨 찾기 (없거나 잠겼으면 null → 기본 모습)</summary>
        public SkinDef Skin(string skinId)
        {
            if (skins == null || string.IsNullOrEmpty(skinId)) return null;
            foreach (var s in skins) if (s != null && s.id == skinId && s.unlocked) return s;
            return null;
        }

        /// <summary>고른 스킨까지 반영한 모델 이름</summary>
        public string ModelFor(string skinId)
        {
            var s = Skin(skinId);
            return s != null && !string.IsNullOrEmpty(s.modelName) ? s.modelName : modelName;
        }
    }

    /// <summary>영웅의 다른 모습 (모델만 바뀜, 능력은 같음)</summary>
    [System.Serializable]
    public class SkinDef
    {
        public string id = "skin";
        public string displayName = "스킨";
        [Tooltip("Player 프리팹 Model 아래 자식 이름")] public string modelName = "";
        public bool unlocked = true;
    }

    /// <summary>스테이지 화면에 나오는 챕터(테마) 하나</summary>
    [System.Serializable]
    public class ChapterDef
    {
        public int number = 1;
        public string displayName = "가을 숲";
        [Tooltip("화면 전체 배경 (섬 그림)")] public Sprite island;
        public bool unlocked = true;
        public string lockText = "이전 챕터 클리어 필요";
    }

    /// <summary>로비 → 스테이지 → 캐릭터 선택 흐름의 데이터 (영웅/챕터 목록)</summary>
    [CreateAssetMenu(menuName = "Archer/Lobby Data", fileName = "LobbyData")]
    public class LobbyData : ScriptableObject
    {
        public HeroDef[] heroes;
        public ChapterDef[] chapters;
        [Tooltip("캐릭터 선택 화면 배경 (9:16, 가운데쯤 단상)")]
        public Sprite heroSelectBg;

        public HeroDef Hero(string id)
        {
            if (heroes != null)
                foreach (var h in heroes) if (h != null && h.id == id) return h;
            return heroes != null && heroes.Length > 0 ? heroes[0] : null;
        }
    }
}
