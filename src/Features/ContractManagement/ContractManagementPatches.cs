using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;
using GoFootPatrocinios.Config;
using GoFootPatrocinios.Core;
using HarmonyLib;

namespace GoFootPatrocinios.Features.ContractManagement;

[HarmonyPatch(typeof(SponsorService), nameof(SponsorService.SuggestRenewalValue))]
internal static class SuggestRenewalValueSafetyPatch
{
    [HarmonyPrefix]
    private static bool SuggestRenewalValue_Prefix(
        Dictionary<string, Variant> saveData,
        string teamId,
        ref long __result)
    {
        if (!ContractManagementFeature.IsActive || saveData == null || string.IsNullOrEmpty(teamId))
        {
            return true;
        }

        Godot.Collections.Dictionary<string, Variant>? contract = SponsorService.GetTeamSponsorContract(saveData, teamId);
        if (contract == null)
        {
            return true;
        }

        int type = contract.TryGetValue("type", out Variant typeVal) ? typeVal.AsInt32() : 1;
        long currentValue = contract.TryGetValue("value", out Variant valVal) ? valVal.AsInt64() : 0L;
        int monthsRemaining = SponsorService.GetContractMonthsRemaining(saveData, teamId);
        int reputation = ClubEconomy.RoundedReputation(TeamService.GetTeamCopy(saveData, teamId));

        __result = ContractActionCalculator.SuggestSafeRenewalValue(type, currentValue, monthsRemaining, reputation);
        return false;
    }
}

[HarmonyPatch(typeof(SponsorInfoModal))]
internal static class SponsorInfoModalContractPatches
{
    private const string ActionBarName = "ModPatrociniosContractActions";
    private const string ConfirmDialogScenePath = "res://scenes/game/confirm_dialog_modal.tscn";

    private sealed class InjectedControls
    {
        public HBoxContainer RootBar = null!;
        public Button? RenewButton;
        public Button? TerminateButton;
    }

    private static readonly FieldInfo? TeamIdField = AccessTools.Field(typeof(SponsorInfoModal), "_teamId");
    private static readonly MethodInfo? RefreshDisplayMethod = AccessTools.Method(typeof(SponsorInfoModal), "RefreshDisplay");

    private static readonly Dictionary<ulong, (WeakReference<SponsorInfoModal> Modal, InjectedControls Controls)> ActiveModals = new();

    [HarmonyPatch(nameof(SponsorInfoModal._Ready))]
    [HarmonyPostfix]
    private static void Ready_Postfix(SponsorInfoModal __instance)
    {
        if (!ContractManagementFeature.IsActive || __instance == null)
        {
            return;
        }

        InjectActionBar(__instance);
    }

    [HarmonyPatch("RefreshDisplay")]
    [HarmonyPostfix]
    private static void RefreshDisplay_Postfix(SponsorInfoModal __instance)
    {
        if (!ContractManagementFeature.IsActive || __instance == null)
        {
            return;
        }

        if (!ActiveModals.ContainsKey(__instance.GetInstanceId()))
        {
            InjectActionBar(__instance);
        }

        UpdateButtonStates(__instance);
    }

    internal static void RefreshOpenModals()
    {
        var stale = new List<ulong>();
        foreach (var (id, entry) in ActiveModals)
        {
            if (!entry.Modal.TryGetTarget(out SponsorInfoModal? modal) || !GodotObject.IsInstanceValid(modal))
            {
                stale.Add(id);
                continue;
            }

            UpdateButtonStates(modal);
        }

        foreach (ulong id in stale)
        {
            ActiveModals.Remove(id);
        }
    }

    internal static void RemoveInjectedControls()
    {
        foreach (var (_, entry) in ActiveModals)
        {
            if (entry.Controls.RootBar != null && GodotObject.IsInstanceValid(entry.Controls.RootBar))
            {
                entry.Controls.RootBar.QueueFree();
            }

            if (entry.Modal.TryGetTarget(out SponsorInfoModal? modal) && GodotObject.IsInstanceValid(modal))
            {
                ModalShell? shell = modal.GetNodeOrNull<ModalShell>("%ModalShell");
                shell?.SetModalSize(new Vector2(760f, 520f));
            }
        }

        ActiveModals.Clear();
    }

