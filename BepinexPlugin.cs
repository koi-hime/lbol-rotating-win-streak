using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Koihime.LBoLModUtilities.Debugging;
using LibraryPluginInfo = Koihime.LBoLModUtilities.PInfo;
using LBoL.Core;
using LBoL.Presentation;
using LBoLEntitySideloader;
using LBoLEntitySideloader.ModConfigs;
using LBoLEntitySideloader.Resource;
using RotatingWinStreak.Sources;
using UnityEngine;

using static RotatingWinStreak.Sources.RotatingWinStreakHooks;

namespace RotatingWinStreak;

internal static class ProgressDefaults
{
    internal const int Zero = 0;
    internal const int Unassigned = -1;
    internal const string EmptyText = "";
    internal const string RulesetNotSet = "Not set";
    internal const bool False = false;
    internal const int InitialPlayerType = Zero;
}

/// <summary>
/// Registers the mod, persists rotation state, installs UI/game hooks, and draws the active-run HUD.
/// </summary>
[BepInPlugin(PInfo.GUID, PInfo.Name, PInfo.Version)]
[BepInDependency(LibraryPluginInfo.GUID, BepInDependency.DependencyFlags.HardDependency)]
[BepInDependency(LBoLEntitySideloader.PluginInfo.GUID, BepInDependency.DependencyFlags.HardDependency)]
[BepInProcess("LBoL.exe")]
public sealed class BepinexPlugin : BaseUnityPlugin
{
    internal const string DefaultVanillaCharacterIds = $"{CharNames.Reimu},{CharNames.Marisa},{CharNames.Sakuya},{CharNames.Cirno},{CharNames.Koishi}";

    internal static BepinexPlugin Instance { get; private set; }
    internal static DebugUtilities Log { get; private set; }
    internal static DebugUtilities DebugLog { get; private set; }
    internal static readonly IResourceSource embeddedSource = new EmbeddedSource(Assembly.GetExecutingAssembly());

    internal static ConfigEntry<string> RosterMode { get; private set; }
    internal static ConfigEntry<string> CharacterIds { get; private set; }
    internal static ConfigEntry<bool> RequirePerfectResolution { get; private set; }
    internal static ConfigEntry<bool> EnableDevLogging { get; private set; }

    // HIGH PRIORITY TODO: After profile separation is verified in-game, migrate this plain-text
    // progress to a versioned encrypted/authenticated blob. Client-side encryption only deters casual edits.
    // These configuration entries persist the streak and any unresolved loss decision.
    internal static ConfigEntry<int> Wins { get; private set; }
    internal static ConfigEntry<int> NoRestartWins { get; private set; }
    internal static ConfigEntry<int> NextIndex { get; private set; }
    internal static ConfigEntry<string> WonLoadoutIds { get; private set; }
    internal static ConfigEntry<int> ProgressVersion { get; private set; }
    internal static ConfigEntry<string> RosterSignature { get; private set; }
    internal static ConfigEntry<string> RulesetSignature { get; private set; }
    internal static ConfigEntry<string> RulesetSummary { get; private set; }
    internal static ConfigEntry<string> RulesetFateMode { get; private set; }
    internal static ConfigEntry<bool> ActiveRun { get; private set; }
    internal static ConfigEntry<bool> ActiveRunHadCountedReload { get; private set; }
    internal static ConfigEntry<string> ActiveCharacterId { get; private set; }
    internal static ConfigEntry<int> ActivePlayerType { get; private set; }
    internal static ConfigEntry<int> ActiveRosterIndex { get; private set; }
    internal static ConfigEntry<bool> PendingLossChoice { get; private set; }
    internal static ConfigEntry<string> PendingCharacterId { get; private set; }
    internal static ConfigEntry<int> PendingPlayerType { get; private set; }
    internal static ConfigEntry<string> FailedCharacterId { get; private set; }
    internal static ConfigEntry<int> FailedPlayerType { get; private set; }
    internal static ConfigEntry<int> FailedRosterIndex { get; private set; }

    private const int CurrentProfileProgressVersion = 1;
    private static ConfigEntry<int> _profileProgressMigrationVersion;
    private static ProgressSnapshot _legacyProgress;
    private static string _activeProgressProfileKey;

    private Harmony _harmony;
    private GUIStyle _hudStyle;

    private sealed class ProgressSnapshot
    {
        internal int Wins;
        internal int NoRestartWins;
        internal int NextIndex;
        internal string WonLoadoutIds;
        internal int ProgressVersion;
        internal string RosterSignature;
        internal string RulesetSignature;
        internal string RulesetSummary;
        internal string RulesetFateMode;
        internal bool ActiveRun;
        internal bool ActiveRunHadCountedReload;
        internal string ActiveCharacterId;
        internal int ActivePlayerType;
        internal int ActiveRosterIndex;
        internal bool PendingLossChoice;
        internal string PendingCharacterId;
        internal int PendingPlayerType;
        internal string FailedCharacterId;
        internal int FailedPlayerType;
        internal int FailedRosterIndex;
    }

