using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LBoL.Core;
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

namespace RotatingWinStreak;

internal static class RotatingWinStreakState
{
    internal static bool SelectionArmed { get; private set; }
    internal static string SelectionTargetId { get; private set; }
    internal static bool IsRunActive => BepinexPlugin.ActiveRun.Value;

    internal static void InitializeRoster()
    {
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
        return BepinexPlugin.CharacterIds.Value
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
            error = "The character roster is empty. Add character IDs in the mod configuration.";
            return false;
        }

        error = null;
        return true;
    }

    internal static int CountWonCharacters(List<string> roster)
    {
        var wonIds = new HashSet<string>(
            BepinexPlugin.WonCharacterIds.Value.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries),
            StringComparer.OrdinalIgnoreCase);
        return roster.Count(wonIds.Contains);
    }

    internal static string GetHudText()
    {
        var roster = ParseCharacterIds();
        var activeId = BepinexPlugin.ActiveCharacterId.Value;
        var activeIndex = BepinexPlugin.ActiveRosterIndex.Value;
        var nextId = roster.Count == 0
            ? "Not configured"
            : activeIndex >= 0 && activeIndex < roster.Count
                ? roster[(activeIndex + 1) % roster.Count]
                : roster[0];

        return $"<b>Rotating Win Streak</b>\n" +
               $"Wins: {BepinexPlugin.Wins.Value}\n" +
               $"Characters won: {CountWonCharacters(roster)}/{roster.Count}\n" +
               $"Playing: {activeId}\n" +
               $"Next on win: {nextId}";
    }

    internal static int FindRosterIndex(List<string> roster, string id)
    {
        return roster.FindIndex(item => string.Equals(item, id, StringComparison.OrdinalIgnoreCase));
    }

    internal static void BeginRun(string characterId, int playerType)
    {
        EnsureRosterSignature();

        var roster = ParseCharacterIds();
        BepinexPlugin.ActiveRun.Value = true;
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
        ShowReimuOption();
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
            });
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

    internal static void RecordResult(GameResultData result)
    {
        if (!IsRunActive)
        {
            return;
        }

        if (!string.Equals(result.PlayerId, BepinexPlugin.ActiveCharacterId.Value, StringComparison.OrdinalIgnoreCase))
        {
            BepinexPlugin.Log.LogWarning(
                $"The rotating run ended with player '{result.PlayerId}', but the tracked character was '{BepinexPlugin.ActiveCharacterId.Value}'.");
        }

        if (result.Type == GameResultType.Failure)
        {
            RecordLoss();
        }
        else
        {
            RecordWin();
        }
    }

    internal static void RecordAbandonedRun()
    {
        if (IsRunActive)
        {
            BepinexPlugin.Log.LogInfo("Treating an unfinished rotating run as a loss.");
            RecordLoss();
        }
    }

    private static void RecordWin()
    {
        var roster = ParseCharacterIds();
        var activeId = BepinexPlugin.ActiveCharacterId.Value;
        var activeIndex = FindRosterIndex(roster, activeId);

        BepinexPlugin.Wins.Value++;
        if (activeIndex >= 0)
        {
            var wonIds = new HashSet<string>(
                BepinexPlugin.WonCharacterIds.Value.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries),
                StringComparer.OrdinalIgnoreCase);
            wonIds.Add(roster[activeIndex]);
            BepinexPlugin.WonCharacterIds.Value = string.Join(";", wonIds);
            BepinexPlugin.NextIndex.Value = (activeIndex + 1) % roster.Count;
        }
        else
        {
            BepinexPlugin.NextIndex.Value = 0;
        }

        ClearActiveRun();
        ClearFailureChoice();
        BepinexPlugin.SaveProgress();
    }

    private static void RecordLoss()
    {
        var failedId = BepinexPlugin.ActiveCharacterId.Value;
        var failedType = BepinexPlugin.ActivePlayerType.Value;
        var failedIndex = BepinexPlugin.ActiveRosterIndex.Value;

        BepinexPlugin.Wins.Value = 0;
        BepinexPlugin.NextIndex.Value = 0;
        BepinexPlugin.WonCharacterIds.Value = "";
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
        BepinexPlugin.PendingLossChoice.Value = false;
        BepinexPlugin.PendingCharacterId.Value = characterId;
        BepinexPlugin.PendingPlayerType.Value = playerType;
        BepinexPlugin.SaveProgress();
    }

    internal static void DeferLossChoice()
    {
        BepinexPlugin.PendingLossChoice.Value = true;
        BepinexPlugin.PendingCharacterId.Value = "";
        BepinexPlugin.PendingPlayerType.Value = -1;
        BepinexPlugin.SaveProgress();
    }

    internal static void ClearActiveRun()
    {
        BepinexPlugin.ActiveRun.Value = false;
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
        BepinexPlugin.Wins.Value = 0;
        BepinexPlugin.NextIndex.Value = 0;
        BepinexPlugin.WonCharacterIds.Value = "";
        ClearActiveRun();
        ClearFailureChoice();
        BepinexPlugin.PendingLossChoice.Value = false;
    }

    private static IEnumerator ShowLossChoiceNextFrame()
    {
        yield return null;
        ShowReimuOption();
    }

    private static void ShowReimuOption()
    {
        ShowDialog(
            "Your rotating win streak ended. Wins have been reset.\n\n" +
            "Confirm: Restart with Reimu, Type A.\n" +
            "Cancel: Choose between retrying the failed character or taking the next character.",
            () => SetPendingTarget("Reimu", 0),
            () => BepinexPlugin.Instance.StartCoroutine(ShowRetryOptionNextFrame()));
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
            () => BepinexPlugin.Instance.StartCoroutine(ShowNextCharacterOptionNextFrame()));
    }

    private static IEnumerator ShowNextCharacterOptionNextFrame()
    {
        yield return null;
        var roster = ParseCharacterIds();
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
            DeferLossChoice);
    }

    private static void ShowDialog(string text, Action onConfirm = null, Action onCancel = null)
    {
        UiManager.GetDialog<MessageDialog>().Show(new MessageContent
        {
            Icon = MessageIcon.Warning,
            Buttons = DialogButtons.ConfirmCancel,
            Text = text,
            OnConfirm = onConfirm,
            OnCancel = onCancel
        });
    }

    private static void BeginChallengeSelection(
        StartGamePanel panel,
        string targetId,
        int playerType,
        bool isLossContinuation)
    {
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

    private static void OnRotatingButtonClicked(StartGamePanel panel)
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
        var wonCount = RotatingWinStreakState.CountWonCharacters(roster);
        var typeText = playerType < 0 ? "Choose Type A or B" : $"Type {(playerType == 0 ? "A" : "B")}";

        RotatingWinStreakState.ShowChallengeConfirmation(
            panel,
            targetId,
            playerType,
            isLossContinuation,
            $"Rotating Win Streak\n\n" +
            $"Wins: {BepinexPlugin.Wins.Value}\n" +
            $"Characters won: {wonCount}/{roster.Count}\n" +
            $"Next character: {targetId} ({typeText})\n\n" +
            "Confirm to continue to the normal character and difficulty setup. Cancel to leave the rotation unchanged.");
    }
}

