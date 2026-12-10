using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using Koihime.LBoLModUtilities.Image;
using Koihime.LBoLModUtilities.UI;
using LBoL.Core;
using LBoL.Core.JadeBoxes;
using LBoL.Core.SaveData;
using LBoL.Core.Units;
using LBoL.Presentation;
using LBoL.Presentation.UI;
using LBoL.Presentation.UI.Dialogs;
using LBoL.Presentation.UI.Panels;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RotatingWinStreak.Sources;


internal static class RotatingWinStreakHooks
{
    private static bool _layoutHierarchyLogged;

    /// <summary>
    /// Owns the rotation's persisted state, loss-choice flow, and tracked-run transitions.
    /// </summary>
    internal static class RotatingWinStreakState
    {
        private const int CurrentProgressVersion = 1;
        private const int TypeAIndex = ProgressDefaults.InitialPlayerType;
        private const int TypeBIndex = 1;
        private static GameRunSaveData _pendingReloadData;
        private static bool _pendingReloadShouldCount;
        private static bool _pendingReloadIsResume;
        private static bool _winContinuationAvailable;
        private static bool _continueRotationRequest;

        // A one-shot selection lock ties the user's confirmation to the subsequent StartGame call.
        internal static bool SelectionArmed { get; private set; }
        internal static string SelectionTargetId { get; private set; }
        internal static bool IsRunActive => BepinexPlugin.ActiveRun.Value;
        internal static bool HasStreakProgress =>
            BepinexPlugin.Wins.Value > 0 ||
            BepinexPlugin.NoRestartWins.Value > 0 ||
            !string.IsNullOrEmpty(BepinexPlugin.WonLoadoutIds.Value);

        internal static void InitializeRoster()
        {
            if (BepinexPlugin.ProgressVersion.Value != CurrentProgressVersion)
            {
                ResetProgress();
                BepinexPlugin.ProgressVersion.Value = CurrentProgressVersion;
                BepinexPlugin.SaveProgress();
                BepinexPlugin.Log.DoLog(
                    "Reset streak progress to initialize separate Type A and Type B loadout tracking.",
                    LogLevel.Info);
            }

            EnsureRosterSignature();
        }

        internal static void EnsureRosterSignature()
        {
            var ids = ParseCharacterIds();
            var signature = string.Join(",", ids.Select(id => id.ToLowerInvariant()));
            var oldSignature = BepinexPlugin.RosterSignature.Value;

            if (string.IsNullOrEmpty(oldSignature))
            {
                BepinexPlugin.RosterSignature.Value = signature;
                BepinexPlugin.SaveProgress();
            }
            else if (!string.Equals(oldSignature, signature, StringComparison.Ordinal))
            {
                // A changed roster invalidates saved indices and per-character completion records.
                ResetProgress();
                BepinexPlugin.RosterSignature.Value = signature;
                BepinexPlugin.SaveProgress();
                BepinexPlugin.Log.DoLog(
                    "The configured character rotation changed; win streak progress was reset.",
                    LogLevel.Warning);
            }

            if (BepinexPlugin.NextIndex.Value < 0 || BepinexPlugin.NextIndex.Value >= ids.Count)
            {
                BepinexPlugin.NextIndex.Value = ProgressDefaults.Zero;
                BepinexPlugin.SaveProgress();
            }
        }

        internal static List<string> ParseCharacterIds()
        {
            var rosterText = string.Equals(BepinexPlugin.RosterMode.Value, "Vanilla", StringComparison.OrdinalIgnoreCase)
                ? BepinexPlugin.DefaultVanillaCharacterIds
                : BepinexPlugin.CharacterIds.Value;

            return rosterText
                .Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(id => id.Trim())
                .Where(id => id.Length > 0)
                .ToList();
        }

        internal static bool TryGetRoster(out List<string> ids, out string error)
        {
            ids = ParseCharacterIds();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var id in ids)
            {
                if (!seen.Add(id))
                {
                    error = $"The character roster contains the duplicate ID '{id}'.";
                    return false;
                }
            }

            if (ids.Count == 0)
            {
                error = "The custom character roster is empty. Add character IDs in the mod configuration.";
                return false;
            }

            error = null;
            return true;
        }

        internal static int CountWonCharacters(List<string> roster)
        {
            var wonLoadouts = ParseWonLoadouts();
            return roster.Count(characterId =>
                wonLoadouts.Contains(LoadoutKey(characterId, TypeAIndex)) &&
                wonLoadouts.Contains(LoadoutKey(characterId, TypeBIndex)));
        }

        internal static int CountWonLoadouts(List<string> roster)
        {
            var wonLoadouts = ParseWonLoadouts();
            var count = 0;
            foreach (var characterId in roster)
            {
                if (wonLoadouts.Contains(LoadoutKey(characterId, TypeAIndex)))
                {
                    count++;
                }

                if (wonLoadouts.Contains(LoadoutKey(characterId, TypeBIndex)))
                {
                    count++;
                }
            }

            return count;
        }

        internal static bool IsRosterComplete(List<string> roster)
        {
            return roster.Count > 0 && CountWonLoadouts(roster) == roster.Count * 2;
        }

        internal static bool HasWonLoadout(string characterId, int playerType)
        {
            return playerType is TypeAIndex or TypeBIndex &&
                ParseWonLoadouts().Contains(LoadoutKey(characterId, playerType));
        }

        internal static List<int> GetUnclearedLoadouts(string characterId)
        {
            var wonLoadouts = ParseWonLoadouts();
            var uncleared = new List<int>(2);
            if (!wonLoadouts.Contains(LoadoutKey(characterId, TypeAIndex)))
            {
                uncleared.Add(TypeAIndex);
            }

            if (!wonLoadouts.Contains(LoadoutKey(characterId, TypeBIndex)))
            {
                uncleared.Add(TypeBIndex);
            }

            return uncleared;
        }

        internal static string GetLoadoutName(int playerType)
        {
            return playerType switch
            {
                TypeAIndex => "Type A",
                TypeBIndex => "Type B",
                _ => "unknown loadout"
            };
        }

        internal static void ApplyRunRuleset(
            GameDifficulty difficulty,
            PuzzleFlag puzzleFlags,
            IEnumerable<JadeBox> jadeBoxes,
            bool showRandomResult,
            GameMode gameMode)
        {
            var fateMode = showRandomResult ? "Reveal Fate" : "Hidden Fate";
            var selectedJadeBoxes = jadeBoxes.ToArray();
            // Sort IDs so equivalent Jade Box selections produce the same signature in any UI order.
            var jadeBoxIds = selectedJadeBoxes
                .Select(jadeBox => jadeBox.Id)
                .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var jadeBoxSignature = string.Join(
                ",",
                jadeBoxIds.Select(id => Uri.EscapeDataString(id.ToLowerInvariant())));
            var signature = string.Join(
                "|",
                fateMode,
                difficulty.ToString(),
                ((int)puzzleFlags).ToString(CultureInfo.InvariantCulture),
                jadeBoxSignature,
                gameMode.ToString());
            var oldSignature = BepinexPlugin.RulesetSignature.Value;
            var compatibleLegacySignature = oldSignature.Split('|').Length == 4 &&
                string.Equals(
                    oldSignature,
                    string.Join("|", signature.Split('|').Take(4)),
                    StringComparison.Ordinal);

            var summary = FormatRulesetSummary(
                fateMode,
                difficulty,
                gameMode,
                PuzzleFlags.EnumerateComponents(puzzleFlags)
                    .Select(flag => PuzzleFlags.GetDisplayWord(flag)?.Name ?? flag.ToString()),
                selectedJadeBoxes.Select(jadeBox => jadeBox.Name));

            if (!string.IsNullOrEmpty(oldSignature) &&
                !string.Equals(oldSignature, signature, StringComparison.Ordinal) &&
                !compatibleLegacySignature)
            {
                ResetProgress();
                BepinexPlugin.Log.DoLog(
                    "The run's Fate, difficulty, game mode, puzzle flags, or Jade Boxes changed; rotating streak progress was reset.",
                    LogLevel.Warning);
            }
            else if (compatibleLegacySignature)
            {
                BepinexPlugin.Log.DoLog(
                    "Migrated the saved rotating streak ruleset to include game mode.",
                    LogLevel.Info);
            }

            BepinexPlugin.RulesetSignature.Value = signature;
            BepinexPlugin.RulesetSummary.Value = summary;
            BepinexPlugin.RulesetFateMode.Value = fateMode;
            BepinexPlugin.SaveProgress();
        }

