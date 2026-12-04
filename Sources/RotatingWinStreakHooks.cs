using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LBoL.Core;
using LBoL.Core.JadeBoxes;
using LBoL.Core.SaveData;
using LBoL.Core.Units;
using LBoL.Presentation;
using LBoL.Presentation.I10N;
using LBoL.Presentation.UI;
using LBoL.Presentation.UI.Dialogs;
using LBoL.Presentation.UI.ExtraWidgets;
using LBoL.Presentation.UI.Panels;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RotatingWinStreak.Sources;

/// <summary>
/// Owns the rotation's persisted state, loss-choice flow, and tracked-run transitions.
/// </summary>
internal static class RotatingWinStreakState
{
    private const int CurrentProgressVersion = 1;
    private const int TypeAIndex = 0;
    private const int TypeBIndex = 1;
    private static GameRunSaveData _pendingReloadData;
    private static bool _pendingReloadShouldCount;
    private static bool _pendingReloadIsResume;
    private static bool _winContinuationAvailable;
    private static bool _continueRotationRequest;
    private static MessageDialog _portraitDialog;
    private static Image _dialogPortrait;
    private static RectTransform _mainTextRect;
    private static RectTransform _subTextRect;
    private static Vector2 _mainTextOriginalOffsetMin;
    private static Vector2 _subTextOriginalOffsetMin;
    private static bool _portraitLayoutCaptured;

    // A one-shot selection lock ties the user's confirmation to the subsequent StartGame call.
    internal static bool SelectionArmed { get; private set; }
    internal static string SelectionTargetId { get; private set; }
    internal static bool IsRunActive => BepinexPlugin.ActiveRun.Value;

    internal static void InitializeRoster()
    {
        if (BepinexPlugin.ProgressVersion.Value != CurrentProgressVersion)
        {
            ResetProgress();
            BepinexPlugin.ProgressVersion.Value = CurrentProgressVersion;
            BepinexPlugin.SaveProgress();
            BepinexPlugin.Log.LogInfo(
                "Reset streak progress to initialize separate Type A and Type B loadout tracking.");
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
            BepinexPlugin.Log.LogWarning("The configured character rotation changed; win streak progress was reset.");
        }

        if (BepinexPlugin.NextIndex.Value < 0 || BepinexPlugin.NextIndex.Value >= ids.Count)
        {
            BepinexPlugin.NextIndex.Value = 0;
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
        bool showRandomResult)
    {
        var fateMode = showRandomResult ? "Reveal Fate" : "Hidden Fate";
        // Sort IDs so equivalent Jade Box selections produce the same signature in any UI order.
        var jadeBoxIds = jadeBoxes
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
            jadeBoxSignature);

        var puzzleSummary = puzzleFlags.ToString();
        var jadeBoxSummary = jadeBoxIds.Length == 0 ? "None" : string.Join(", ", jadeBoxIds);
        var summary =
            $"Fate: {fateMode}; Difficulty: {difficulty}; " +
            $"Puzzle flags: {puzzleSummary}; Jade boxes: {jadeBoxSummary}";

        if (!string.IsNullOrEmpty(BepinexPlugin.RulesetSignature.Value) &&
            !string.Equals(BepinexPlugin.RulesetSignature.Value, signature, StringComparison.Ordinal))
        {
            ResetProgress();
            BepinexPlugin.Log.LogWarning(
                "The run's Fate, difficulty, puzzle flags, or Jade Boxes changed; rotating streak progress was reset.");
        }

        BepinexPlugin.RulesetSignature.Value = signature;
        BepinexPlugin.RulesetSummary.Value = summary;
        BepinexPlugin.RulesetFateMode.Value = fateMode;
        BepinexPlugin.SaveProgress();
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
        BepinexPlugin.ActiveRunHadCountedReload.Value = false;
        BepinexPlugin.ActiveCharacterId.Value = characterId;
        BepinexPlugin.ActivePlayerType.Value = playerType;
        BepinexPlugin.ActiveRosterIndex.Value = FindRosterIndex(roster, characterId);
        BepinexPlugin.PendingLossChoice.Value = false;
        BepinexPlugin.PendingCharacterId.Value = "";
        BepinexPlugin.PendingPlayerType.Value = -1;
        BepinexPlugin.FailedCharacterId.Value = "";
        BepinexPlugin.FailedPlayerType.Value = 0;
        BepinexPlugin.FailedRosterIndex.Value = -1;
        BepinexPlugin.SaveProgress();
    }