[HarmonyPatch(typeof(StartGamePanel), "OnShowing")]
internal static class StartGamePanelShowingPatch
{
    private static void Postfix(StartGamePanel __instance)
    {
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
    }
}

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

[HarmonyPatch(typeof(GameResultPanel), "OnShowing")]
internal static class GameResultPanelShowingPatch
{
    private static void Postfix(GameResultData payload)
    {
        RotatingWinStreakState.RecordResult(payload);
    }
}

[HarmonyPatch]
internal static class GameMasterStartGamePatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        return typeof(GameMaster)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method =>
                method.Name == nameof(GameMaster.StartGame) &&
                (method.GetParameters().Length == 12 || method.GetParameters().Length == 13));
    }

    private static void Prefix(object[] __args)
    {
        if (!RotatingWinStreakState.SelectionArmed)
        {
            return;
        }

        var playerIndex = __args.Length == 13 ? 3 : 2;
        if (__args.Length <= playerIndex + 1 ||
            __args[playerIndex] is not PlayerUnit player ||
            __args[playerIndex + 1] is not PlayerType playerType)
        {
            BepinexPlugin.Log.LogError("Could not read the selected character from GameMaster.StartGame; the rotating run will not be tracked.");
            return;
        }

        var typeIndex = playerType == PlayerType.TypeA ? 0 : 1;
        if (!string.Equals(player.Id, RotatingWinStreakState.SelectionTargetId, StringComparison.OrdinalIgnoreCase))
        {
            BepinexPlugin.Log.LogError(
                $"The selected character '{player.Id}' did not match the rotating target '{RotatingWinStreakState.SelectionTargetId}'.");
            RotatingWinStreakState.ClearSelection();
            return;
        }

        RotatingWinStreakState.BeginTrackedRun(player.Id, typeIndex);
    }
}
