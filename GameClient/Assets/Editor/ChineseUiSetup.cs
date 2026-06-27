using System.IO;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore;
using UnityEngine.UI;

public static class ChineseUiSetup
{
    private const string SourceFontPath = "Assets/Fonts/NotoSansSC-VF.ttf";
    private const string FontAssetPath = "Assets/Fonts/NotoSansSC Dynamic SDF.asset";
    private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
    private const string MainScenePath = "Assets/Scenes/Main.unity";
    private const string AutoRunKey = "AceSquaredChineseFontSetupDone_v4";
    private const string PreloadCharacters =
        "FPS对战游戏开始设置退出返回用户名名称地图人数延迟继续玩家已连接服务器断开原因蓝队绿队死亡时可按选择职业你已被击倒击倒死亡坐标输入文字加载中确定灵敏度当前版本帧率爆头用了一二三四五六七八九十0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ:/.-_(){}[], ";

    private static readonly Dictionary<string, string> Translations = new Dictionary<string, string>
    {
        { "ACE SQUARED", "FPS对战游戏" },
        { "Ace Squared", "FPS对战游戏" },
        { "SERVER BROWSER", "开始游戏" },
        { "Server browser", "开始游戏" },
        { "server browser", "开始游戏" },
        { "OPTIONS", "设置" },
        { "Options", "设置" },
        { "options", "设置" },
        { "QUIT", "退出" },
        { "Quit", "退出" },
        { "quit", "退出" },
        { "CONNECT", "开始游戏" },
        { "Connect", "开始游戏" },
        { "connect", "开始游戏" },
        { "BACK", "返回" },
        { "Back", "返回" },
        { "back", "返回" },
        { "USERNAME", "用户名" },
        { "Username", "用户名" },
        { "Username...", "用户名..." },
        { "NAME", "名称" },
        { "Name", "名称" },
        { "MAP", "地图" },
        { "Map", "地图" },
        { "PLAYERS", "人数" },
        { "Players", "人数" },
        { "PING", "延迟" },
        { "Ping", "延迟" },
        { "continue", "继续" },
        { "PLAYER CONNECTED.", "玩家已连接。" },
        { "Disconnected from the server", "已从服务器断开" },
        { "disconnect", "断开连接" },
        { "reason:", "原因:" },
        { "Blue", "蓝队" },
        { "Green", "绿队" },
        { "(You can select class by hitting keys 1-4 while dead)", "死亡时可按 1-4 选择职业" },
        { "you were killed", "你已被击倒" },
        { "name                        k          d                  id", "名称                        击倒       死亡              ID" },
        { "fps: 1322", "帧率: 1322" },
        { "coords: ({0}, {1}, {2})", "坐标: ({0}, {1}, {2})" },
        { "Enter text...", "输入文字..." },
        { "Server address...", "服务器地址..." },
        { "loading_text_here", "加载中..." },
        { "ok", "确定" },
        { "Sensitivity:", "灵敏度:" },
        { "selected class: {0}", "当前职业: {0}" }
    };

    [InitializeOnLoadMethod]
    private static void AutoRunOnce()
    {
        EditorApplication.delayCall += () =>
        {
            if (SessionState.GetBool(AutoRunKey, false))
            {
                return;
            }

            SessionState.SetBool(AutoRunKey, true);
            Run();
        };
    }

    [MenuItem("Tools/Ace Squared/Setup Chinese Font")]
    public static void Run()
    {
        TMP_FontAsset chineseFont = EnsureChineseFontAsset();
        PreloadFontCharacters(chineseFont);
        AssetDatabase.ImportAsset(FontAssetPath, ImportAssetOptions.ForceUpdate);
        chineseFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        EnsureTmpFallback(chineseFont);
        ReplaceSceneUi(chineseFont);
        ReplacePrefabUi(chineseFont);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Chinese TMP font setup complete.");
    }

    private static TMP_FontAsset EnsureChineseFontAsset()
    {
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (existing != null)
        {
            return existing;
        }

        Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
        if (sourceFont == null)
        {
            throw new FileNotFoundException("Chinese font file was not found.", SourceFontPath);
        }

        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
            sourceFont,
            90,
            9,
            GlyphRenderMode.SDFAA,
            2048,
            2048,
            AtlasPopulationMode.Dynamic,
            true);

        if (fontAsset == null)
        {
            throw new FileNotFoundException("Unable to create Chinese TMP font asset.", SourceFontPath);
        }

        fontAsset.name = "NotoSansSC Dynamic SDF";
        AssetDatabase.CreateAsset(fontAsset, FontAssetPath);