    // BepInEx entry point: bind persistent settings before installing patches that read them.
    private void Awake()
    {
        Instance = this;
        Log = new DebugUtilities(Logger, () => true, PInfo.Version, PInfo.Name, PInfo.GUID);

        DontDestroyOnLoad(gameObject);
        gameObject.hideFlags = HideFlags.HideAndDontSave;

        BindConfig();
        DebugLog = new DebugUtilities(Logger, () => EnableDevLogging.Value, PInfo.Version, PInfo.Name, PInfo.GUID);
        RotatingWinStreakState.InitializeRoster();

        _harmony = new Harmony(PInfo.GUID);
        _harmony.PatchAll();
    }

    private void BindConfig()
    {
        var hadRosterMode = Config.ContainsKey(new ConfigDefinition("Rotation", "RosterMode"));
        var migratedLegacyRoster = false;

        EnableDevLogging = Config.Bind(
            "Debugging",
            "EnableDevLogging",
            DebugUtilities.DefaultEnabled,
            "Enable verbose rotating win streak logs for troubleshooting.");

        RosterMode = Config.Bind(
            "Rotation",
            "RosterMode",
            "Vanilla",
            new ConfigDescription(
                "Choose the built-in vanilla roster or the custom character roster.",
                new AcceptableValueList<string>("Vanilla", "Custom")));

        CharacterIds = Config.Bind(
            "Rotation",
            "CharacterIds",
            DefaultVanillaCharacterIds,
            "Only used in Custom mode. Enter ordered character IDs separated by commas.");

        RequirePerfectResolution = Config.Bind(
            "Rotation",
            "RequirePerfectResolution",
            true,
            "Require a True End (Perfect resolution) to count a run as a win.");

        if (!hadRosterMode &&
            !string.Equals(CharacterIds.Value, DefaultVanillaCharacterIds, StringComparison.Ordinal))
        {
            RosterMode.Value = "Custom";
            migratedLegacyRoster = true;
        }

        BindProgressEntries("Progress");
        _legacyProgress = CaptureProgress();
        _profileProgressMigrationVersion = BindHiddenProgress(
            "Progress",
            "ProfileScopedProgressVersion",
            ProgressDefaults.Zero);
        BindProgressEntries("Progress_Profile_None");
        _activeProgressProfileKey = "None";

        // Entity Sideloader supplies the localized label for the visible roster setting.
        ModConfigL10n.Register(PInfo.GUID, embeddedSource);

        if (migratedLegacyRoster)
        {
            Config.Save();
            Log.DoLog("Migrated the existing custom character roster to Custom mode.", LogLevel.Info);
        }
    }

    // Internal progress is kept in the normal BepInEx config file but hidden from the settings UI.
    private ConfigEntry<T> BindHiddenProgress<T>(string section, string key, T defaultValue)
    {
        return Config.Bind(
            section,
            key,
            defaultValue,
            new ConfigDescription(
                "Internal rotating win streak state.",
                null,
                new ConfigurationManagerAttributes { Hidden = true }));
    }

    private void BindProgressEntries(string section)
    {
        Wins = BindHiddenProgress(section, "Wins", ProgressDefaults.Zero);
        NoRestartWins = BindHiddenProgress(section, "NoRestartWins", ProgressDefaults.Zero);
        NextIndex = BindHiddenProgress(section, "NextIndex", ProgressDefaults.Zero);
        WonLoadoutIds = BindHiddenProgress(section, "WonLoadoutIds", ProgressDefaults.EmptyText);
        ProgressVersion = BindHiddenProgress(section, "ProgressVersion", ProgressDefaults.Zero);
        RosterSignature = BindHiddenProgress(section, "RosterSignature", ProgressDefaults.EmptyText);
        RulesetSignature = BindHiddenProgress(section, "RulesetSignature", ProgressDefaults.EmptyText);
        RulesetSummary = BindHiddenProgress(section, "RulesetSummary", ProgressDefaults.EmptyText);
        RulesetFateMode = BindHiddenProgress(section, "RulesetFateMode", ProgressDefaults.RulesetNotSet);
        ActiveRun = BindHiddenProgress(section, "ActiveRun", ProgressDefaults.False);
        ActiveRunHadCountedReload = BindHiddenProgress(section, "ActiveRunHadCountedReload", ProgressDefaults.False);
        ActiveCharacterId = BindHiddenProgress(section, "ActiveCharacterId", ProgressDefaults.EmptyText);
        ActivePlayerType = BindHiddenProgress(section, "ActivePlayerType", ProgressDefaults.InitialPlayerType);
        ActiveRosterIndex = BindHiddenProgress(section, "ActiveRosterIndex", ProgressDefaults.Unassigned);
        PendingLossChoice = BindHiddenProgress(section, "PendingLossChoice", ProgressDefaults.False);
        PendingCharacterId = BindHiddenProgress(section, "PendingCharacterId", ProgressDefaults.EmptyText);
        PendingPlayerType = BindHiddenProgress(section, "PendingPlayerType", ProgressDefaults.Unassigned);
        FailedCharacterId = BindHiddenProgress(section, "FailedCharacterId", ProgressDefaults.EmptyText);
        FailedPlayerType = BindHiddenProgress(section, "FailedPlayerType", ProgressDefaults.InitialPlayerType);
        FailedRosterIndex = BindHiddenProgress(section, "FailedRosterIndex", ProgressDefaults.Unassigned);
    }

