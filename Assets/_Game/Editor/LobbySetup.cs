using UnityEditor;
using UnityEngine;

namespace Archer.EditorTools
{
    /// <summary>
    /// 스테이지 화면 / 캐릭터 선택 화면 데이터(LobbyData)를 만들고 GameConfig 에 연결한다.
    /// 그림은 Art/UI/Lobby. 이미 있으면 그림만 다시 연결하고 글/잠금 상태는 건드리지 않음 (직접 고친 값 보존).
    /// </summary>
    public static class LobbySetup
    {
        const string ArtDir = "Assets/_Game/Art/UI/Lobby/";
        const string DataPath = "Assets/_Game/Data/LobbyData.asset";
        const string ConfigPath = "Assets/_Game/Data/GameConfig.asset";

        [MenuItem("Archer/로비 화면 데이터 만들기 (스테이지·캐릭터 선택)", false, 31)]
        public static void Setup()
        {
            var data = AssetDatabase.LoadAssetAtPath<LobbyData>(DataPath);
            bool fresh = !data;
            if (fresh)
            {
                data = ScriptableObject.CreateInstance<LobbyData>();
                data.heroes = new[]
                {
                    new HeroDef { id = "luke", displayName = "루크", title = "붉은 스카프의 사냥꾼",
                        description = "가장 먼저 모험을 떠난 사냥꾼 소년.\n공격과 체력이 고르게 좋아\n어떤 스킬과도 잘 어울린다.",
                        modelName = "Hero", unlocked = true, cardColor = new Color(0.9f, 0.45f, 0.3f) },
                    new HeroDef { id = "lia", displayName = "세실", title = "깃털 모자의 궁수",
                        description = "바람처럼 빠른 손놀림의 소녀 궁수.\n활을 빠르게 연사한다.",
                        modelName = "", unlocked = false, lockText = "준비 중", cardColor = new Color(0.3f, 0.75f, 0.8f) },
                    new HeroDef { id = "locked3", displayName = "???", description = "아직 만나지 못한 영웅.", unlocked = false, lockText = "잠김" },
                    new HeroDef { id = "locked4", displayName = "???", description = "아직 만나지 못한 영웅.", unlocked = false, lockText = "잠김" },
                };
                data.chapters = new[]
                {
                    new ChapterDef { number = 1, displayName = "가을 숲", unlocked = true },
                    new ChapterDef { number = 2, displayName = "???", unlocked = false, lockText = "챕터 1 클리어 필요" },
                };
                AssetDatabase.CreateAsset(data, DataPath);
            }

            // 그림 연결 (파일이 있으면)
            foreach (var h in data.heroes)
            {
                if (h.id == "luke") { h.portrait = Spr("Hero_Kai_Portrait"); h.fullBody = Spr("Hero_Kai_Full"); }
                if (h.id == "lia") { h.portrait = Spr("Hero_Lia_Portrait"); h.fullBody = Spr("Hero_Lia_Full"); }
            }
            foreach (var c in data.chapters)
                if (!c.island) c.island = Spr("Lobby_Chapter1"); // 새 테마 그림이 생기기 전까진 챕터 1 섬을 어둡게 씀
            if (!data.heroSelectBg) data.heroSelectBg = Spr("Lobby_HeroSelectBG");
            EditorUtility.SetDirty(data);

            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            if (config) { config.lobby = data; EditorUtility.SetDirty(config); }
            AssetDatabase.SaveAssets();
            Debug.Log("[Archer] 로비 화면 데이터 " + (fresh ? "만듦" : "그림 다시 연결") + ": " + DataPath);
        }

        static Sprite Spr(string name)
        {
            var path = ArtDir + name + ".png";
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) return null;
            if (ti.textureType != TextureImporterType.Sprite || ti.mipmapEnabled)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.maxTextureSize = 2048;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