    private static void InjectActionBar(SponsorInfoModal modal)
    {
        ContractManagementConfig cfg = PatrociniosConfig.Current.ContractManagement;
        if (!cfg.EnableEarlyRenewal && !cfg.EnableTermination)
        {
            return;
        }

        ModalShell? shell = modal.GetNodeOrNull<ModalShell>("%ModalShell");
        VBoxContainer? contentSlot = shell?.ContentSlot;
        if (shell == null || contentSlot == null)
        {
            return;
        }

        if (contentSlot.GetNodeOrNull<HBoxContainer>(ActionBarName) != null)
        {
            return;
        }

        float targetHeight = Math.Max(shell.ModalSize.Y + 48f, 578f);
        shell.SetModalSize(new Vector2(Math.Max(shell.ModalSize.X, 760f), Math.Min(targetHeight, 640f)));

        var bar = new HBoxContainer
        {
            Name = ActionBarName,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.End
        };
        bar.AddThemeConstantOverride("separation", 10);

        Button? renewBtn = null;
        if (cfg.EnableEarlyRenewal)
        {
            renewBtn = new Button
            {
                Text = "Negociar Renovação",
                CustomMinimumSize = new Vector2(190f, 34f),
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd
            };
            SponsorUiStyle.StylePrimaryButton(renewBtn);
            renewBtn.Pressed += () => OnRenewPressed(modal);
            bar.AddChild(renewBtn);
        }

        Button? terminateBtn = null;
        if (cfg.EnableTermination)
        {
            terminateBtn = new Button
            {
                Text = "Rescindir Contrato",
                CustomMinimumSize = new Vector2(175f, 34f),
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd
            };
            SponsorUiStyle.StyleDangerButton(terminateBtn);
            terminateBtn.Pressed += () => OnTerminatePressed(modal);
            bar.AddChild(terminateBtn);
        }

        contentSlot.AddChild(bar);

        ulong instanceId = modal.GetInstanceId();
        modal.TreeExited += () => ActiveModals.Remove(instanceId);

        ActiveModals[instanceId] = (
            new WeakReference<SponsorInfoModal>(modal),
            new InjectedControls
            {
                RootBar = bar,
                RenewButton = renewBtn,
                TerminateButton = terminateBtn
            });
    }

    private static void UpdateButtonStates(SponsorInfoModal modal)
    {
        if (!ActiveModals.TryGetValue(modal.GetInstanceId(), out var entry))
        {
            return;
        }

        string teamId = ReadTeamId(modal);
        Dictionary<string, Variant>? saveData = SaveManager.Instance?.SaveData;
        bool isHumanTeam = saveData != null && !string.IsNullOrEmpty(teamId) && HumanCoachService.IsHumanTeam(saveData, teamId);
        Godot.Collections.Dictionary<string, Variant>? contract = isHumanTeam
            ? SponsorService.GetTeamSponsorContract(saveData!, teamId)
            : null;

        entry.Controls.RootBar.Visible = isHumanTeam && contract != null;
        if (!entry.Controls.RootBar.Visible)
        {
            return;
        }

        if (entry.Controls.RenewButton != null)
        {
            bool rejectedThisMonth = SponsorService.WasRenewalRejectedThisMonth(saveData!, teamId);
            int type = contract!.TryGetValue("type", out Variant typeVal) ? typeVal.AsInt32() : 1;
            long currentVal = contract.TryGetValue("value", out Variant valVal) ? valVal.AsInt64() : 0L;
            long suggestedVal = SponsorService.SuggestRenewalValue(saveData!, teamId);
            bool atCap = type == 3 && suggestedVal <= currentVal;

            entry.Controls.RenewButton.Disabled = rejectedThisMonth || atCap;
            entry.Controls.RenewButton.Text = rejectedThisMonth
                ? "Renovação negada este mês"
                : atCap
                    ? "Cashback no limite máximo"
                    : "Negociar Renovação";
        }
    }