    internal static void ShowDialogForPendingLoss()
    {
        ShowRestartOption();
    }

    internal static void ShowError(string text)
    {
        BepinexPlugin.Instance.StartCoroutine(ShowErrorNextFrame(text));
    }

    internal static void ShowChallengeConfirmation(
        StartGamePanel panel,
        string targetId,
        int playerType,
        bool isLossContinuation,
        string text)
    {
        ShowDialog(
            text,
            () => BeginChallengeSelection(panel, targetId, playerType, isLossContinuation),
            () =>
            {
                if (isLossContinuation)
                {
                    DeferLossChoice();
                }
            },
            GetCharacterStandPortrait(targetId));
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
            BepinexPlugin.Log.LogWarning(
                $"The rotating run ended with player '{result.PlayerId}', but the tracked character was '{BepinexPlugin.ActiveCharacterId.Value}'.");
        }

        // Ignore results from ordinary runs; only the selected rotating mode affects progress.
        if (result.Type == GameResultType.Failure)
        {
            RecordLoss();
            return false;
        }

        RecordWin();
        _winContinuationAvailable = TryGetRoster(out _, out _);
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
            BepinexPlugin.Log.LogInfo("Treating an unfinished rotating run as a loss.");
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
            BepinexPlugin.Log.LogError("Could not inspect the run state before a station restart.");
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
            BepinexPlugin.Log.LogInfo(isResume
                ? "Resuming a suspended run; ReloadTimes was not incremented."
                : "Station state had no RNG changes; ReloadTimes was not incremented.");
            return;
        }

        if (IsRunActive)
        {
            if (!BepinexPlugin.ActiveRunHadCountedReload.Value)
            {
                BepinexPlugin.Log.LogInfo(
                    "A station restart after RNG state changed reset the no-restart streak.");
            }

            BepinexPlugin.ActiveRunHadCountedReload.Value = true;
            BepinexPlugin.NoRestartWins.Value = 0;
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
            BepinexPlugin.Log.LogError(
                $"Could not record a rotating win for character '{activeId}' and loadout index {playerType}.");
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
                BepinexPlugin.Log.LogWarning(
                    $"The rotating win for '{activeId}' {GetLoadoutName(playerType)} was already recorded.");
            }
        }

        ClearActiveRun();
        ClearFailureChoice();
        BepinexPlugin.SaveProgress();
    }

    private static void RecordLoss()
    {
        _winContinuationAvailable = false;
        _continueRotationRequest = false;
        var failedId = BepinexPlugin.ActiveCharacterId.Value;
        var failedType = BepinexPlugin.ActivePlayerType.Value;
        var failedIndex = BepinexPlugin.ActiveRosterIndex.Value;

        // A normal run loss resets both streaks and rotation progress, retaining only retry context.
        BepinexPlugin.Wins.Value = 0;
        BepinexPlugin.NoRestartWins.Value = 0;
        BepinexPlugin.NextIndex.Value = 0;
        BepinexPlugin.WonLoadoutIds.Value = "";
        BepinexPlugin.FailedCharacterId.Value = failedId;
        BepinexPlugin.FailedPlayerType.Value = failedType;
        BepinexPlugin.FailedRosterIndex.Value = failedIndex;
        BepinexPlugin.PendingLossChoice.Value = true;
        BepinexPlugin.PendingCharacterId.Value = "";
        BepinexPlugin.PendingPlayerType.Value = -1;
        ClearActiveRun();
        BepinexPlugin.SaveProgress();

        BepinexPlugin.Instance.StartCoroutine(ShowLossChoiceNextFrame());
    }

    internal static void SetPendingTarget(string characterId, int playerType)
    {
        // This continuation is consumed by the rotating button after the dialog closes.
        BepinexPlugin.PendingLossChoice.Value = false;
        BepinexPlugin.PendingCharacterId.Value = characterId;
        BepinexPlugin.PendingPlayerType.Value = playerType;
        BepinexPlugin.SaveProgress();
    }

    internal static void DeferLossChoice()
    {
        // Keep the failure context so the player can reopen the choices from the mode button.
        BepinexPlugin.PendingLossChoice.Value = true;
        BepinexPlugin.PendingCharacterId.Value = "";
        BepinexPlugin.PendingPlayerType.Value = -1;
        BepinexPlugin.SaveProgress();
    }

    internal static void ClearActiveRun()
    {
        BepinexPlugin.ActiveRun.Value = false;
        BepinexPlugin.ActiveRunHadCountedReload.Value = false;
        BepinexPlugin.ActiveCharacterId.Value = "";
        BepinexPlugin.ActivePlayerType.Value = 0;
        BepinexPlugin.ActiveRosterIndex.Value = -1;
    }

    private static void ClearFailureChoice()
    {
        BepinexPlugin.PendingLossChoice.Value = false;
        BepinexPlugin.PendingCharacterId.Value = "";
        BepinexPlugin.PendingPlayerType.Value = -1;
        BepinexPlugin.FailedCharacterId.Value = "";
        BepinexPlugin.FailedPlayerType.Value = 0;
        BepinexPlugin.FailedRosterIndex.Value = -1;
    }

    private static void ResetProgress()
    {
        // Invalidate shared rotation state when its roster or ruleset no longer matches.
        BepinexPlugin.Wins.Value = 0;
        BepinexPlugin.NoRestartWins.Value = 0;
        BepinexPlugin.NextIndex.Value = 0;
        BepinexPlugin.WonLoadoutIds.Value = "";
        ClearActiveRun();
        ClearFailureChoice();
        BepinexPlugin.PendingLossChoice.Value = false;
    }

    private static IEnumerator ShowLossChoiceNextFrame()
    {
        yield return null;
        ShowRestartOption();
    }

    private static void ShowRestartOption()
    {
        if (!TryGetRoster(out var roster, out var error))
        {
            DeferLossChoice();
            ShowError(error);
            return;
        }

        var firstCharacterId = roster[0];
        // MessageDialog only supports Confirm/Cancel, so the three choices are presented in sequence.
        ShowDialog(
            "Your rotating win streak ended. Both streaks and all cleared loadouts have been reset.\n\n" +
            $"Confirm: Restart with {firstCharacterId}, Type A.\n" +
            "Cancel: Choose between retrying the failed character or taking the next character.",
            () => SetPendingTarget(firstCharacterId, TypeAIndex),
            () => BepinexPlugin.Instance.StartCoroutine(ShowRetryOptionNextFrame()),
            GetCharacterDefeatedPortrait(BepinexPlugin.FailedCharacterId.Value));
    }

    private static IEnumerator ShowRetryOptionNextFrame()
    {
        yield return null;
        ShowDialog(
            $"Confirm: Retry {BepinexPlugin.FailedCharacterId.Value} with the same Type.\n" +
            "Cancel: See the next-character option.",
            () => SetPendingTarget(
                BepinexPlugin.FailedCharacterId.Value,
                BepinexPlugin.FailedPlayerType.Value),
            () => BepinexPlugin.Instance.StartCoroutine(ShowNextCharacterOptionNextFrame()),
            GetCharacterDefeatedPortrait(BepinexPlugin.FailedCharacterId.Value));
    }

    private static IEnumerator ShowNextCharacterOptionNextFrame()
    {
        yield return null;
        var roster = ParseCharacterIds();
        // The next option follows the failed roster position and wraps to the first character.
        var nextIndex = FindRosterIndex(roster, BepinexPlugin.FailedCharacterId.Value);
        if (nextIndex < 0)
        {
            nextIndex = 0;
        }
        else if (roster.Count > 0)
        {
            nextIndex = (nextIndex + 1) % roster.Count;
        }

        var nextId = roster.Count > 0 ? roster[nextIndex] : "the first configured character";
        ShowDialog(
            $"Confirm: Continue with {nextId} and choose Type A or B.\n" +
            "Cancel: Decide later; the rotating win streak button will reopen these choices.",
            () =>
            {
                if (roster.Count > 0)
                {
                    SetPendingTarget(nextId, -1);
                }
                else
                {
                    DeferLossChoice();
                    ShowError("The character roster is empty. Add character IDs in the mod configuration.");
                }
            },
            DeferLossChoice,
            roster.Count > 0 ? GetCharacterStandPortrait(nextId) : null);
    }

    private static void ShowDialog(
        string text,
        Action onConfirm = null,
        Action onCancel = null,
        Sprite characterPortrait = null)
    {
        var dialog = UiManager.GetDialog<MessageDialog>();
        SetDialogPortrait(dialog, characterPortrait);
        dialog.Show(new MessageContent
        {
            Icon = MessageIcon.Warning,
            Buttons = DialogButtons.ConfirmCancel,
            Text = text,
            OnConfirm = onConfirm,
            OnCancel = onCancel
        });
    }

    private static Sprite GetCharacterDefeatedPortrait(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId) || !UiManager.HasPanel<GameResultPanel>())
        {
            return null;
        }

        var portraits = UiManager.GetPanel<GameResultPanel>().characterDefeatPortraits;
        if (portraits.TryGetValue(characterId, out var portrait))
        {
            return portrait;
        }

        var match = portraits.FirstOrDefault(entry =>
            string.Equals(entry.Key, characterId, StringComparison.OrdinalIgnoreCase));
        if (match.Value != null)
        {
            return match.Value;
        }

        BepinexPlugin.Log.LogWarning(
            $"No defeated CharacterStand portrait is loaded for '{characterId}'.");
        return null;
    }

    private static Sprite GetCharacterStandPortrait(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId) || !UiManager.HasPanel<StartGamePanel>())
        {
            return null;
        }

        var portraits = UiManager.GetPanel<StartGamePanel>().standPicList;
        if (portraits.TryGetValue(characterId, out var portrait))
        {
            return portrait;
        }

        var match = portraits.FirstOrDefault(entry =>
            string.Equals(entry.Key, characterId, StringComparison.OrdinalIgnoreCase));
        if (match.Value != null)
        {
            return match.Value;
        }

        BepinexPlugin.Log.LogWarning(
            $"No CharacterStand portrait is loaded for '{characterId}'.");
        return null;
    }

    private static void SetDialogPortrait(MessageDialog dialog, Sprite portrait)
    {
        if (!_portraitLayoutCaptured || !ReferenceEquals(_portraitDialog, dialog))
        {
            ResetDialogPortrait(_portraitDialog);
            _portraitDialog = dialog;
            _mainTextRect = dialog.mainText.rectTransform;
            _subTextRect = dialog.subText.rectTransform;
            _mainTextOriginalOffsetMin = _mainTextRect.offsetMin;
            _subTextOriginalOffsetMin = _subTextRect.offsetMin;

            var portraitObject = new GameObject(
                "RotatingWinStreakCharacterPortrait",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            portraitObject.transform.SetParent(_mainTextRect.parent, false);
            portraitObject.transform.SetSiblingIndex(_mainTextRect.GetSiblingIndex());
            _dialogPortrait = portraitObject.GetComponent<Image>();
            _dialogPortrait.preserveAspect = true;
            _dialogPortrait.raycastTarget = false;
            _portraitLayoutCaptured = true;
        }

        ResetDialogPortraitLayout();
        if (portrait == null)
        {
            return;
        }

        var portraitRect = (RectTransform)_dialogPortrait.transform;
        var parentRect = (RectTransform)_mainTextRect.parent;
        var height = Mathf.Min(250f, parentRect.rect.height - 16f);
        if (height <= 0f)
        {
            height = 220f;
        }

        var aspectRatio = portrait.rect.height > 0f ? portrait.rect.width / portrait.rect.height : 0.75f;
        var width = Mathf.Min(190f, height * aspectRatio);
        const float portraitPadding = 18f;

        _dialogPortrait.sprite = portrait;
        _dialogPortrait.gameObject.SetActive(true);
        portraitRect.anchorMin = new Vector2(0f, 0.5f);
        portraitRect.anchorMax = new Vector2(0f, 0.5f);
        portraitRect.pivot = new Vector2(0f, 0.5f);
        portraitRect.sizeDelta = new Vector2(width, height);
        portraitRect.anchoredPosition = new Vector2(_mainTextOriginalOffsetMin.x + 8f, 0f);
        _mainTextRect.offsetMin = _mainTextOriginalOffsetMin + Vector2.right * (width + portraitPadding);
        _subTextRect.offsetMin = _subTextOriginalOffsetMin + Vector2.right * (width + portraitPadding);
    }

    internal static void ClearDialogPortrait(MessageDialog dialog)
    {
        if (!ReferenceEquals(_portraitDialog, dialog))
        {
            return;
        }

        ResetDialogPortraitLayout();
    }

    private static void ResetDialogPortrait(MessageDialog dialog)
    {
        if (dialog == null || !ReferenceEquals(_portraitDialog, dialog))
        {
            return;
        }

        ResetDialogPortraitLayout();
    }

    private static void ResetDialogPortraitLayout()
    {
        if (!_portraitLayoutCaptured)
        {
            return;
        }

        if (_mainTextRect != null)
        {
            _mainTextRect.offsetMin = _mainTextOriginalOffsetMin;
        }

        if (_subTextRect != null)
        {
            _subTextRect.offsetMin = _subTextOriginalOffsetMin;
        }

        if (_dialogPortrait != null)
        {
            _dialogPortrait.sprite = null;
            _dialogPortrait.gameObject.SetActive(false);
        }
    }

    private static void BeginChallengeSelection(
        StartGamePanel panel,
        string targetId,
        int playerType,
        bool isLossContinuation)
    {
        // Lock the roster character and, when already chosen, its type before normal setup continues.
        var index = panel._players.FindIndex(
            player => string.Equals(player.Id, targetId, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            if (isLossContinuation)
            {
                DeferLossChoice();
            }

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
        UiManager.GetDialog<MessageDialog>().Show(new MessageContent
        {
            Icon = MessageIcon.Warning,
            Buttons = DialogButtons.Confirm,
            Text = text
        });
    }
}

/// <summary>
/// Restores the stock message layout after a rotating-mode portrait dialog closes.
/// </summary>
[HarmonyPatch(typeof(MessageDialog), "OnHiding")]
internal static class MessageDialogPortraitCleanupPatch
{
    private static void Postfix(MessageDialog __instance)
    {
        RotatingWinStreakState.ClearDialogPortrait(__instance);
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
        var parent = __instance.characterConfirmButton.transform.parent;
        if (parent == null || parent.Find(ButtonName) != null)
        {
            return;
        }

        var buttonObject = UnityEngine.Object.Instantiate(
            __instance.characterConfirmButton.gameObject,
            parent,
            false);
        buttonObject.name = ButtonName;

        var button = buttonObject.GetComponent<Button>();
        if (button == null)
        {
            BepinexPlugin.Log.LogError("Could not create the rotating win streak button: the character confirm control has no Button component.");
            UnityEngine.Object.Destroy(buttonObject);
            return;
        }

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => OnRotatingButtonClicked(__instance));
        button.interactable = true;

        var colors = button.colors;
        colors.normalColor = new Color(0.20f, 0.55f, 0.28f, 1f);
        colors.highlightedColor = new Color(0.27f, 0.68f, 0.35f, 1f);
        colors.pressedColor = new Color(0.13f, 0.40f, 0.20f, 1f);
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;

        foreach (var localizedText in buttonObject.GetComponentsInChildren<LocalizedText>(true))
        {
            UnityEngine.Object.Destroy(localizedText);
        }

        foreach (var tooltip in buttonObject.GetComponentsInChildren<SimpleTooltipSource>(true))
        {
            UnityEngine.Object.Destroy(tooltip);
        }

        foreach (var eventTrigger in buttonObject.GetComponentsInChildren<EventTrigger>(true))
        {
            UnityEngine.Object.Destroy(eventTrigger);
        }

        var label = buttonObject.GetComponentInChildren<TMP_Text>(true);
        if (label == null)
        {
            BepinexPlugin.Log.LogError("Could not label the rotating win streak button: no TextMeshPro label was found.");
            UnityEngine.Object.Destroy(buttonObject);
            return;
        }

        label.text = "Rotating\nWin Streak";
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMin = 14f;
        label.fontSizeMax = 22f;
        label.color = Color.white;

        var layout = buttonObject.GetComponent<LayoutElement>() ?? buttonObject.AddComponent<LayoutElement>();
        layout.ignoreLayout = true;

        var rect = buttonObject.GetComponent<RectTransform>();
        var parentRect = parent as RectTransform;
        var canvas = __instance.GetComponentInParent<Canvas>();
        if (rect == null || parentRect == null || canvas == null)
        {
            BepinexPlugin.Log.LogError("Could not position the rotating win streak button because the character screen has no usable canvas layout.");
            UnityEngine.Object.Destroy(buttonObject);
            return;
        }

        rect.sizeDelta = new Vector2(Mathf.Max(rect.sizeDelta.x, 190f), Mathf.Max(rect.sizeDelta.y, 56f));
        var screenPosition = new Vector2(Screen.width * 0.16f, Screen.height * 0.12f);
        var eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screenPosition, eventCamera, out var localPosition))
        {
            BepinexPlugin.Log.LogError("Could not map the rotating win streak button position into the character screen.");
            UnityEngine.Object.Destroy(buttonObject);
            return;
        }

        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = localPosition;
        buttonObject.SetActive(false);
    }

    internal static void OnRotatingButtonClicked(StartGamePanel panel)
    {
        RotatingWinStreakState.EnsureRosterSignature();
        if (BepinexPlugin.PendingLossChoice.Value)
        {
            RotatingWinStreakState.ShowDialogForPendingLoss();
            return;
        }

        if (!RotatingWinStreakState.TryGetRoster(out var roster, out var error))
        {
            RotatingWinStreakState.ShowError(error);
            return;
        }

        var pendingId = BepinexPlugin.PendingCharacterId.Value;
        var targetId = string.IsNullOrEmpty(pendingId)
            ? roster[BepinexPlugin.NextIndex.Value]
            : pendingId;
        var playerType = string.IsNullOrEmpty(pendingId)
            ? -1
            : BepinexPlugin.PendingPlayerType.Value;
        var isLossContinuation = !string.IsNullOrEmpty(BepinexPlugin.FailedCharacterId.Value);
        var availableLoadouts = RotatingWinStreakState.GetUnclearedLoadouts(targetId);
        var loadoutText = playerType < 0
            ? RotatingWinStreakState.FormatLoadoutChoices(availableLoadouts)
            : RotatingWinStreakState.GetLoadoutName(playerType);

        RotatingWinStreakState.ShowChallengeConfirmation(
            panel,
            targetId,
            playerType,
            isLossContinuation,
            $"Rotating Win Streak\n\n" +
            $"No-restart streak: {BepinexPlugin.NoRestartWins.Value}\n" +
            $"Restart-tolerant streak: {BepinexPlugin.Wins.Value}\n" +
            $"Characters cleared: {RotatingWinStreakState.CountWonCharacters(roster)}/{roster.Count}\n" +
            $"Loadouts cleared: {RotatingWinStreakState.CountWonLoadouts(roster)}/{roster.Count * 2}\n" +
            $"Next character: {targetId}\n" +
            $"Loadout to clear: {loadoutText}\n\n" +
            $"Current rules: {(string.IsNullOrEmpty(BepinexPlugin.RulesetSummary.Value) ? "Set by the first run" : BepinexPlugin.RulesetSummary.Value)}\n" +
            "Warning: Different Fate, difficulty, puzzle flags, or Jade Boxes reset both streaks and rotation progress.\n\n" +
            "Confirm to continue to the normal character and difficulty setup. Cancel to leave the rotation unchanged.");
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
                label.text = "Rotating\nWin Streak";
            }
        }

        if (RotatingWinStreakState.ConsumeContinueRotationRequest())
        {
            StartGamePanelAwakePatch.OnRotatingButtonClicked(__instance);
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
            BepinexPlugin.Log.LogError("Could not create the continue-rotation button: the results return button has no parent.");
            return;
        }

        var buttonObject = parent.Find(ButtonName)?.gameObject;
        if (buttonObject == null)
        {
            buttonObject = UnityEngine.Object.Instantiate(returnButton.gameObject, parent, false);
            buttonObject.name = ButtonName;

            _continueButton = buttonObject.GetComponent<Button>();
            if (_continueButton == null)
            {
                BepinexPlugin.Log.LogError("Could not create the continue-rotation button: the results return control has no Button component.");
                UnityEngine.Object.Destroy(buttonObject);
                return;
            }

            _continueButton.onClick.RemoveAllListeners();
            _continueButton.onClick.AddListener(() => OnContinueClicked(__instance));
            _continueButton.navigation = new Navigation { mode = Navigation.Mode.Automatic };

            foreach (var localizedText in buttonObject.GetComponentsInChildren<LocalizedText>(true))
            {
                UnityEngine.Object.Destroy(localizedText);
            }

            foreach (var tooltip in buttonObject.GetComponentsInChildren<SimpleTooltipSource>(true))
            {
                UnityEngine.Object.Destroy(tooltip);
            }

            foreach (var eventTrigger in buttonObject.GetComponentsInChildren<EventTrigger>(true))
            {
                UnityEngine.Object.Destroy(eventTrigger);
            }

            var label = buttonObject.GetComponentInChildren<TMP_Text>(true);
            if (label == null)
            {
                BepinexPlugin.Log.LogError("Could not label the continue-rotation button: no TextMeshPro label was found.");
                UnityEngine.Object.Destroy(buttonObject);
                _continueButton = null;
                return;
            }

            label.text = "Continue Rotation";
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14f;
            label.fontSizeMax = 22f;

            var colors = _continueButton.colors;
            colors.normalColor = new Color(0.20f, 0.55f, 0.28f, 1f);
            colors.highlightedColor = new Color(0.27f, 0.68f, 0.35f, 1f);
            colors.pressedColor = new Color(0.13f, 0.40f, 0.20f, 1f);
            colors.selectedColor = colors.highlightedColor;
            _continueButton.colors = colors;

            var layout = buttonObject.GetComponent<LayoutElement>() ?? buttonObject.AddComponent<LayoutElement>();
            layout.ignoreLayout = true;

            var returnRect = returnButton.GetComponent<RectTransform>();
            var continueRect = buttonObject.GetComponent<RectTransform>();
            continueRect.anchorMin = returnRect.anchorMin;
            continueRect.anchorMax = returnRect.anchorMax;
            continueRect.pivot = returnRect.pivot;
            var width = Mathf.Max(returnRect.sizeDelta.x, 220f);
            continueRect.sizeDelta = new Vector2(width, returnRect.sizeDelta.y);
            continueRect.anchoredPosition = returnRect.anchoredPosition + Vector2.left * (width + 16f);
        }
        else
        {
            _continueButton = buttonObject.GetComponent<Button>();
        }

        buttonObject.SetActive(false);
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
    // Game versions expose one of two StartGame overloads; select only the supported signatures.
    private static IEnumerable<MethodBase> TargetMethods()
    {
        return typeof(GameMaster)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method =>
                method.Name == nameof(GameMaster.StartGame) &&
                (method.GetParameters().Length == 12 || method.GetParameters().Length == 13));
    }

    private static bool Prefix(object[] __args)
    {
        // Ordinary starts are untouched. A confirmed rotating selection is recorded immediately
        // before the game starts so a crash or abandoned run can be handled on the next visit.
        if (!RotatingWinStreakState.SelectionArmed)
        {
            return true;
        }

        var playerIndex = __args.Length == 13 ? 3 : 2;
        if (__args.Length <= playerIndex + 1 ||
            __args[playerIndex] is not PlayerUnit player ||
            __args[playerIndex + 1] is not PlayerType playerType)
        {
            BepinexPlugin.Log.LogError("Could not read the selected character from GameMaster.StartGame; the rotating run will not be tracked.");
            RotatingWinStreakState.ClearSelection();
            RotatingWinStreakState.ShowError("Could not read the selected character and loadout. The rotating run was not started.");
            return false;
        }

        var typeIndex = playerType == PlayerType.TypeA ? 0 : 1;
        if (!string.Equals(player.Id, RotatingWinStreakState.SelectionTargetId, StringComparison.OrdinalIgnoreCase))
        {
            BepinexPlugin.Log.LogError(
                $"The selected character '{player.Id}' did not match the rotating target '{RotatingWinStreakState.SelectionTargetId}'.");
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
            BepinexPlugin.Log.LogError("Could not read the rotating run's ruleset from GameMaster.StartGame.");
            RotatingWinStreakState.ClearSelection();
            RotatingWinStreakState.ShowError("Could not read the run settings. The rotating run was not started.");
            return false;
        }

        RotatingWinStreakState.ApplyRunRuleset(difficulty, puzzleFlags, jadeBoxes, showRandomResult);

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
