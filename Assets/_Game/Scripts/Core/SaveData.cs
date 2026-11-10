using UnityEngine;

namespace Archer
{
    /// <summary>기기에 남는 기록 (PlayerPrefs). 런이 끝날 때 Commit 으로 반영한다.</summary>
    public static class SaveData
    {
        const string KGold = "save.gold", KBest = "save.bestStage", KKills = "save.totalKills", KRuns = "save.runs";

        public static int Gold => PlayerPrefs.GetInt(KGold, 0);
        public static int BestStage => PlayerPrefs.GetInt(KBest, 0);
        public static int TotalKills => PlayerPrefs.GetInt(KKills, 0);
        public static int Runs => PlayerPrefs.GetInt(KRuns, 0);

        const string KHero = "save.hero", KChapter = "save.chapter";

        /// <summary>캐릭터 선택 화면에서 고른 영웅 id</summary>
        public static string SelectedHero
        {
            get => PlayerPrefs.GetString(KHero, "");
            set { PlayerPrefs.SetString(KHero, value); PlayerPrefs.Save(); }
        }

        /// <summary>영웅마다 고른 스킨 id ("" = 기본 모습)</summary>
        public static string SelectedSkin(string heroId) => PlayerPrefs.GetString("save.skin." + heroId, "");

        public static void SetSelectedSkin(string heroId, string skinId)
        {
            PlayerPrefs.SetString("save.skin." + heroId, skinId ?? "");
            PlayerPrefs.Save();
        }

        /// <summary>스테이지 화면에서 보고 있던 챕터 (0부터)</summary>
        public static int SelectedChapter
        {
            get => PlayerPrefs.GetInt(KChapter, 0);
            set { PlayerPrefs.SetInt(KChapter, value); PlayerPrefs.Save(); }
        }

        /// <summary>런 결과 반영. 최고 기록을 넘었으면 true</summary>
        public static bool Commit(int stage, int kills, int coins)
        {
            bool best = stage > BestStage;
            if (best) PlayerPrefs.SetInt(KBest, stage);
            PlayerPrefs.SetInt(KGold, Gold + coins);
            PlayerPrefs.SetInt(KKills, TotalKills + kills);
            PlayerPrefs.SetInt(KRuns, Runs + 1);
            PlayerPrefs.Save();
            return best;
        }
    }
}
