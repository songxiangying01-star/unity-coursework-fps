using System;
using System.Runtime.InteropServices;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LocalWorkaroundManager : MonoBehaviour
{
    private const string GameTitle = "FPS";
    private const string PlayerOneName = "playerA";
    private const string PlayerTwoName = "playerB";

    [SerializeField] private string directConnectIp = "127.0.0.1";
    [SerializeField] private int directConnectPort = 26950;
    [SerializeField] private bool hideDonationButtons = true;
    private string defaultPlayerName;

    private void Awake()
    {
        defaultPlayerName = WindowsWindowTools.HasWindowContaining(PlayerOneName) ? PlayerTwoName : PlayerOneName;
        UpdateWindowTitle(defaultPlayerName);
        ApplyChineseMenuTexts();
        HideOptionalMenuButtons();
    }

    private void Start()
    {
        ApplyChineseMenuTexts();
        HideOptionalMenuButtons();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1))
        {
            WindowsWindowTools.FocusPlayerWindow(PlayerOneName);
        }
        else if (Input.GetKeyDown(KeyCode.F2))
        {
            WindowsWindowTools.FocusPlayerWindow(PlayerTwoName);
        }
    }

    public void StartDirectGame()
    {
        if (UIManager.instance == null || Client.instance == null)
        {
            return;
        }

        Client.instance.ip = directConnectIp;
        Client.instance.port = directConnectPort;

        if (UIManager.instance.usernameField != null && string.IsNullOrWhiteSpace(UIManager.instance.usernameField.text))
        {
            UIManager.instance.usernameField.text = defaultPlayerName;
        }

        UIManager.instance.SetState(UIManager.MenuState.loading_screen);
        Client.instance.ConnectToServer(UIManager.instance.usernameField.text);
    }

    private static void UpdateWindowTitle(string playerLabel)
    {
        string title = GameTitle + " - " + playerLabel;
        Application.runInBackground = true;
        WindowsWindowTools.SetCurrentWindowTitle(title);
    }

    private static void ApplyChineseMenuTexts()
    {
        foreach (Text text in FindObjectsOfType<Text>(true))
        {
            text.text = Translate(text.text);
            text.fontStyle = FontStyle.Bold;
        }

        foreach (TMPro.TextMeshProUGUI text in FindObjectsOfType<TMPro.TextMeshProUGUI>(true))
        {
            text.text = Translate(text.text);
            text.fontStyle = FontStyles.Bold;
            text.fontWeight = FontWeight.Bold;
        }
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

    private static string Translate(string value)
    {
        switch (value)
        {
            case "ACE SQUARED":
                return GameTitle;
            case "SERVER BROWSER":
            case "Server browser":
            case "server browser":
                return "\u5f00\u59cb\u6e38\u620f";
            case "OPTIONS":
            case "Options":
            case "options":
                return "\u8bbe\u7f6e";
            case "QUIT":
            case "Quit":
            case "quit":
                return "\u9000\u51fa";
            case "CONNECT":
            case "Connect":
            case "connect":
                return "\u5f00\u59cb\u6e38\u620f";
            case "BACK":
            case "Back":
            case "back":
                return "\u8fd4\u56de";
            case "USERNAME":
            case "Username":
                return "\u7528\u6237\u540d";
            case "NAME":
                return "\u540d\u79f0";
            case "MAP":
                return "\u5730\u56fe";
            case "PLAYERS":
            case "Players":
                return "\u4eba\u6570";
            case "PING":
            case "Ping":
                return "\u5ef6\u8fdf";
            case "continue":
                return "\u7ee7\u7eed";
            case "PLAYER CONNECTED.":
                return "\u73a9\u5bb6\u5df2\u8fde\u63a5\u3002";
            case "Disconnected from the server":
                return "\u5df2\u4ece\u670d\u52a1\u5668\u65ad\u5f00";
            case "disconnect":
                return "\u65ad\u5f00\u8fde\u63a5";
            case "CONNECTING TO: {0}":
                return "\u6b63\u5728\u8fde\u63a5: {0}";
            case "Server address...":
                return "\u670d\u52a1\u5668\u5730\u5740...";
            case "reason:":
                return "\u539f\u56e0:";
            case "Blue":
                return "\u84dd\u961f";
            case "Green":
                return "\u7eff\u961f";
            case "(You can select class by hitting keys 1-4 while dead)":
                return "(\u6b7b\u4ea1\u65f6\u53ef\u6309 1-4 \u9009\u62e9\u804c\u4e1a)";
            case "you were killed":
                return "\u4f60\u5df2\u88ab\u51fb\u5012";
            case "name                        k          d                  id":
                return "\u540d\u79f0                        \u51fb\u5012       \u6b7b\u4ea1              ID";
            case "fps: 1322":
                return "\u5e27\u7387: 1322";
            case "coords: ({0}, {1}, {2})":
                return "\u5750\u6807: ({0}, {1}, {2})";
            case "Enter text...":
                return "\u8f93\u5165\u6587\u5b57...";
            case "loading_text_here":
                return "\u52a0\u8f7d\u4e2d...";
            case "ok":
                return "\u786e\u5b9a";
            case "Sensitivity:":
                return "\u7075\u654f\u5ea6:";
            default:
                if (value.StartsWith("Version:"))
                {
                    return value.Replace("Version:", "\u7248\u672c:");
                }

                if (value.StartsWith("CONNECTING TO:"))
                {
                    return value.Replace("CONNECTING TO:", "\u6b63\u5728\u8fde\u63a5:");
                }

                return value;
        }
    }

    private void HideOptionalMenuButtons()
    {
        if (!hideDonationButtons)
        {
            return;
        }

        foreach (Button button in FindObjectsOfType<Button>(true))
        {
            string lowerName = button.gameObject.name.ToLowerInvariant();
            if (lowerName.Contains("discord") || lowerName.Contains("coffee") || HasExternalLinkHandler(button))
            {
                button.gameObject.SetActive(false);
            }
        }
    }

    private static bool HasExternalLinkHandler(Button button)
    {
        for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
        {
            string methodName = button.onClick.GetPersistentMethodName(i);
            if (methodName == "OpenDiscordLink" || methodName == "OpenBuyMeACoffeeLink")
            {
                return true;
            }
        }

        return false;
    }
}

