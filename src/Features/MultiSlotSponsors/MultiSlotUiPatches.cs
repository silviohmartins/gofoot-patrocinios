using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;
using GoFootPatrocinios.Config;
using GoFootPatrocinios.Core;
using HarmonyLib;

namespace GoFootPatrocinios.Features.MultiSlotSponsors;

[HarmonyPatch(typeof(SponsorInfoModal))]
internal static class MultiSlotUiPatches
{
    private const string ExtraSlotsBarName = "ModPatrociniosExtraSlotsBar";

    private sealed class InjectedWidgets
    {
        public HBoxContainer RootBar = null!;
        public Label SummaryLabel = null!;
        public Button ManageButton = null!;
    }

    private static readonly FieldInfo? TeamIdField = AccessTools.Field(typeof(SponsorInfoModal), "_teamId");
    private static readonly Dictionary<ulong, (WeakReference<SponsorInfoModal> Modal, InjectedWidgets Widgets)> ActiveModals = new();

    [HarmonyPatch(nameof(SponsorInfoModal._Ready))]
    [HarmonyPostfix]
    private static void Ready_Postfix(SponsorInfoModal __instance)
    {
        if (!MultiSlotSponsorsFeature.IsActive || __instance == null)
        {
            return;
        }

        InjectBar(__instance);
    }

    [HarmonyPatch("RefreshDisplay")]
    [HarmonyPostfix]
    private static void RefreshDisplay_Postfix(SponsorInfoModal __instance)
    {
        if (!MultiSlotSponsorsFeature.IsActive || __instance == null)
        {
            return;
        }

        if (!ActiveModals.ContainsKey(__instance.GetInstanceId()))
        {
            InjectBar(__instance);
        }

        RefreshBar(__instance);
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

            RefreshBar(modal);
        }

        foreach (ulong id in stale)
        {
            ActiveModals.Remove(id);
        }
    }

    internal static void RemoveInjectedControls()
    {
        MultiSlotModalController.Close();

        foreach (var (_, entry) in ActiveModals)
        {
            if (entry.Widgets.RootBar != null && GodotObject.IsInstanceValid(entry.Widgets.RootBar))
            {
                entry.Widgets.RootBar.QueueFree();
            }
        }

        ActiveModals.Clear();
    }

    private static void InjectBar(SponsorInfoModal modal)
    {
        ModalShell? shell = modal.GetNodeOrNull<ModalShell>("%ModalShell");
        VBoxContainer? contentSlot = shell?.ContentSlot;
        if (shell == null || contentSlot == null)
        {
            return;
        }

        if (contentSlot.GetNodeOrNull<HBoxContainer>(ExtraSlotsBarName) != null)
        {
            return;
        }

        // Expande verticalmente preservando qualquer aumento já feito por outra feature.
        float targetHeight = Math.Max(shell.ModalSize.Y + 46f, 578f);
        shell.SetModalSize(new Vector2(Math.Max(shell.ModalSize.X, 760f), Math.Min(targetHeight, 640f)));

        var bar = new HBoxContainer
        {
            Name = ExtraSlotsBarName,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        bar.AddThemeConstantOverride("separation", 10);

        var summaryLabel = new Label
        {
            Text = "Slots extras: 0/4",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };
        summaryLabel.AddThemeFontSizeOverride("font_size", 13);
        summaryLabel.AddThemeColorOverride("font_color", new Color(0.82f, 0.88f, 0.96f));
        bar.AddChild(summaryLabel);

        var manageBtn = new Button
        {
            Text = "Gerenciar Slots Extras",
            CustomMinimumSize = new Vector2(190f, 32f),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd
        };
        SponsorUiStyle.StyleNeutralButton(manageBtn);
        manageBtn.Pressed += () =>
        {
            string teamId = ReadTeamId(modal);
            if (!string.IsNullOrEmpty(teamId))
            {
                MultiSlotModalController.Open(modal, teamId, () => RefreshBar(modal));
            }
        };
        bar.AddChild(manageBtn);

        contentSlot.AddChild(bar);

        ulong instanceId = modal.GetInstanceId();
        modal.TreeExited += () =>
        {
            ActiveModals.Remove(instanceId);
            MultiSlotModalController.Close();
        };

        ActiveModals[instanceId] = (
            new WeakReference<SponsorInfoModal>(modal),
            new InjectedWidgets
            {
                RootBar = bar,
                SummaryLabel = summaryLabel,
                ManageButton = manageBtn
            });
    }

    private static void RefreshBar(SponsorInfoModal modal)
    {
        if (!ActiveModals.TryGetValue(modal.GetInstanceId(), out var entry))
        {
            return;
        }

        string teamId = ReadTeamId(modal);
        Dictionary<string, Variant>? saveData = SaveManager.Instance?.SaveData;
        bool isHuman = saveData != null && !string.IsNullOrEmpty(teamId) && HumanCoachService.IsHumanTeam(saveData, teamId);

        entry.Widgets.RootBar.Visible = isHuman;
        if (!isHuman)
        {
            return;
        }

        int totalSlots = PatrociniosConfig.Current.MultiSlotSponsors.ExtraSlots.Count;
        var (activeCount, monthlySum) = MultiSlotStore.GetSummary(saveData, teamId);
        entry.Widgets.SummaryLabel.Text = activeCount > 0
            ? $"Slots secundários: {activeCount}/{totalSlots} ativos (+{MoneyFormatter.Format(monthlySum)}/mês)"
            : $"Slots secundários: 0/{totalSlots} ativos (Fornecedor, Manga, Costas, Calção)";
    }

    private static string ReadTeamId(SponsorInfoModal modal)
        => TeamIdField?.GetValue(modal) as string ?? string.Empty;
}