    private static void OnRenewPressed(SponsorInfoModal modal)
    {
        string teamId = ReadTeamId(modal);
        Dictionary<string, Variant>? saveData = SaveManager.Instance?.SaveData;
        if (saveData == null || string.IsNullOrEmpty(teamId))
        {
            return;
        }

        Godot.Collections.Dictionary<string, Variant>? contract = SponsorService.GetTeamSponsorContract(saveData, teamId);
        if (contract == null)
        {
            return;
        }

        int type = contract.TryGetValue("type", out Variant typeVal) ? typeVal.AsInt32() : 1;
        long currentValue = contract.TryGetValue("value", out Variant valVal) ? valVal.AsInt64() : 0L;
        long suggestedValue = SponsorService.SuggestRenewalValue(saveData, teamId);
        int monthsRemaining = SponsorService.GetContractMonthsRemaining(saveData, teamId);
        int reputation = ClubEconomy.RoundedReputation(TeamService.GetTeamCopy(saveData, teamId));

        string newPaymentDesc = SponsorService.DescribePayment(type, suggestedValue, reputation);
        double chance = ContractActionCalculator.EstimateRenewalChance(currentValue, suggestedValue, monthsRemaining);
        int chancePct = (int)Math.Round(chance * 100.0);

        string message =
            $"Propor renovação de 12 meses com reajuste?\n\n" +
            $"Nova condição: {newPaymentDesc}\n" +
            $"Chance estimada de aceite: ~{chancePct}%\n\n" +
            "Caso seja recusada, será possível tentar novamente no próximo mês.";

        ShowConfirmDialog(
            modal,
            message,
            title: "Negociar Renovação",
            yesText: "Enviar Proposta",
            noText: "Cancelar",
            isDangerous: false,
            onConfirm: () => ExecuteRenewalAsync(modal));
    }

