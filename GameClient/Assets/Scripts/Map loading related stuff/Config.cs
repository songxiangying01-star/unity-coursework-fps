using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
public class Config : MonoBehaviour
{
    public static string MAP_FOLDER_PATH { get; private set; } = Application.streamingAssetsPath + "/maps/";
    public static string MAP_PATH { get; private set; }
    public static string MAP_NAME { get; private set; }
    [HideInInspector]
    public static string MASTER_SERVER_IP_ADDRESS { get; private set; } = "";
    [HideInInspector]
    public static int MASTER_SERVER_PORT { get; private set; } = 8000;
    [HideInInspector]
    public static string PATH_FOR_USER_SETTINGS { get; private set; }
    [HideInInspector]
    public const string VERSION = "0.3";
    [HideInInspector]
    public const string DISCORD_URL = "http://discord.gg/Xv8XQh3qPg";
    [HideInInspector]
    public const string SERVERLIST_URL = "http://178.79.162.109/list.json";
    [HideInInspector]
    public static string SERVERLIST_SAVE_PATH { get; private set; } = Application.streamingAssetsPath + "/serverlist.json";
    [HideInInspector]
    public const string BUY_ME_A_COFFEE_URL = "https://www.buymeacoffee.com/acesquareddev";

    // this is the format of saving all user settings.
    // btw true = 1 and false = 1 of course.
    [HideInInspector]
    public static Dictionary<string, float> settings = new Dictionary<string, float>();
    private static bool settingsLoaded = false;
    [HideInInspector]
    public static Dictionary<string, float> defaultSettings = new Dictionary<string, float> {
        {"sensitivity", 800},
        {"ads_sensitivity", 800},
        {"scoped_sensitivity", 1},
        {"fullscreen_enabled", 0},
        {"fps_text_enabled", 0},
        {"debug_info_enabled", 0},
        {"max_decals", 0},
        {"chunk_view_distance", 15},
		//{"chunk_view_distance", },
		//{"block_decal_count",},
	};


    public static void HandleMapHashChecking(byte[] mapHashSentByServer, string mapName)
    {
        MAP_PATH = MAP_FOLDER_PATH + MAP_NAME + ".vxl";
        Debug.Log($"Map path:{MAP_PATH}");

        // if the method returns null it means that we didn't find the map
        if (CheckForMapHash(mapHashSentByServer) == null)
        {
            UIManager.instance.loadingText.text = "\u6b63\u5728\u5411\u670d\u52a1\u5668\u8bf7\u6c42\u5730\u56fe...";
            // inform the server that we do not have the map
            ClientSend.ClientHasMap(false);
            Debug.Log($"Map {MAP_NAME} was not found in the maps directory. Requesting server for the map...");
        }
        else
        {
            UIManager.instance.loadingText.text = "\u5df2\u627e\u5230\u5730\u56fe\u3002";
            Debug.Log($"Found the map used by server... Map name is {MAP_NAME}");
            World.instance.StartInitRoutine();
        }
    }

    private void Awake()
    {
        EnsureLoaded();
    }

    /// <summary>
    /// Load the user settings from a json file. If the file does not exist or is corrupted (when it can't be deserialized)
    /// we will use default settings.
    /// </summary>
    public static void LoadUserSettings()
    {
        PATH_FOR_USER_SETTINGS = Application.persistentDataPath + "/user_settings.json";
        string path = Config.PATH_FOR_USER_SETTINGS;
        settings = new Dictionary<string, float>(defaultSettings);

        if (File.Exists(path))
        {
            try
            {
                foreach (KeyValuePair<string, float> kvp in ParseSettings(File.ReadAllText(path)))
                    settings[kvp.Key] = kvp.Value;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Failed to load user settings. Using defaults. {e.Message}");
            }
        }

        // Older saved settings files can miss newer keys. Fill defaults before any manager reads them.
        foreach (string key in defaultSettings.Keys)
        {
            if (!settings.ContainsKey(key))
                settings.Add(key, defaultSettings[key]);
        }

        foreach (string s in settings.Keys)
        {
            Debug.Log(s);
        }

        settingsLoaded = true;
        ApplyWindowSettings();
    }