    private static ProgressSnapshot CaptureProgress()
    {
        return new ProgressSnapshot
        {
            Wins = Wins.Value,
            NoRestartWins = NoRestartWins.Value,
            NextIndex = NextIndex.Value,
            WonLoadoutIds = WonLoadoutIds.Value,
            ProgressVersion = ProgressVersion.Value,
            RosterSignature = RosterSignature.Value,
            RulesetSignature = RulesetSignature.Value,
            RulesetSummary = RulesetSummary.Value,
            RulesetFateMode = RulesetFateMode.Value,
            ActiveRun = ActiveRun.Value,
            ActiveRunHadCountedReload = ActiveRunHadCountedReload.Value,
            ActiveCharacterId = ActiveCharacterId.Value,
            ActivePlayerType = ActivePlayerType.Value,
            ActiveRosterIndex = ActiveRosterIndex.Value,
            PendingLossChoice = PendingLossChoice.Value,
            PendingCharacterId = PendingCharacterId.Value,
            PendingPlayerType = PendingPlayerType.Value,
            FailedCharacterId = FailedCharacterId.Value,
            FailedPlayerType = FailedPlayerType.Value,
            FailedRosterIndex = FailedRosterIndex.Value
        };
    }

    private static void RestoreProgress(ProgressSnapshot progress)
    {
        Wins.Value = progress.Wins;
        NoRestartWins.Value = progress.NoRestartWins;
        NextIndex.Value = progress.NextIndex;
        WonLoadoutIds.Value = progress.WonLoadoutIds;
        ProgressVersion.Value = progress.ProgressVersion;
        RosterSignature.Value = progress.RosterSignature;
        RulesetSignature.Value = progress.RulesetSignature;
        RulesetSummary.Value = progress.RulesetSummary;
        RulesetFateMode.Value = progress.RulesetFateMode;
        ActiveRun.Value = progress.ActiveRun;
        ActiveRunHadCountedReload.Value = progress.ActiveRunHadCountedReload;
        ActiveCharacterId.Value = progress.ActiveCharacterId;
        ActivePlayerType.Value = progress.ActivePlayerType;
        ActiveRosterIndex.Value = progress.ActiveRosterIndex;
        PendingLossChoice.Value = progress.PendingLossChoice;
        PendingCharacterId.Value = progress.PendingCharacterId;
        PendingPlayerType.Value = progress.PendingPlayerType;
        FailedCharacterId.Value = progress.FailedCharacterId;
        FailedPlayerType.Value = progress.FailedPlayerType;
        FailedRosterIndex.Value = progress.FailedRosterIndex;
    }

    internal static void EnsureCurrentProgressProfile()
    {
        var gameMaster = Singleton<GameMaster>.Instance;
        ActivateProgressProfile(
            gameMaster.CurrentSaveIndex,
            gameMaster.CurrentProfile?.CreationTimestamp);
    }

    internal static void ActivateProgressProfile(int? saveIndex, string creationTimestamp)
    {
        var profileKey = saveIndex.HasValue
            ? $"Profile_{saveIndex.Value.ToString(CultureInfo.InvariantCulture)}_" +
              $"{new string((creationTimestamp ?? "").Where(char.IsLetterOrDigit).ToArray())}"
            : "None";

        if (string.Equals(_activeProgressProfileKey, profileKey, StringComparison.Ordinal))
        {
            return;
        }

        SaveProgress();
        Instance.BindProgressEntries($"Progress_{profileKey}");
        _activeProgressProfileKey = profileKey;

        if (saveIndex.HasValue &&
            _profileProgressMigrationVersion.Value < CurrentProfileProgressVersion)
        {
            RestoreProgress(_legacyProgress);
            _profileProgressMigrationVersion.Value = CurrentProfileProgressVersion;
            Instance.Config.Save();
            Log.DoLog(
                $"Migrated the existing rotating win streak into game profile slot {saveIndex.Value}.",
                LogLevel.Info);
        }

        RotatingWinStreakState.InitializeRoster();
    }

    internal static void SaveProgress()
    {
        Instance.Config.Save();
    }

    // Unity calls OnGUI every frame; avoid drawing anything when no tracked run is active.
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
            padding = new RectOffset(12, 12, 0, 0)
        };
        _hudStyle.normal.textColor = Color.white;

        GUI.Label(
            new Rect(Screen.width - 340f, 240f, 340f, 220f),
            RotatingWinStreakState.GetHudText(),
            _hudStyle);
    }

    private void OnDestroy()
    {
        // Remove Harmony patches when the plugin is unloaded and release the singleton reference.
        _harmony?.UnpatchSelf();
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
