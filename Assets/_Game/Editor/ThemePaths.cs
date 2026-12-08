using UnityEditor;

namespace Archer.EditorTools
{
    /// <summary>
    /// 테마별 아트 폴더 규칙: Assets/_Game/Art/&lt;테마&gt;/Mesh, .../Lightmaps, 파일 이름은 "&lt;테마&gt;_" 로 시작.
    /// 지금 작업 중인 테마는 Current 하나만 바꾸면 굽기·셋업 도구가 그 폴더를 쓴다.
    /// </summary>
    public static class ThemePaths
    {
        public const string ArtRoot = "Assets/_Game/Art";
        /// <summary>현재 작업 테마 (가을숲)</summary>
        public const string Current = "Autumn";

        public static string Dir => $"{ArtRoot}/{Current}";
        public static string MeshDir => $"{Dir}/Mesh";
        public static string LightmapDir => $"{Dir}/Lightmaps";
        /// <summary>파일 이름 앞에 붙는 테마 접두사 ("Autumn_")</summary>
        public static string Prefix => Current + "_";

        /// <summary>Art/&lt;테마&gt;/Lightmaps 폴더가 없으면 만든다</summary>
        public static void EnsureLightmapDir()
        {
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder(ArtRoot, Current);
            if (!AssetDatabase.IsValidFolder(LightmapDir)) AssetDatabase.CreateFolder(Dir, "Lightmaps");
        }
    }
}