        if (fontAsset.atlasTextures != null)
        {
            foreach (Texture2D texture in fontAsset.atlasTextures)
            {
                if (texture != null)
                {
                    texture.name = "NotoSansSC Dynamic SDF Atlas";
                    AssetDatabase.AddObjectToAsset(texture, fontAsset);
                }
            }
        }

        if (fontAsset.material != null)
        {
            fontAsset.material.name = "NotoSansSC Dynamic SDF Atlas Material";
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
        }

        EditorUtility.SetDirty(fontAsset);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(FontAssetPath, ImportAssetOptions.ForceUpdate);
        return fontAsset;
    }

    private static void PreloadFontCharacters(TMP_FontAsset fontAsset)
    {
        if (fontAsset == null)
        {
            return;
        }

        string missingCharacters;
        fontAsset.TryAddCharacters(PreloadCharacters, out missingCharacters, false);
        EditorUtility.SetDirty(fontAsset);

        if (fontAsset.atlasTextures != null)
        {
            foreach (Texture2D texture in fontAsset.atlasTextures)
            {
                if (texture != null)
                {
                    EditorUtility.SetDirty(texture);
                }
            }
        }

        if (fontAsset.material != null)
        {
            EditorUtility.SetDirty(fontAsset.material);
        }

        AssetDatabase.SaveAssets();
    }

    private static void EnsureTmpFallback(TMP_FontAsset chineseFont)
    {
        TMP_Settings settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
        if (settings == null)
        {
            throw new FileNotFoundException("TMP Settings asset was not found.", TmpSettingsPath);
        }

        SerializedObject serializedSettings = new SerializedObject(settings);
        SerializedProperty fallbackFonts = serializedSettings.FindProperty("m_fallbackFontAssets");
        for (int i = 0; i < fallbackFonts.arraySize; i++)
        {
            if (fallbackFonts.GetArrayElementAtIndex(i).objectReferenceValue == chineseFont)
            {
                return;
            }
        }

        fallbackFonts.InsertArrayElementAtIndex(fallbackFonts.arraySize);
        fallbackFonts.GetArrayElementAtIndex(fallbackFonts.arraySize - 1).objectReferenceValue = chineseFont;
        serializedSettings.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(settings);
    }

    private static void ReplaceSceneUi(TMP_FontAsset chineseFont)
    {
        Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Text text in root.GetComponentsInChildren<Text>(true))
            {
                ApplyLegacyText(text);
            }

            foreach (TextMeshProUGUI text in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                ApplyTmpText(text, chineseFont);
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void ReplacePrefabUi(TMP_FontAsset chineseFont)
    {
        string[] prefabPaths =
        {
            "Assets/Prefabs/OptionItem.prefab",
            "Assets/Prefabs/ServerListItem.prefab",
            "Assets/Prefabs/scoreBoardPlayerStatsPrefab.prefab",
            "Assets/Prefabs/killfeedItem.prefab",
            "Assets/Prefabs/Text (TMP).prefab"
        };

        foreach (string path in prefabPaths)
        {
            if (!File.Exists(path))
                continue;

            GameObject root = null;
            try
            {
                root = PrefabUtility.LoadPrefabContents(path);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("Skipped prefab during Chinese UI setup: " + path + "\n" + ex.Message);
                continue;
            }

            bool changed = false;

            foreach (Text text in root.GetComponentsInChildren<Text>(true))
            {
                changed |= ApplyLegacyText(text);
            }

            foreach (TextMeshProUGUI text in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                changed |= ApplyTmpText(text, chineseFont);
            }

            if (changed)
            {
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }

            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static bool ApplyLegacyText(Text text)
    {
        bool changed = false;
        if (Translations.TryGetValue(text.text, out string translated))
        {
            text.text = translated;
            changed = true;
        }

        if (ContainsChinese(text.text) && text.fontStyle != FontStyle.Bold)
        {
            text.fontStyle = FontStyle.Bold;
            changed = true;
        }

        if (changed)
        {
            EditorUtility.SetDirty(text);
        }

        return changed;
    }

    private static bool ApplyTmpText(TextMeshProUGUI text, TMP_FontAsset chineseFont)
    {
        bool changed = false;

        if (Translations.TryGetValue(text.text, out string translated))
        {
            text.text = translated;
            changed = true;
        }

        if (text.font != chineseFont)
        {
            text.font = chineseFont;
            changed = true;
        }

        if (ContainsChinese(text.text) && text.fontStyle != FontStyles.Bold)
        {
            text.fontStyle = FontStyles.Bold;
            changed = true;
        }

        if (changed)
        {
            EditorUtility.SetDirty(text);
        }

        return changed;
    }

    private static bool ContainsChinese(string value)
    {
        foreach (char c in value)
        {
            if (c >= '\u4e00' && c <= '\u9fff')
            {
                return true;
            }
        }

        return false;
    }
}