    private static async void ExecuteRenewalAsync(SponsorInfoModal modal)
    {
        try
        {
            IntentResult result = await GameIntents.SubmitAsync(new RenewSponsorIntent());
            if (result.Ok)
            {
                ToastManager.ShowSuccess(result.Message);
            }
            else
            {
                ToastManager.ShowDanger(result.Message);
            }

            if (GodotObject.IsInstanceValid(modal))
            {
                RefreshDisplayMethod?.Invoke(modal, null);
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error($"[ContractManagement] Erro ao executar RenewSponsorIntent: {ex.Message}", ex);
            ToastManager.ShowDanger("Erro ao processar a renovação do patrocínio.");
        }
    }

    private static void OnTerminatePressed(SponsorInfoModal modal)
    {
        string teamId = ReadTeamId(modal);
        Dictionary<string, Variant>? saveData = SaveManager.Instance?.SaveData;
        if (saveData == null || string.IsNullOrEmpty(teamId))
        {
            return;
        }

        Godot.Collections.Dictionary<string, Variant>? contract = SponsorService.GetTeamSponsorContract(saveData, teamId);
        if (contract == null)
        {
            return;
        }

        int type = contract.TryGetValue("type", out Variant typeVal) ? typeVal.AsInt32() : 1;
        long value = contract.TryGetValue("value", out Variant valVal) ? valVal.AsInt64() : 0L;
        int monthsRemaining = SponsorService.GetContractMonthsRemaining(saveData, teamId);
        int reputation = ClubEconomy.RoundedReputation(TeamService.GetTeamCopy(saveData, teamId));
        long monthlyRetainer = SponsorService.CalculateMonthlyRetainer(type, value, reputation);

        long fee = ContractActionCalculator.CalculateTerminationFee(
            monthlyRetainer,
            monthsRemaining,
            PatrociniosConfig.Current.ContractManagement);

        string feeText = fee > 0 ? MoneyFormatter.Format(fee) : "Isento (contrato vencido)";
        string message =
            $"Deseja rescindir o contrato de patrocínio atual?\n\n" +
            $"Multa rescisória: {feeText}\n" +
            "Ao trocar de marca, o nível de fidelidade (estrelas) será reiniciado e novas propostas serão abertas imediatamente.";

        ShowConfirmDialog(
            modal,
            message,
            title: "Rescindir Patrocínio",
            yesText: "Rescindir",
            noText: "Cancelar",
            isDangerous: true,
            onConfirm: () => ExecuteTermination(modal, teamId, fee));
    }

    private static void ExecuteTermination(SponsorInfoModal modal, string teamId, long fee)
    {
        Dictionary<string, Variant>? saveData = SaveManager.Instance?.SaveData;
        if (saveData == null)
        {
            return;
        }

        if (fee > 0)
        {
            if (!FinanceService.Debit(teamId, fee, FinanceCategory.TerminationFees, LocText.Of("Multa rescisória de patrocínio")))
            {
                ToastManager.ShowDanger("Saldo insuficiente para pagar a multa rescisória.");
                return;
            }
        }

        if (saveData.TryGetValue("team_sponsors", out Variant arrVal) && arrVal.VariantType == Variant.Type.Array)
        {
            Godot.Collections.Array arr = arrVal.AsGodotArray();
            for (int i = arr.Count - 1; i >= 0; i--)
            {
                Godot.Collections.Dictionary<string, Variant> entry = arr[i].AsGodotDictionary<string, Variant>();
                if (entry.TryGetValue("team_id", out Variant entryTeamVal) && entryTeamVal.AsString() == teamId)
                {
                    arr.RemoveAt(i);
                }
            }
        }

        SponsorService.InvalidateIndex(saveData);
        TeamShirtService.InvalidateCaches();

        ToastManager.ShowSuccess(
            fee > 0
                ? $"Contrato rescindido (multa: {MoneyFormatter.Format(fee)})."
                : "Contrato de patrocínio encerrado.");

        Dashboard? dashboard = FindDashboard(modal);
        if (GodotObject.IsInstanceValid(modal))
        {
            modal.QueueFree();
        }

        dashboard?.CallDeferred(Dashboard.MethodName.ShowSponsorProposalIfNeeded);
    }

    private static void ShowConfirmDialog(
        SponsorInfoModal parentModal,
        string message,
        string title,
        string yesText,
        string noText,
        bool isDangerous,
        Action onConfirm)
    {
        PackedScene? scene = GD.Load<PackedScene>(ConfirmDialogScenePath);
        if (scene == null)
        {
            ModLogger.Warn($"[ContractManagement] Cena '{ConfirmDialogScenePath}' não encontrada.");
            return;
        }

        ConfirmDialogModal dialog = scene.Instantiate<ConfirmDialogModal>(PackedScene.GenEditState.Disabled);
        parentModal.AddChild(dialog, forceReadableName: false, Node.InternalMode.Disabled);
        dialog.Initialize(
            message,
            showIcon: true,
            iconName: isDangerous ? "alert-circle-outline" : "handshake",
            title: title,
            yesText: yesText,
            noText: noText,
            isDangerous: isDangerous);
        dialog.Confirmed += () => onConfirm();
        dialog.MoveToFront();
    }

    private static Dashboard? FindDashboard(Node node)
    {
        Node? currentScene = node.GetTree()?.CurrentScene;
        if (currentScene is Dashboard current)
        {
            return current;
        }

        Node? cursor = node.GetParent();
        while (cursor != null)
        {
            if (cursor is Dashboard dash)
            {
                return dash;
            }
            cursor = cursor.GetParent();
        }

        // No GoFoot 0.5.1, SponsorInfoModal é montado em GameCanvas/Screens/Front,
        // enquanto Dashboard reside em GameCanvas/ContentContainer.
        if (currentScene != null)
        {
            Node? contentContainer = currentScene.GetNodeOrNull("ContentContainer");
            if (contentContainer != null)
            {
                Dashboard? inContent = FindDescendantDashboard(contentContainer);
                if (inContent != null)
                {
                    return inContent;
                }
            }

            return FindDescendantDashboard(currentScene);
        }

        return null;
    }

    private static Dashboard? FindDescendantDashboard(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            if (child is Dashboard dash)
            {
                return dash;
            }

            Dashboard? nested = FindDescendantDashboard(child);
            if (nested != null)
            {
                return nested;
            }
        }

        return null;
    }

    private static string ReadTeamId(SponsorInfoModal modal)
        => TeamIdField?.GetValue(modal) as string ?? string.Empty;
}