    public static void EnsureLoaded()
    {
        if (!settingsLoaded)
            LoadUserSettings();
    }

    public static float GetSetting(string key)
    {
        EnsureLoaded();
        if (settings.TryGetValue(key, out float value))
            return value;

        if (defaultSettings.TryGetValue(key, out value))
        {
            settings[key] = value;
            return value;
        }

        return 0f;
    }

    private static void ApplyWindowSettings()
    {
        bool fullscreen = Convert.ToBoolean(GetSetting("fullscreen_enabled"));
        if (fullscreen)
        {
            Screen.SetResolution(1280, 720, FullScreenMode.FullScreenWindow);
        }
        else
        {
            Screen.fullScreenMode = FullScreenMode.Windowed;
            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
        }
    }

    /// <summary>
    /// Save user settings as .json
    /// </summary>
    public static void SaveUserSettings()
    {
        PATH_FOR_USER_SETTINGS = Application.persistentDataPath + "/user_settings.json";
        string path = Config.PATH_FOR_USER_SETTINGS;

        // delete the file if it exists
        if (File.Exists(path))
            File.Delete(path);

        File.WriteAllText(path, SettingsToJson(settings));
    }

    public static string SettingsToJson(Dictionary<string, float> values)
    {
        StringBuilder builder = new StringBuilder();
        builder.Append('{');
        bool first = true;

        foreach (KeyValuePair<string, float> kvp in values)
        {
            if (!first)
                builder.Append(',');

            first = false;
            builder.Append('"');
            builder.Append(kvp.Key);
            builder.Append("\":");
            builder.Append(kvp.Value.ToString(CultureInfo.InvariantCulture));
        }

        builder.Append('}');
        return builder.ToString();
    }

    private static Dictionary<string, float> ParseSettings(string text)
    {
        Dictionary<string, float> parsed = new Dictionary<string, float>();
        if (string.IsNullOrWhiteSpace(text))
            return parsed;

        string trimmed = text.Trim();
        if (trimmed.StartsWith("{"))
            trimmed = trimmed.Substring(1);
        if (trimmed.EndsWith("}"))
            trimmed = trimmed.Substring(0, trimmed.Length - 1);

        string[] entries = trimmed.Split(',');
        foreach (string entry in entries)
        {
            string[] pair = entry.Split(new[] { ':' }, 2);
            if (pair.Length != 2)
                continue;

            string key = pair[0].Trim().Trim('"');
            string rawValue = pair[1].Trim().Trim('"');
            if (float.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                || float.TryParse(rawValue, NumberStyles.Float, CultureInfo.CurrentCulture, out value))
            {
                parsed[key] = value;
            }
        }

        return parsed;
    }

    /// <summary>
    /// Compare the hash sent by the server to all maps' (.vxl files) hashes.
    /// Simply put: check if we have the map or not.
    /// </summary>
    /// <param name="mapHashSentByServer">The hash sent by the server.</param>
    static string CheckForMapHash(byte[] mapHashSentByServer)
    {
        Debug.Log("Checking for map hashes...");
        FileInfo[] files = new DirectoryInfo(MAP_FOLDER_PATH).GetFiles();

        using (SHA256 sha = SHA256.Create())
        {
            foreach (FileInfo fInfo in files)
            {
                try
                {
                    using (FileStream fStream = fInfo.Open(FileMode.Open))
                    {
                        byte[] hashValue = sha.ComputeHash(fStream);

                        if (IsEqual(hashValue, mapHashSentByServer))
                        {
                            return fInfo.Name;
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"Something went wrong with checking map hashes... Error message: {e.Message}");
                }
            }
        }
        return null;
    }

    /// <summary>
    /// Return true, if two byte arrays match each other by elements.
    /// </summary>
    /// <param name="a"></param>
    /// <param name="b"></param>
    /// <returns></returns>
    static bool IsEqual(byte[] a, byte[] b)
    {
        int i;
        if (a.Length == b.Length)
        {
            i = 0;
            while (i < a.Length && (a[i] == b[i]))
            {
                i++;
            }
            if (i == a.Length)
            {
                return true;
            }
        }
        return false;
    }

    public static void SetMapName(string _name)
    {
        MAP_NAME = _name;
    }
}