        internal static string GetCurrentRulesetSummary()
        {
            var parts = BepinexPlugin.RulesetSignature.Value.Split('|');
            if ((parts.Length != 4 && parts.Length != 5) ||
                !Enum.TryParse(parts[1], out GameDifficulty difficulty) ||
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var puzzleValue))
            {
                return BepinexPlugin.RulesetSummary.Value;
            }

            var gameMode = parts.Length == 5 && Enum.TryParse(parts[4], out GameMode savedGameMode)
                ? savedGameMode
                : GameMode.FreeMode;
            var knownJadeBoxIds = Library.EnumerateJadeBoxTypes()
                .Select(pair => pair.Item2.Id)
                .ToArray();
            var jadeBoxNames = parts[3]
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(Uri.UnescapeDataString)
                .Select(id =>
                {
                    var canonicalId = knownJadeBoxIds.FirstOrDefault(
                        knownId => string.Equals(knownId, id, StringComparison.OrdinalIgnoreCase));
                    return canonicalId == null
                        ? id
                        : Library.TryCreateJadeBox(canonicalId)?.Name ?? id;
                });
            var puzzleNames = PuzzleFlags.EnumerateComponents((PuzzleFlag)puzzleValue)
                .Select(flag => PuzzleFlags.GetDisplayWord(flag)?.Name ?? flag.ToString());
            return FormatRulesetSummary(parts[0], difficulty, gameMode, puzzleNames, jadeBoxNames);
        }

        private static string FormatRulesetSummary(
            string fateMode,
            GameDifficulty difficulty,
            GameMode gameMode,
            IEnumerable<string> puzzleNames,
            IEnumerable<string> jadeBoxNames)
        {
            var puzzleItems = puzzleNames
                .Select(name => $"{name}")
                .ToArray();
            var jadeBoxItems = jadeBoxNames
                .OrderBy(name => name, StringComparer.CurrentCulture)
                .Select(name => $"{name}")
                .ToArray();
            var puzzleSummary = puzzleItems.Length == 0 ? "None" : string.Join(", ", puzzleItems);
            var jadeBoxSummary = jadeBoxItems.Length == 0 ? "None" : string.Join(", ", jadeBoxItems);
            return
                $"Fate: {fateMode}\n" +
                $"Difficulty: {difficulty}\n" +
                $"Game mode: {gameMode}\n\n" +
                $"Requests:\n\t{puzzleSummary}\n\n" +
                $"Jade boxes:\n\t{jadeBoxSummary}";
        }

        internal static void RestoreLastRunRuleset(StartGamePanel panel)
        {
            if (!HasStreakProgress)
            {
                return;
            }

            var parts = BepinexPlugin.RulesetSignature.Value.Split('|');
            if ((parts.Length != 4 && parts.Length != 5) ||
                !Enum.TryParse(parts[1], out GameDifficulty difficulty) ||
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var puzzleValue))
            {
                BepinexPlugin.Log.DoLog(
                    "Could not restore the saved rotating streak run settings; the setup screen will use its defaults.",
                    LogLevel.Warning);
                return;
            }

            var gameMode = parts.Length == 5 && Enum.TryParse(parts[4], out GameMode savedGameMode)
                ? savedGameMode
                : GameMode.FreeMode;

            panel.SelectDifficulty((int)difficulty, immediate: true);
            panel.randomResultSwitch.IsOn = string.Equals(
                parts[0],
                "Reveal Fate",
                StringComparison.OrdinalIgnoreCase);
            panel.gameModeSwitch.IsOn = gameMode == GameMode.StoryMode;

            var savedPuzzleFlags = (PuzzleFlag)puzzleValue;
            foreach (var toggle in panel._puzzleToggles)
            {
                if (!toggle.Value.IsLock)
                {
                    toggle.Value.Toggle.isOn = savedPuzzleFlags.HasFlag(toggle.Key);
                }
            }

            var savedJadeBoxIds = new HashSet<string>(
                parts[3].Split([','], StringSplitOptions.RemoveEmptyEntries)
                    .Select(Uri.UnescapeDataString),
                StringComparer.OrdinalIgnoreCase);
            foreach (var toggle in panel._jadeBoxToggles)
            {
                toggle.Value.Toggle.isOn = savedJadeBoxIds.Contains(toggle.Key.Id);
            }
        }

        private static HashSet<string> ParseWonLoadouts()
        {
            return new HashSet<string>(
                BepinexPlugin.WonLoadoutIds.Value.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries),
                StringComparer.OrdinalIgnoreCase);
        }

        private static string LoadoutKey(string characterId, int playerType)
        {
            return $"{characterId.Trim()}:{playerType}";
        }

        internal static string GetHudText()
        {
            var roster = ParseCharacterIds();
            var activeId = BepinexPlugin.ActiveCharacterId.Value;
            var activeIndex = BepinexPlugin.ActiveRosterIndex.Value;
            var nextId = "Not configured";
            var nextLoadout = "";
            if (roster.Count > 0)
            {
                if (activeIndex >= 0 && activeIndex < roster.Count)
                {
                    var otherType = BepinexPlugin.ActivePlayerType.Value == TypeAIndex
                        ? TypeBIndex
                        : TypeAIndex;
                    if (!HasWonLoadout(activeId, otherType))
                    {
                        nextId = activeId;
                        nextLoadout = GetLoadoutName(otherType);
                    }
                    else
                    {
                        nextId = roster[(activeIndex + 1) % roster.Count];
                        nextLoadout = FormatLoadoutChoices(GetUnclearedLoadouts(nextId));
                    }
                }
                else
                {
                    nextId = roster[0];
                    nextLoadout = FormatLoadoutChoices(GetUnclearedLoadouts(nextId));
                }
            }

            return $"<b>Rotating Win Streak</b>\n" +
                   $"No-restart streak: {BepinexPlugin.NoRestartWins.Value}\n" +
                   $"Restart-tolerant streak: {BepinexPlugin.Wins.Value}\n" +
                   $"Characters cleared: {CountWonCharacters(roster)}/{roster.Count}\n" +
                   $"Loadouts cleared: {CountWonLoadouts(roster)}/{roster.Count * 2}\n" +
                   $"Fate: {BepinexPlugin.RulesetFateMode.Value}\n" +
                   $"Playing: {activeId}\n" +
                   $"Next on win: {nextId} ({nextLoadout})";
        }

        internal static string FormatLoadoutChoices(List<int> playerTypes)
        {
            return playerTypes.Count switch
            {
                0 => "both loadouts already cleared",
                1 => GetLoadoutName(playerTypes[0]),
                _ => "Type A or Type B"
            };
        }

        internal static int FindRosterIndex(List<string> roster, string id)
        {
            return roster.FindIndex(item => string.Equals(item, id, StringComparison.OrdinalIgnoreCase));
        }

        internal static void BeginRun(string characterId, int playerType)
        {
            // Store the selected character/type before game startup so results can be matched later.
            EnsureRosterSignature();
            _winContinuationAvailable = false;
            _continueRotationRequest = false;

            var roster = ParseCharacterIds();
            BepinexPlugin.ActiveRun.Value = true;
            BepinexPlugin.ActiveRunHadCountedReload.Value = ProgressDefaults.False;
            BepinexPlugin.ActiveCharacterId.Value = characterId;
            BepinexPlugin.ActivePlayerType.Value = playerType;
            BepinexPlugin.ActiveRosterIndex.Value = FindRosterIndex(roster, characterId);
            BepinexPlugin.PendingLossChoice.Value = ProgressDefaults.False;
            BepinexPlugin.PendingCharacterId.Value = ProgressDefaults.EmptyText;
            BepinexPlugin.PendingPlayerType.Value = ProgressDefaults.Unassigned;
            BepinexPlugin.FailedCharacterId.Value = ProgressDefaults.EmptyText;
            BepinexPlugin.FailedPlayerType.Value = ProgressDefaults.InitialPlayerType;
            BepinexPlugin.FailedRosterIndex.Value = ProgressDefaults.Unassigned;
            BepinexPlugin.SaveProgress();
        }

        internal static void ShowDialogForPendingLoss()
        {
            BepinexPlugin.PendingLossChoice.Value = ProgressDefaults.False;
            BepinexPlugin.PendingCharacterId.Value = ProgressDefaults.EmptyText;
            BepinexPlugin.PendingPlayerType.Value = ProgressDefaults.Unassigned;
            BepinexPlugin.SaveProgress();
            BepinexPlugin.Instance.StartCoroutine(ShowLossNoticeNextFrame());
        }

        internal static void ShowError(string text)
        {
            BepinexPlugin.Instance.StartCoroutine(ShowErrorNextFrame(text));
        }

        internal static void ShowChallengeConfirmation(
            StartGamePanel panel,
            string targetId,
            int playerType,
            string text,
            string rightColumnText = null,
            bool cancelEndsStreak = false,
            bool autoStart = false)
        {
            ShowDialog(
                text,
                () =>
                {
                    BeginChallengeSelection(panel, targetId, playerType);
                    if (autoStart && SelectionArmed)
                    {
                        panel.characterConfirmButton.onClick.Invoke();
                        panel.difficultyConfirmButton.onClick.Invoke();
                    }
                },
                () =>
                {
                    if (cancelEndsStreak)
                    {
                        BepinexPlugin.Instance.StartCoroutine(ShowEndStreakConfirmationNextFrame());
                    }
                },
                new ShowMessageAdditionalParameters
                {
                    CharacterPortrait = GetCharacterStandPortrait(targetId),
                    RightColumnText = rightColumnText,
                    AutoSizeFont = true
                });
        }

        private static IEnumerator ShowEndStreakConfirmationNextFrame()
        {
            yield return null;
            ShowEndStreakConfirmation();
        }

        internal static void ShowEndStreakConfirmation()
        {
            ShowDialog(
                "End the rotating win streak now? This clears both streak counters and all completed loadouts for this profile.",
                EndStreakManually);
        }

        internal static void ShowCompletedStreak()
        {
            ShowDialog(
                "Every configured character loadout has been cleared. The rotating win streak is complete.\n\n" +
                "Confirm: End and clear this streak. Cancel: Keep the completed results.",
                EndStreakManually);
        }

        internal static void ShowRunModeConfirmation(Action useRotatingMode, Action useNormalMode)
        {
            ShowDialog(
                "A rotating win streak is active for this profile. Use rotating win streak mode for this run?\n\n" +
                "Confirm: Count this run toward the rotation. Cancel: Start a normal run and keep the streak unchanged. " +
                "A different Fate, difficulty, puzzle set, or Jade Box selection resets the existing streak.",
                useRotatingMode,
                useNormalMode);
        }

        internal static void ResetCharacterSelection(StartGamePanel panel)
        {
            ClearSelection();
            panel.characterLeftButton.interactable = true;
            panel.characterRightButton.interactable = true;
            foreach (var characterButton in panel._playerButtons.Values)
            {
                characterButton.Interactable = true;
            }

            foreach (var setup in panel.characterSetupList)
            {
                setup.GetComponent<Button>().interactable = true;
            }
        }

        internal static void ClearSelection()
        {
            SelectionArmed = false;
            SelectionTargetId = null;
        }

        internal static void ArmSelection(string targetId)
        {
            SelectionTargetId = targetId;
            SelectionArmed = true;
        }

        internal static void BeginTrackedRun(string characterId, int playerType)
        {
            BeginRun(characterId, playerType);
            ClearSelection();
        }

        internal static bool RecordResult(GameResultData result)
        {
            _winContinuationAvailable = false;
            if (!IsRunActive)
            {
                return false;
            }

            if (!string.Equals(result.PlayerId, BepinexPlugin.ActiveCharacterId.Value, StringComparison.OrdinalIgnoreCase))
            {
                BepinexPlugin.Log.DoLog(
                    $"The rotating run ended with player '{result.PlayerId}', but the tracked character was '{BepinexPlugin.ActiveCharacterId.Value}'.",
                    LogLevel.Warning);
            }

            // Ignore results from ordinary runs; only the selected rotating mode affects progress.
            if (result.Type == GameResultType.Failure)
            {
                RecordLoss();
                return false;
            }

            if (BepinexPlugin.RequirePerfectResolution.Value &&
                result.Type != GameResultType.TrueEnd)
            {
                RecordLoss(
                    $"The run ended with {result.Type}, which does not meet the Perfect-resolution requirement.");
                return false;
            }

            RecordWin();
            _winContinuationAvailable = TryGetRoster(out var roster, out _) &&
                !IsRosterComplete(roster);
            return _winContinuationAvailable;
        }

        internal static bool BeginWinContinuation()
        {
            if (!_winContinuationAvailable)
            {
                return false;
            }

            _winContinuationAvailable = false;
            _continueRotationRequest = true;
            return true;
        }

        internal static bool ContinueRotationRequestPending => _continueRotationRequest;

        internal static bool ConsumeContinueRotationRequest()
        {
            var pending = _continueRotationRequest;
            _continueRotationRequest = false;
            return pending;
        }

        internal static void RecordAbandonedRun()
        {
            // Returning to character selection with an active tracked run means it was not completed.
            if (IsRunActive)
            {
                BepinexPlugin.DebugLog.DoLog("Treating an unfinished rotating run as a loss.");
                RecordLoss();
            }
        }

        internal static void PrepareRunResume(GameRunSaveData saveData)
        {
            // Associate the exemption with this save object so unrelated Restore calls stay untouched.
            _pendingReloadData = saveData;
            _pendingReloadShouldCount = false;
            _pendingReloadIsResume = true;
        }

        internal static void PrepareStationReentry(GameRunController currentRun, GameRunSaveData saveData)
        {
            if (currentRun == null || saveData == null)
            {
                _pendingReloadData = null;
                BepinexPlugin.Log.DoLog(
                    "Could not inspect the run state before a station restart.",
                    LogLevel.Error);
                return;
            }

            // EnterMapNode saves a checkpoint before node generation; compare it with live RNG states
            // to detect whether re-entry could reroll a random outcome.
            var currentState = currentRun.Save();
            _pendingReloadData = saveData;
            _pendingReloadShouldCount = HasRandomStateChanged(saveData, currentState);
            _pendingReloadIsResume = false;
        }

        internal static void ApplyReloadDecision(GameRunSaveData saveData, ref bool plusOne)
        {
            // Only change the game's increment for the exact resume/re-entry operation we classified.
            if (!ReferenceEquals(saveData, _pendingReloadData))
            {
                return;
            }

            var shouldCount = _pendingReloadShouldCount;
            var isResume = _pendingReloadIsResume;
            _pendingReloadData = null;
            _pendingReloadShouldCount = false;
            _pendingReloadIsResume = false;

            if (!plusOne)
            {
                return;
            }

            if (!shouldCount)
            {
                plusOne = false;
                BepinexPlugin.DebugLog.DoLog(isResume
                    ? "Resuming a suspended run; ReloadTimes was not incremented."
                    : "Station state had no RNG changes; ReloadTimes was not incremented.");
                return;
            }

            if (IsRunActive)
            {
                if (!BepinexPlugin.ActiveRunHadCountedReload.Value)
                {
                    BepinexPlugin.DebugLog.DoLog(
                        "A station restart after RNG state changed reset the no-restart streak.");
                }

                BepinexPlugin.ActiveRunHadCountedReload.Value = true;
                BepinexPlugin.NoRestartWins.Value = ProgressDefaults.Zero;
                BepinexPlugin.SaveProgress();
            }
        }

        private static bool HasRandomStateChanged(GameRunSaveData checkpoint, GameRunSaveData current)
        {
            // Any advanced LBoL RNG stream is treated as a possible restart-manipulable result.
            return checkpoint.RootRng != current.RootRng ||
                   checkpoint.StationRng != current.StationRng ||
                   checkpoint.ShopRng != current.ShopRng ||
                   checkpoint.AdventureRng != current.AdventureRng ||
                   checkpoint.ExhibitRng != current.ExhibitRng ||
                   checkpoint.ShiningExhibitRng != current.ShiningExhibitRng ||
                   checkpoint.CardRng != current.CardRng ||
                   checkpoint.GamerunEventRng != current.GamerunEventRng ||
                   checkpoint.BattleRng != current.BattleRng ||
                   checkpoint.BattleCardRng != current.BattleCardRng ||
                   checkpoint.BattleTransformCardRng != current.BattleTransformCardRng ||
                   checkpoint.ShuffleRng != current.ShuffleRng ||
                   checkpoint.EnemyMoveRng != current.EnemyMoveRng ||
                   checkpoint.EnemyBattleRng != current.EnemyBattleRng ||
                   checkpoint.DebutRng != current.DebutRng ||
                   checkpoint.UISeed != current.UISeed;
        }

        private static void RecordWin()
        {
            var roster = ParseCharacterIds();
            var activeId = BepinexPlugin.ActiveCharacterId.Value;
            var activeIndex = FindRosterIndex(roster, activeId);
            var playerType = BepinexPlugin.ActivePlayerType.Value;
            if (activeIndex < 0 || playerType is not (TypeAIndex or TypeBIndex))
            {
                BepinexPlugin.Log.DoLog(
                    $"Could not record a rotating win for character '{activeId}' and loadout index {playerType}.",
                    LogLevel.Error);
            }
            else
            {
                var wonLoadouts = ParseWonLoadouts();
                if (wonLoadouts.Add(LoadoutKey(roster[activeIndex], playerType)))
                {
                    BepinexPlugin.Wins.Value++;
                    // A counted reload already reset this counter; only clean runs extend it.
                    if (!BepinexPlugin.ActiveRunHadCountedReload.Value)
                    {
                        BepinexPlugin.NoRestartWins.Value++;
                    }

                    BepinexPlugin.WonLoadoutIds.Value = string.Join(";", wonLoadouts);

                    var characterComplete =
                        wonLoadouts.Contains(LoadoutKey(roster[activeIndex], TypeAIndex)) &&
                        wonLoadouts.Contains(LoadoutKey(roster[activeIndex], TypeBIndex));
                    BepinexPlugin.NextIndex.Value = characterComplete
                        ? (activeIndex + 1) % roster.Count
                        : activeIndex;
                }
                else
                {
                    BepinexPlugin.Log.DoLog(
                        $"The rotating win for '{activeId}' {GetLoadoutName(playerType)} was already recorded.",
                        LogLevel.Warning);
                }
            }

            ClearActiveRun();
            ClearFailureChoice();
            BepinexPlugin.SaveProgress();
        }

        private static void RecordLoss(string reason = null)
        {
            _winContinuationAvailable = false;
            _continueRotationRequest = false;
            var failedId = BepinexPlugin.ActiveCharacterId.Value;
            var failedType = BepinexPlugin.ActivePlayerType.Value;
            var failedIndex = BepinexPlugin.ActiveRosterIndex.Value;

            // A run loss resets both streaks and rotation progress while retaining context for the notice.
            BepinexPlugin.Wins.Value = ProgressDefaults.Zero;
            BepinexPlugin.NoRestartWins.Value = ProgressDefaults.Zero;
            BepinexPlugin.NextIndex.Value = ProgressDefaults.Zero;
            BepinexPlugin.WonLoadoutIds.Value = ProgressDefaults.EmptyText;
            BepinexPlugin.FailedCharacterId.Value = failedId;
            BepinexPlugin.FailedPlayerType.Value = failedType;
            BepinexPlugin.FailedRosterIndex.Value = failedIndex;
            BepinexPlugin.PendingLossChoice.Value = true;
            BepinexPlugin.PendingCharacterId.Value = ProgressDefaults.EmptyText;
            BepinexPlugin.PendingPlayerType.Value = ProgressDefaults.Unassigned;
            ClearActiveRun();
            BepinexPlugin.SaveProgress();

            BepinexPlugin.Instance.StartCoroutine(ShowLossNoticeNextFrame(reason));
        }

        internal static void EndStreakManually()
        {
            ResetProgress();
            BepinexPlugin.SaveProgress();
            BepinexPlugin.Log.DoLog("The rotating win streak was ended manually.", LogLevel.Info);
        }

        internal static void ClearActiveRun()
        {
            BepinexPlugin.ActiveRun.Value = ProgressDefaults.False;
            BepinexPlugin.ActiveRunHadCountedReload.Value = ProgressDefaults.False;
            BepinexPlugin.ActiveCharacterId.Value = ProgressDefaults.EmptyText;
            BepinexPlugin.ActivePlayerType.Value = ProgressDefaults.InitialPlayerType;
            BepinexPlugin.ActiveRosterIndex.Value = ProgressDefaults.Unassigned;
        }

        private static void ClearFailureChoice()
        {
            BepinexPlugin.PendingLossChoice.Value = ProgressDefaults.False;
            BepinexPlugin.PendingCharacterId.Value = ProgressDefaults.EmptyText;
            BepinexPlugin.PendingPlayerType.Value = ProgressDefaults.Unassigned;
            BepinexPlugin.FailedCharacterId.Value = ProgressDefaults.EmptyText;
            BepinexPlugin.FailedPlayerType.Value = ProgressDefaults.InitialPlayerType;
            BepinexPlugin.FailedRosterIndex.Value = ProgressDefaults.Unassigned;
        }

        private static void ResetProgress()
        {
            // Invalidate shared rotation state when its roster or ruleset no longer matches.
            BepinexPlugin.Wins.Value = ProgressDefaults.Zero;
            BepinexPlugin.NoRestartWins.Value = ProgressDefaults.Zero;
            BepinexPlugin.NextIndex.Value = ProgressDefaults.Zero;
            BepinexPlugin.WonLoadoutIds.Value = ProgressDefaults.EmptyText;
            ClearActiveRun();
            ClearFailureChoice();
            BepinexPlugin.PendingLossChoice.Value = ProgressDefaults.False;
        }

        private static IEnumerator ShowLossNoticeNextFrame(string reason = null)
        {
            yield return null;
            var failedCharacterName = GetCharacterDisplayName(BepinexPlugin.FailedCharacterId.Value);
            var reasonText = string.IsNullOrEmpty(reason) ? "" : $"\n\n{reason}";
            DialogUtilities.ShowMessage(new MessageContent
            {
                Icon = MessageIcon.Warning,
                Buttons = DialogButtons.Confirm,
                Text = $"Your rotating win streak ended with {failedCharacterName}. " +
                    $"Both streaks and all cleared loadouts have been reset.{reasonText}\n\n" +
                    "Choose any character using the normal character selection screen, then select Rotating Win Streak to begin a new streak.",
                OnConfirm = OnLossNoticeConfirmed
            }, new ShowMessageAdditionalParameters
            {
                CharacterPortrait = GetCharacterDefeatedPortrait(BepinexPlugin.FailedCharacterId.Value)
            });
        }

        private static void OnLossNoticeConfirmed()
        {
            ClearFailureChoice();
            BepinexPlugin.SaveProgress();
        }

        private static void ShowDialog(
            string text,
            Action onConfirm = null,
            Action onCancel = null,
            ShowMessageAdditionalParameters additionalParameters = null)
        {
            DialogUtilities.ShowMessage(new MessageContent
            {
                Icon = MessageIcon.Warning,
                Buttons = DialogButtons.ConfirmCancel,
                Text = text,
                OnConfirm = onConfirm,
                OnCancel = onCancel
            }, additionalParameters ?? null);
        }

        private static Sprite GetCharacterDefeatedPortrait(string characterId)
        {
            if (string.IsNullOrWhiteSpace(characterId) || !UiManager.HasPanel<GameResultPanel>())
            {
                return null;
            }

            if (PlayerPortraitUtilities.TryGetDefeatedStand(characterId, out var portrait))
            {
                return portrait;
            }

            BepinexPlugin.Log.DoLog(
                $"No defeated CharacterStand portrait is loaded for '{characterId}'.",
                LogLevel.Warning);
            return null;
        }

        private static string GetCharacterDisplayName(string characterId)
        {
            if (string.IsNullOrWhiteSpace(characterId))
            {
                return "the previous character";
            }

            return Library.TryCreatePlayerUnit(characterId)?.Name ?? characterId;
        }

        private static Sprite GetCharacterStandPortrait(string characterId)
        {
            if (string.IsNullOrWhiteSpace(characterId) || !UiManager.HasPanel<StartGamePanel>())
            {
                return null;
            }

            if (PlayerPortraitUtilities.TryGetCharacterStand(characterId, out var portrait))
            {
                return portrait;
            }

            BepinexPlugin.Log.DoLog(
                $"No CharacterStand portrait is loaded for '{characterId}'.",
                LogLevel.Warning);
            return null;
        }

        private static void BeginChallengeSelection(
            StartGamePanel panel,
            string targetId,
            int playerType)
        {
            // Lock the roster character and, when already chosen, its type before normal setup continues.
            var index = panel._players.FindIndex(
                player => string.Equals(player.Id, targetId, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                ShowError($"The character '{targetId}' is not currently selectable. Check the roster ID and ensure its mod is enabled.");
                return;
            }

            if (playerType < -1 || playerType > 1)
            {
                ShowError($"The saved Type selection for '{targetId}' is invalid.");
                return;
            }

            SelectionTargetId = panel._players[index].Id;
            SelectionArmed = true;
            panel.SelectPlayer(index, true);
            panel.SelectType(playerType < 0 ? 0 : playerType);
            panel.characterLeftButton.interactable = false;
            panel.characterRightButton.interactable = false;
            foreach (var playerButton in panel._playerButtons)
            {
                playerButton.Value.Interactable = ReferenceEquals(playerButton.Key, panel._players[index].Config);
            }

            for (var i = 0; i < panel.characterSetupList.Count; i++)
            {
                panel.characterSetupList[i].GetComponent<Button>().interactable = playerType < 0 || i == playerType;
            }

            panel.characterPanelRoot.interactable = true;
        }

        private static IEnumerator ShowErrorNextFrame(string text)
        {
            yield return null;
            ShowInfo(text);
        }

        private static void ShowInfo(string text)
        {
            DialogUtilities.ShowMessage(new MessageContent
            {
                Icon = MessageIcon.Warning,
                Buttons = DialogButtons.Confirm,
                Text = text
            });
        }
    }

    /// <summary>
    /// Adds the rotating-mode button to the existing character-selection screen.
    /// </summary>
    [HarmonyPatch(typeof(StartGamePanel), "Awake")]
    internal static class StartGamePanelAwakePatch
    {
        private const string ButtonName = "RotatingWinStreakButton";

        private static void Postfix(StartGamePanel __instance)
        {
            var replayButtonTransform = __instance.replayOpeningButton.transform;

            var parent_ReplayOpening = replayButtonTransform.parent;
            if (parent_ReplayOpening == null || parent_ReplayOpening.Find(ButtonName) != null)
            {
                return;
            }

            var replayRect = __instance.replayOpeningButton.GetComponent<RectTransform>();
            if (replayRect == null)
            {
                BepinexPlugin.Log.DoLog(
                    "Could not position the rotating win streak button because the replay-opening button has no RectTransform.",
                    LogLevel.Error);
                return;
            }

            Button button_RotatingWinStreak;
            try
            {
                // This clones the character-confirm action button's visuals, not one of the character portrait buttons.
                // CloneAndConfigure applies its label/click action and size but does not choose its final position.
                button_RotatingWinStreak = ButtonUtilities.CloneAndConfigure(
                    __instance.characterConfirmButton,
                    parent_ReplayOpening,
                    ButtonName,
                    "Rotating\nWin Streak",
                    () => OnRotatingButtonClicked(__instance),
                    minimumSize: new Vector2(190f, 56f),
                    ignoreLayout: true,
                    labelColor: Color.white);
            }
            catch (InvalidOperationException exception)
            {
                BepinexPlugin.Log.DoLog(
                    $"Could not create the rotating win streak button: {exception.Message}",
                    LogLevel.Error);
                return;
            }

            // ButtonUtilities.SetColorScheme(
            //     button,
            //     // GlobalConfig.UiGreen,
            //     new Color(0.20f, 0.55f, 0.28f, 1f),
            //     new Color(0.27f, 0.68f, 0.35f, 1f),
            //     new Color(0.13f, 0.40f, 0.20f, 1f),
            //     new Color(0.27f, 0.68f, 0.35f, 1f));

            button_RotatingWinStreak.interactable = true;
            var rect = button_RotatingWinStreak.GetComponent<RectTransform>();

            // Match the replay button's anchors so both anchored positions use the same local reference point.
            rect.anchorMin = replayRect.anchorMin;
            rect.anchorMax = replayRect.anchorMax;
            rect.pivot = replayRect.pivot;

            // Place this button just to the replay button's right, with a 12-unit gap between their edges.
            // Increase buttonGap to move it farther right; use a negative verticalOffset to move it down.
            const float buttonGap = 12f;
            const float verticalOffset = 0f;
            var horizontalOffset = (replayRect.rect.width + rect.rect.width) / 2f + buttonGap;
            rect.anchoredPosition = replayRect.anchoredPosition + new Vector2(horizontalOffset, verticalOffset);

            var buttonObject = button_RotatingWinStreak.gameObject;
            buttonObject.SetActive(false);
        }

        internal static void OnRotatingButtonClicked(StartGamePanel panel, bool autoStart = false)
        {
            BepinexPlugin.DebugLog.DoLog("Rotating win streak button clicked.", LogLevel.Info);

            RotatingWinStreakState.EnsureRosterSignature();
            if (BepinexPlugin.PendingLossChoice.Value)
            {
                RotatingWinStreakState.ShowDialogForPendingLoss();
                return;
            }

            var hasStreakProgress = RotatingWinStreakState.HasStreakProgress;
            if (!RotatingWinStreakState.TryGetRoster(out var roster, out var error))
            {
                RotatingWinStreakState.ShowError(error);
                return;
            }

            if (RotatingWinStreakState.IsRosterComplete(roster))
            {
                RotatingWinStreakState.ShowCompletedStreak();
                return;
            }

            var pendingId = hasStreakProgress ? BepinexPlugin.PendingCharacterId.Value : "";
            var isStartingNewStreak = !RotatingWinStreakState.HasStreakProgress &&
                string.IsNullOrEmpty(pendingId);
            var selectedCharacterId = isStartingNewStreak ? panel._player?.Id : null;
            var targetId = !string.IsNullOrEmpty(pendingId)
                ? pendingId
                : isStartingNewStreak
                    ? selectedCharacterId
                    : roster[BepinexPlugin.NextIndex.Value];
            if (string.IsNullOrEmpty(targetId) ||
                !roster.Any(id => string.Equals(id, targetId, StringComparison.OrdinalIgnoreCase)))
            {
                RotatingWinStreakState.ShowError(
                    "To start a new rotating win streak, select a character included in the configured roster first.");
                return;
            }

            var playerType = string.IsNullOrEmpty(pendingId)
                ? -1
                : BepinexPlugin.PendingPlayerType.Value;
            if (playerType < 0)
            {
                var unclearedLoadouts = RotatingWinStreakState.GetUnclearedLoadouts(targetId);
                if (unclearedLoadouts.Count == 1)
                {
                    playerType = unclearedLoadouts[0];
                }
            }
            var availableLoadouts = RotatingWinStreakState.GetUnclearedLoadouts(targetId);
            var loadoutText = playerType < 0
                ? RotatingWinStreakState.FormatLoadoutChoices(availableLoadouts)
                : RotatingWinStreakState.GetLoadoutName(playerType);

            var textLeft = $"Rotating Win Streak\n\n" +
                $"No-restart streak: {BepinexPlugin.NoRestartWins.Value}\n" +
                $"Restart-tolerant streak: {BepinexPlugin.Wins.Value}\n" +
                $"Characters cleared: {RotatingWinStreakState.CountWonCharacters(roster)}/{roster.Count}\n" +
                $"Loadouts cleared: {RotatingWinStreakState.CountWonLoadouts(roster)}/{roster.Count * 2}\n" +
                $"Next character: {targetId}\n" +
                $"Loadout to clear: {loadoutText}\n\n";

            var rulesSummary = string.IsNullOrEmpty(BepinexPlugin.RulesetSignature.Value)
                ? "Set by the first run"
                : RotatingWinStreakState.GetCurrentRulesetSummary();
            var textRight = $"Current rules:\n\n{rulesSummary}\n\n" +
                "Warning: Different Fate, Difficulty, Game Mode, Requests, or Jade Boxes reset both streaks and rotation progress.\n\n" +
                (hasStreakProgress
                    ? "Confirm to continue or Cancel to end the streak (you will be asked to confirm)."
                    : "Confirm to continue to the normal character and difficulty setup. Cancel to leave the rotation unchanged.");

            RotatingWinStreakState.ShowChallengeConfirmation(
                panel,
                targetId,
                playerType,
                textLeft,
                textRight,
                cancelEndsStreak: hasStreakProgress,
                autoStart: autoStart);
        }
    }

    /// <summary>
    /// Restores normal character selection and shows the rotating-mode button when the panel opens.
    /// </summary>
    [HarmonyPatch(typeof(StartGamePanel), "OnShowing")]
    internal static class StartGamePanelShowingPatch
    {
        private static void Postfix(StartGamePanel __instance)
        {
            BepinexPlugin.EnsureCurrentProgressProfile();
            RotatingWinStreakState.EnsureRosterSignature();
            RotatingWinStreakState.ResetCharacterSelection(__instance);
            RotatingWinStreakState.RestoreLastRunRuleset(__instance);

            if (RotatingWinStreakState.IsRunActive)
            {
                RotatingWinStreakState.RecordAbandonedRun();
            }

            var buttonObject = __instance.characterConfirmButton.transform.parent.Find("RotatingWinStreakButton");
            if (buttonObject != null)
            {
                buttonObject.gameObject.SetActive(true);
                var label = buttonObject.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.text = "Rotating Win Streak";
                }

                var replayButtonTransform = __instance.replayOpeningButton.transform;
                if (!_layoutHierarchyLogged)
                {
                    LogLayoutHierarchy(replayButtonTransform);
                }
            }

            if (RotatingWinStreakState.ConsumeContinueRotationRequest())
            {
                StartGamePanelAwakePatch.OnRotatingButtonClicked(__instance, autoStart: true);
            }
        }

        private static void LogLayoutHierarchy(Transform start)
        {
            BepinexPlugin.DebugLog.DoLog(
                "Inspecting the replay-opening button and its parent hierarchy for Unity layout groups.",
                LogLevel.Debug);

            var depth = 0;
            for (var current = start; current != null; current = current.parent, depth++)
            {
                var layoutGroups = current.GetComponents<LayoutGroup>();
                var layoutGroupNames = layoutGroups.Length == 0
                    ? "none"
                    : string.Join(", ", layoutGroups.Select(group => $"{group.GetType().Name}(enabled={group.enabled})"));
                var rectDescription = current is RectTransform rect
                    ? $"size={rect.rect.size}, anchorMin={rect.anchorMin}, anchorMax={rect.anchorMax}, pivot={rect.pivot}"
                    : "no RectTransform";

                _layoutHierarchyLogged = BepinexPlugin.DebugLog.DoLog(
                    $"UI layout [{depth}] '{current.name}' (active={current.gameObject.activeInHierarchy}): " +
                    $"LayoutGroups={layoutGroupNames}; {rectDescription}",
                    LogLevel.Debug);
            }
        }

    }

    /// <summary>
    /// Hides the extra button and releases selection locks when leaving character selection.
    /// </summary>
    [HarmonyPatch(typeof(StartGamePanel), "OnHiding")]
    internal static class StartGamePanelHidingPatch
    {
        private static void Postfix(StartGamePanel __instance)
        {
            var buttonObject = __instance.characterConfirmButton.transform.parent.Find("RotatingWinStreakButton");
            if (buttonObject != null)
            {
                buttonObject.gameObject.SetActive(false);
            }

            if (!RotatingWinStreakState.IsRunActive)
            {
                RotatingWinStreakState.ResetCharacterSelection(__instance);
            }
        }
    }

    /// <summary>
    /// Adds a results-screen shortcut for continuing a successful rotating run.
    /// </summary>
    [HarmonyPatch(typeof(GameResultPanel), "Awake")]
    internal static class GameResultPanelContinueButtonPatch
    {
        private const string ButtonName = "RotatingWinStreakContinueButton";
        private static Button _continueButton;
        private static bool _eligibleForCurrentResult;

        private static void Postfix(GameResultPanel __instance)
        {
            var returnButton = __instance.returnButton;
            var parent = returnButton.transform.parent;
            if (parent == null)
            {
                BepinexPlugin.Log.DoLog(
                    "Could not create the continue-rotation button: the results return button has no parent.",
                    LogLevel.Error);
                return;
            }

            var existingButton = parent.Find(ButtonName);
            if (existingButton != null)
            {
                _continueButton = existingButton.GetComponent<Button>();
                if (_continueButton == null)
                {
                    BepinexPlugin.Log.DoLog(
                        "Could not use the continue-rotation button: the existing control has no Button component.",
                        LogLevel.Error);
                    return;
                }

                _continueButton.onClick.RemoveAllListeners();
                _continueButton.onClick.AddListener(() => OnContinueClicked(__instance));
                _continueButton.gameObject.SetActive(false);
                return;
            }

            var returnRect = returnButton.GetComponent<RectTransform>();
            var colors = returnButton.colors;
            // colors.normalColor = new Color(0.20f, 0.55f, 0.28f, 1f);
            // colors.highlightedColor = new Color(0.27f, 0.68f, 0.35f, 1f);
            // colors.pressedColor = new Color(0.13f, 0.40f, 0.20f, 1f);
            // colors.selectedColor = colors.highlightedColor;

            try
            {
                _continueButton = ButtonUtilities.CloneAndConfigure(
                    returnButton,
                    parent,
                    ButtonName,
                    "Continue Rotation",
                    () => OnContinueClicked(__instance),
                    minimumSize: new Vector2(220f, returnRect.sizeDelta.y),
                    ignoreLayout: true,
                    colors: colors);
            }
            catch (InvalidOperationException exception)
            {
                BepinexPlugin.Log.DoLog(
                    $"Could not create the continue-rotation button: {exception.Message}",
                    LogLevel.Error);
                return;
            }

            _continueButton.interactable = true;
            var continueRect = _continueButton.GetComponent<RectTransform>();
            continueRect.anchorMin = returnRect.anchorMin;
            continueRect.anchorMax = returnRect.anchorMax;
            continueRect.pivot = returnRect.pivot;
            // todo: Place this button just above the return button, with a 16-unit gap between their edges.
            continueRect.anchoredPosition =
                returnRect.anchoredPosition + Vector2.up * (continueRect.sizeDelta.y + 16f);
            _continueButton.gameObject.SetActive(false);
        }

        internal static void SetEligibility(bool eligible)
        {
            _eligibleForCurrentResult = eligible;
            RefreshVisibility(UiManager.GetPanel<GameResultPanel>().ReturnVisible);
        }

        internal static void RefreshVisibility(bool returnVisible)
        {
            SetVisible(_eligibleForCurrentResult && returnVisible);
        }

        private static void SetVisible(bool visible)
        {
            if (_continueButton == null)
            {
                return;
            }

            var buttonObject = _continueButton.gameObject;
            buttonObject.SetActive(visible);
            if (!visible)
            {
                return;
            }

            var canvasGroup = buttonObject.GetComponent<CanvasGroup>();
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }
        }

        private static void OnContinueClicked(GameResultPanel panel)
        {
            if (!RotatingWinStreakState.BeginWinContinuation())
            {
                _eligibleForCurrentResult = false;
                SetVisible(false);
                return;
            }

            _eligibleForCurrentResult = false;
            SetVisible(false);
            panel.Hide();
        }
    }

    /// <summary>
    /// Applies the completed rotating run's win or loss to persistent progress and updates the result shortcut.
    /// </summary>
    [HarmonyPatch(typeof(GameResultPanel), "OnShowing")]
    internal static class GameResultPanelShowingPatch
    {
        private static void Postfix(GameResultPanel __instance, GameResultData payload)
        {
            var showContinue = RotatingWinStreakState.RecordResult(payload);
            GameResultPanelContinueButtonPatch.SetEligibility(showContinue);
        }
    }

    /// <summary>
    /// Shows the rotating continuation only after the vanilla results screen enables its return control.
    /// </summary>
    [HarmonyPatch(typeof(GameResultPanel), nameof(GameResultPanel.ReturnVisible), MethodType.Setter)]
    internal static class GameResultPanelContinueButtonVisibilityPatch
    {
        private static void Postfix(bool value)
        {
            GameResultPanelContinueButtonPatch.RefreshVisibility(value);
        }
    }

    /// <summary>
    /// Reopens normal character setup after the results screen's standard exit flow returns to the main menu.
    /// </summary>
    [HarmonyPatch(typeof(MainMenuPanel), "OnShowing")]
    internal static class MainMenuContinueRotationPatch
    {
        private static void Postfix(MainMenuPanel __instance)
        {
            BepinexPlugin.EnsureCurrentProgressProfile();
            if (RotatingWinStreakState.ContinueRotationRequestPending)
            {
                __instance.UI_NewGameClicked();
            }
        }
    }

    /// <summary>
    /// Loads the streak stored for the profile selected in LBoL's profile screen.
    /// </summary>
    [HarmonyPatch(typeof(GameMaster), nameof(GameMaster.SelectProfile))]
    internal static class GameMasterSelectProfilePatch
    {
        private static void Postfix(int? index)
        {
            var profile = Singleton<GameMaster>.Instance.CurrentProfile;
            BepinexPlugin.ActivateProgressProfile(index, profile?.CreationTimestamp);
        }
    }

    /// <summary>
    /// Starts tracking only the run whose character selection was explicitly confirmed in this mode.
    /// </summary>
    [HarmonyPatch]
    internal static class GameMasterStartGamePatch
    {
        private static bool _bypassNextModePrompt;

        // The unseeded overload forwards to the seeded overload, so patch only one to avoid
        // processing the same start twice. Older game versions may expose only the unseeded form.
        private static IEnumerable<MethodBase> TargetMethods()
        {
            var startMethods = typeof(GameMaster)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(method =>
                    method.Name == nameof(GameMaster.StartGame) &&
                    (method.GetParameters().Length == 12 || method.GetParameters().Length == 13))
                .ToArray();
            var supportedParameterCount = startMethods.Any(method => method.GetParameters().Length == 13)
                ? 13
                : 12;
            return startMethods.Where(method => method.GetParameters().Length == supportedParameterCount);
        }

        private static bool Prefix(object[] __args)
        {
            if (_bypassNextModePrompt)
            {
                _bypassNextModePrompt = false;
                return true;
            }

            // Ordinary starts are untouched. A confirmed rotating selection is recorded immediately
            // before the game starts so a crash or abandoned run can be handled on the next visit.
            if (!RotatingWinStreakState.SelectionArmed)
            {
                if (TryPromptForRotatingMode(__args))
                {
                    return false;
                }

                return true;
            }

            var playerIndex = __args.Length == 13 ? 3 : 2;
            if (__args.Length <= playerIndex + 1 ||
                __args[playerIndex] is not PlayerUnit player ||
                __args[playerIndex + 1] is not PlayerType playerType)
            {
                BepinexPlugin.Log.DoLog(
                    "Could not read the selected character from GameMaster.StartGame; the rotating run will not be tracked.",
                    LogLevel.Error);
                RotatingWinStreakState.ClearSelection();
                RotatingWinStreakState.ShowError("Could not read the selected character and loadout. The rotating run was not started.");
                return false;
            }

            var typeIndex = playerType == PlayerType.TypeA ? 0 : 1;
            if (!string.Equals(player.Id, RotatingWinStreakState.SelectionTargetId, StringComparison.OrdinalIgnoreCase))
            {
                BepinexPlugin.Log.DoLog(
                    $"The selected character '{player.Id}' did not match the rotating target '{RotatingWinStreakState.SelectionTargetId}'.",
                    LogLevel.Error);
                RotatingWinStreakState.ClearSelection();
                RotatingWinStreakState.ShowError("The selected character did not match the rotating target. The run was not started.");
                return false;
            }

            var settingsOffset = __args.Length == 13 ? 1 : 0;
            if (__args[settingsOffset] is not GameDifficulty difficulty ||
                __args[settingsOffset + 1] is not PuzzleFlag puzzleFlags ||
                __args[settingsOffset + 9] is not IEnumerable<JadeBox> jadeBoxes ||
                __args[settingsOffset + 11] is not bool showRandomResult)
            {
                BepinexPlugin.Log.DoLog(
                    "Could not read the rotating run's ruleset from GameMaster.StartGame.",
                    LogLevel.Error);
                RotatingWinStreakState.ClearSelection();
                RotatingWinStreakState.ShowError("Could not read the run settings. The rotating run was not started.");
                return false;
            }

            if (__args[settingsOffset + 10] is not GameMode gameMode)
            {
                BepinexPlugin.Log.DoLog(
                    "Could not read the rotating run's game mode.",
                    LogLevel.Error);
                RotatingWinStreakState.ClearSelection();
                RotatingWinStreakState.ShowError("Could not read the game mode. The rotating run was not started.");
                return false;
            }

            RotatingWinStreakState.ApplyRunRuleset(
                difficulty,
                puzzleFlags,
                jadeBoxes,
                showRandomResult,
                gameMode);

            if (RotatingWinStreakState.HasWonLoadout(player.Id, typeIndex))
            {
                var remaining = RotatingWinStreakState.FormatLoadoutChoices(
                    RotatingWinStreakState.GetUnclearedLoadouts(player.Id));
                RotatingWinStreakState.ClearSelection();
                RotatingWinStreakState.ShowError(
                    $"{player.Id} {RotatingWinStreakState.GetLoadoutName(typeIndex)} is already cleared. Select {remaining} instead.");
                return false;
            }

            RotatingWinStreakState.BeginTrackedRun(player.Id, typeIndex);
            return true;
        }

        private static bool TryPromptForRotatingMode(object[] args)
        {
            if (!RotatingWinStreakState.HasStreakProgress)
            {
                return false;
            }

            var playerIndex = args.Length == 13 ? 3 : 2;
            if (args.Length <= playerIndex + 1 ||
                args[playerIndex] is not PlayerUnit player ||
                args[playerIndex + 1] is not PlayerType playerType ||
                !RotatingWinStreakState.TryGetRoster(out var roster, out _) ||
                RotatingWinStreakState.FindRosterIndex(roster, player.Id) < 0)
            {
                return false;
            }

            var typeIndex = playerType == PlayerType.TypeA ? 0 : 1;
            if (RotatingWinStreakState.HasWonLoadout(player.Id, typeIndex))
            {
                return false;
            }

            var startArguments = args.ToArray();
            RotatingWinStreakState.ShowRunModeConfirmation(
                () =>
                {
                    RotatingWinStreakState.ArmSelection(player.Id);
                    InvokeSeededStart(startArguments, bypassModePrompt: false);
                },
                () => InvokeSeededStart(startArguments, bypassModePrompt: true));
            return true;
        }

        private static void InvokeSeededStart(object[] arguments, bool bypassModePrompt)
        {
            var seededArguments = arguments.Length == 13
                ? arguments
                : new object[] { null }.Concat(arguments).ToArray();
            var startMethod = typeof(GameMaster)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(method =>
                    method.Name == nameof(GameMaster.StartGame) &&
                    method.GetParameters().Length == 13);

            _bypassNextModePrompt = bypassModePrompt;
            try
            {
                startMethod.Invoke(null, seededArguments);
            }
            catch (TargetInvocationException exception) when (exception.InnerException != null)
            {
                _bypassNextModePrompt = false;
                BepinexPlugin.Log.DoLog(
                    $"Could not resume the pending game start: {exception.InnerException}",
                    LogLevel.Error);
                RotatingWinStreakState.ShowError("Could not start the selected run. See the mod log for details.");
            }
            catch (Exception exception)
            {
                _bypassNextModePrompt = false;
                BepinexPlugin.Log.DoLog(
                    $"Could not resume the pending game start: {exception}",
                    LogLevel.Error);
                RotatingWinStreakState.ShowError("Could not start the selected run. See the mod log for details.");
            }
        }
    }

    /// <summary>
    /// Keeps normal save-file resumes from increasing the game's ReloadTimes counter.
    /// </summary>
    [HarmonyPatch(typeof(GameMaster), "CoRestoreGameRun")]
    internal static class GameMasterRestoreGameRunPatch
    {
        private static void Prefix(GameRunSaveData saveData)
        {
            RotatingWinStreakState.PrepareRunResume(saveData);
        }
    }

    /// <summary>
    /// Captures RNG advancement before the game restores a station checkpoint.
    /// </summary>
    [HarmonyPatch(typeof(GameMaster), "CoReenterStation")]
    internal static class GameMasterReenterStationPatch
    {
        private static void Prefix(GameMaster __instance, GameRunSaveData saveData)
        {
            RotatingWinStreakState.PrepareStationReentry(__instance.CurrentGameRun, saveData);
        }
    }

    /// <summary>
    /// Overrides ReloadTimes only for the resume or station-reentry request captured above.
    /// </summary>
    [HarmonyPatch(typeof(GameRunController), "Restore")]
    internal static class GameRunControllerRestorePatch
    {
        private static void Prefix(GameRunSaveData data, ref bool plusOne)
        {
            RotatingWinStreakState.ApplyReloadDecision(data, ref plusOne);
        }
    }
}