public static class WindowsWindowTools
{
#if UNITY_STANDALONE_WIN || UNITY_EDITOR
    private const string GameTitle = "FPS";
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc enumProc, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool SetWindowText(IntPtr hWnd, string text);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    public static void SetCurrentWindowTitle(string title)
    {
        IntPtr window = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
        if (window == IntPtr.Zero)
        {
            window = FindFirstWindowContaining("AceSquared");
        }

        if (window == IntPtr.Zero)
        {
            window = FindFirstWindowContaining("\u0046\u0050\u0053\u5bf9\u6218\u6e38\u620f");
        }

        if (window != IntPtr.Zero)
        {
            SetWindowText(window, title);
        }
    }

    public static void FocusPlayerWindow(string playerName)
    {
        IntPtr window = FindFirstWindowContaining(GameTitle + " - " + playerName);
        if (window == IntPtr.Zero)
        {
            window = FindFirstWindowContaining(playerName);
        }

        if (window != IntPtr.Zero)
        {
            ShowWindowAsync(window, 9);
            BringWindowToTop(window);
            SetForegroundWindow(window);
        }
    }

    public static bool HasWindowContaining(string titlePart)
    {
        return FindFirstWindowContaining(titlePart) != IntPtr.Zero;
    }

    private static IntPtr FindFirstWindowContaining(string titlePart)
    {
        IntPtr result = IntPtr.Zero;
        EnumWindows((hWnd, _) =>
        {
            if (!IsWindowVisible(hWnd))
            {
                return true;
            }

            StringBuilder builder = new StringBuilder(256);
            GetWindowText(hWnd, builder, builder.Capacity);
            if (builder.ToString().Contains(titlePart))
            {
                result = hWnd;
                return false;
            }

            return true;
        }, IntPtr.Zero);

        return result;
    }
#else
    public static void SetCurrentWindowTitle(string title) { }
    public static void FocusPlayerWindow(string playerName) { }
    public static bool HasWindowContaining(string titlePart) { return false; }
#endif
}
