using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using LBoLEntitySideloader;
using LBoLEntitySideloader.ModConfigs;
using LBoLEntitySideloader.Resource;
using UnityEngine;

namespace RotatingWinStreak;

[BepInPlugin(PInfo.GUID, PInfo.Name, PInfo.Version)]
[BepInDependency(LBoLEntitySideloader.PluginInfo.GUID, BepInDependency.DependencyFlags.HardDependency)]
[BepInProcess("LBoL.exe")]
public sealed class BepinexPlugin : BaseUnityPlugin
{
    internal static BepinexPlugin Instance { get; private set; }
    internal static BepInEx.Logging.ManualLogSource Log { get; private set; }
    internal static readonly IResourceSource embeddedSource = new EmbeddedSource(Assembly.GetExecutingAssembly());

    internal static ConfigEntry<string> CharacterIds { get; private set; }
    internal static ConfigEntry<int> Wins { get; private set; }
    internal static ConfigEntry<int> NextIndex { get; private set; }
    internal static ConfigEntry<string> WonCharacterIds { get; private set; }
    internal static ConfigEntry<string> RosterSignature { get; private set; }
    internal static ConfigEntry<bool> ActiveRun { get; private set; }
    internal static ConfigEntry<string> ActiveCharacterId { get; private set; }
    internal static ConfigEntry<int> ActivePlayerType { get; private set; }
    internal static ConfigEntry<int> ActiveRosterIndex { get; private set; }
    internal static ConfigEntry<bool> PendingLossChoice { get; private set; }
    internal static ConfigEntry<string> PendingCharacterId { get; private set; }
    internal static ConfigEntry<int> PendingPlayerType { get; private set; }
    internal static ConfigEntry<string> FailedCharacterId { get; private set; }
    internal static ConfigEntry<int> FailedPlayerType { get; private set; }
    internal static ConfigEntry<int> FailedRosterIndex { get; private set; }

    private Harmony _harmony;
    private GUIStyle _hudStyle;

    private void Awake()
    {
        Instance = this;
        Log = Logger;

        DontDestroyOnLoad(gameObject);
        gameObject.hideFlags = HideFlags.HideAndDontSave;

        BindConfig();
        RotatingWinStreakState.InitializeRoster();

        _harmony = new Harmony(PInfo.GUID);
        _harmony.PatchAll();
    }

    private void BindConfig()
    {
        CharacterIds = Config.Bind(
            "Rotation",
            "CharacterIds",
            "Reimu,Marisa,Sakuya,Cirno,Koishi",
            "Ordered character IDs for the rotation. Use comma-separated IDs from the installed character mods.");

        Wins = BindHiddenProgress("Wins", 0);
        NextIndex = BindHiddenProgress("NextIndex", 0);
        WonCharacterIds = BindHiddenProgress("WonCharacterIds", "");
        RosterSignature = BindHiddenProgress("RosterSignature", "");
        ActiveRun = BindHiddenProgress("ActiveRun", false);
        ActiveCharacterId = BindHiddenProgress("ActiveCharacterId", "");
        ActivePlayerType = BindHiddenProgress("ActivePlayerType", 0);
        ActiveRosterIndex = BindHiddenProgress("ActiveRosterIndex", -1);
        PendingLossChoice = BindHiddenProgress("PendingLossChoice", false);
        PendingCharacterId = BindHiddenProgress("PendingCharacterId", "");
        PendingPlayerType = BindHiddenProgress("PendingPlayerType", -1);
        FailedCharacterId = BindHiddenProgress("FailedCharacterId", "");
        FailedPlayerType = BindHiddenProgress("FailedPlayerType", 0);
        FailedRosterIndex = BindHiddenProgress("FailedRosterIndex", -1);

        ModConfigL10n.Register(PInfo.GUID, embeddedSource);
    }

    private ConfigEntry<T> BindHiddenProgress<T>(string key, T defaultValue)
    {
        return Config.Bind(
            "Progress",
            key,
            defaultValue,
            new ConfigDescription(
                "Internal rotating win streak state.",
                null,
                new ConfigurationManagerAttributes { Hidden = true }));
    }

    internal static void SaveProgress()
    {
        Instance.Config.Save();
    }

    private void OnGUI()
    {
        if (!RotatingWinStreakState.IsRunActive)
        {
            return;
        }

        _hudStyle ??= new GUIStyle(GUI.skin.box)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 16,
            richText = true,
            wordWrap = true,
            padding = new RectOffset(12, 12, 8, 8)
        };
        _hudStyle.normal.textColor = Color.white;

        GUI.Label(
            new Rect(Screen.width - 350f, 92f, 330f, 112f),
            RotatingWinStreakState.GetHudText(),
            _hudStyle);
    }

    private void OnDestroy()
    {
        _harmony?.UnpatchSelf();
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
