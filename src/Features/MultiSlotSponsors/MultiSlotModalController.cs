using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GoFootPatrocinios.Config;
using GoFootPatrocinios.Core;

namespace GoFootPatrocinios.Features.MultiSlotSponsors;

/// <summary>
/// Modal dedicada para gerenciar slots secundários de patrocínio (Fornecedor, Manga, Costas, Calção).
/// </summary>
internal static class MultiSlotModalController
{
    private static Control? _overlay;
    private static VBoxContainer? _slotsList;
    private static Label? _summaryLabel;
    private static string _currentTeamId = string.Empty;
    private static Action? _onChanged;

    public static bool IsOpen => _overlay != null && GodotObject.IsInstanceValid(_overlay);

    public static void Open(Node hostParent, string teamId, Action? onChanged)
    {
        Close();

        _currentTeamId = teamId;
        _onChanged = onChanged;

        var overlay = new Control
        {
            Name = "ModPatrociniosMultiSlotOverlay",
            MouseFilter = Control.MouseFilterEnum.Stop,
            ZIndex = 200
        };
        overlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        var backdrop = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.65f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        overlay.AddChild(backdrop);

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        overlay.AddChild(center);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(780f, 560f)
        };
        panel.AddThemeStyleboxOverride(
            "panel",
            SponsorUiStyle.MakeBox(new Color(0.09f, 0.11f, 0.15f, 0.98f), new Color(0.24f, 0.30f, 0.38f), radius: 10, padX: 18f, padY: 16f, borderWidth: 1));
        center.AddChild(panel);

        var mainVBox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        mainVBox.AddThemeConstantOverride("separation", 12);
        panel.AddChild(mainVBox);

        // Cabeçalho
        var header = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        mainVBox.AddChild(header);

        var titleVBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        titleVBox.AddThemeConstantOverride("separation", 2);
        header.AddChild(titleVBox);

        var titleLabel = new Label { Text = "Patrocinadores Secundários (Slots Extras)" };
        titleLabel.AddThemeFontSizeOverride("font_size", 20);
        titleLabel.AddThemeColorOverride("font_color", Colors.White);
        titleVBox.AddChild(titleLabel);

        _summaryLabel = new Label { Text = string.Empty };
        _summaryLabel.AddThemeFontSizeOverride("font_size", 13);
        _summaryLabel.AddThemeColorOverride("font_color", new Color(0.72f, 0.78f, 0.86f));
        titleVBox.AddChild(_summaryLabel);

        var closeBtn = new Button
        {
            Text = "Fechar",
            CustomMinimumSize = new Vector2(92f, 32f),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        SponsorUiStyle.StyleNeutralButton(closeBtn);
        closeBtn.Pressed += Close;
        header.AddChild(closeBtn);

        // Lista com scroll
        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        mainVBox.AddChild(scroll);

        _slotsList = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _slotsList.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(_slotsList);

        hostParent.AddChild(overlay);
        overlay.MoveToFront();
        _overlay = overlay;

        RebuildSlots();
    }

    public static void Close()
    {
        if (_overlay != null && GodotObject.IsInstanceValid(_overlay))
        {
            _overlay.QueueFree();
        }

        _overlay = null;
        _slotsList = null;
        _summaryLabel = null;
        _onChanged = null;
    }

    private static void RebuildSlots()
    {
        if (_slotsList == null || !GodotObject.IsInstanceValid(_slotsList))
        {
            return;
        }

        foreach (Node child in _slotsList.GetChildren())
        {
            child.QueueFree();
        }

        Dictionary<string, Variant>? saveData = SaveManager.Instance?.SaveData;
        if (saveData == null || string.IsNullOrEmpty(_currentTeamId))
        {
            return;
        }

        Dictionary<string, Variant>? teamCopy = TeamService.GetTeamCopy(saveData, _currentTeamId);
        int reputation = ClubEconomy.RoundedReputation(teamCopy);
        MultiSlotSponsorsConfig cfg = PatrociniosConfig.Current.MultiSlotSponsors;

        var (activeCount, combinedMonthly) = MultiSlotStore.GetSummary(saveData, _currentTeamId);
        if (_summaryLabel != null && GodotObject.IsInstanceValid(_summaryLabel))
        {
            _summaryLabel.Text =
                $"Slots ativos: {activeCount}/{cfg.ExtraSlots.Count} · " +
                $"Mensalidade somada: {MoneyFormatter.Format(combinedMonthly)}/mês · " +
                $"Reputação econômica: {reputation}";
        }

        List<Dictionary<string, Variant>> allSponsors = DatabaseService.Instance?.GetAllSponsors()
            ?? new List<Dictionary<string, Variant>>();
        var sponsorById = new Dictionary<string, Dictionary<string, Variant>>(StringComparer.Ordinal);
        var candidates = new List<SlotBrandCandidate>(allSponsors.Count);

        foreach (Dictionary<string, Variant> s in allSponsors)
        {
            string id = MultiSlotStore.ReadString(s, "id");
            if (string.IsNullOrEmpty(id) || !sponsorById.TryAdd(id, s))
            {
                continue;
            }

            candidates.Add(new SlotBrandCandidate(
                Id: id,
                Name: MultiSlotStore.ReadString(s, "name", id),
                Type: Math.Clamp(MultiSlotStore.ReadInt(s, "type", 1), 1, 3),
                MinReputation: MultiSlotStore.ReadInt(s, "min_reputation", 0),
                MaxReputation: MultiSlotStore.ReadInt(s, "max_reputation", 100)));
        }

        foreach (SponsorSlotConfig slotCfg in cfg.ExtraSlots)
        {
            _slotsList.AddChild(BuildSlotCard(saveData, slotCfg, reputation, candidates, sponsorById, cfg));
        }
    }

    private static Control BuildSlotCard(
        Dictionary<string, Variant> saveData,
        SponsorSlotConfig slotCfg,
        int reputation,
        List<SlotBrandCandidate> allCandidates,
        Dictionary<string, Dictionary<string, Variant>> sponsorById,
        MultiSlotSponsorsConfig cfg)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride(
            "panel",
            SponsorUiStyle.MakeBox(new Color(0.13f, 0.16f, 0.21f), new Color(0.24f, 0.29f, 0.37f), radius: 8, padX: 14f, padY: 12f, borderWidth: 1));

        var vbox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        vbox.AddThemeConstantOverride("separation", 8);
        card.AddChild(vbox);

        // Linha de título do slot
        var topRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        vbox.AddChild(topRow);

        var slotTitle = new Label
        {
            Text = $"{slotCfg.DisplayName}  ({(int)Math.Round(slotCfg.RevenueShare * 100)}% do Master)",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        slotTitle.AddThemeFontSizeOverride("font_size", 15);
        slotTitle.AddThemeColorOverride("font_color", Colors.White);
        topRow.AddChild(slotTitle);

        if (!MultiSlotCalculator.IsSlotUnlocked(slotCfg, reputation))
        {
            var lockLabel = new Label
            {
                Text = $"Bloqueado — requer reputação {slotCfg.MinReputation} (atual: {reputation})"
            };
            lockLabel.AddThemeFontSizeOverride("font_size", 13);
            lockLabel.AddThemeColorOverride("font_color", new Color(0.92f, 0.65f, 0.28f));
            vbox.AddChild(lockLabel);
            return card;
        }

        Godot.Collections.Dictionary<string, Variant>? existing = MultiSlotStore.GetSlotContract(saveData, _currentTeamId, slotCfg.Id);
        int monthsRemaining = existing != null ? MultiSlotStore.GetMonthsRemaining(saveData, existing) : 0;

        if (existing != null && monthsRemaining > 0)
        {
            string spId = MultiSlotStore.ReadString(existing, "sponsor_id");
            string spName = MultiSlotStore.ReadString(existing, "sponsor_name", spId);
            int type = MultiSlotStore.ReadInt(existing, "type", 1);
            long value = MultiSlotStore.ReadLong(existing, "value", 0L);
            int level = Math.Clamp(MultiSlotStore.ReadInt(existing, "level", 1), 1, 3);
            double share = MultiSlotStore.ReadDouble(existing, "revenue_share", slotCfg.RevenueShare);
            long seasonEarned = MultiSlotStore.ReadLong(existing, "season_earned", 0L);

            long slotMonthly = MultiSlotCalculator.ScaleAmount(
                SponsorService.CalculateMonthlyRetainer(type, value, reputation),
                share);

            var activeRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            activeRow.AddThemeConstantOverride("separation", 12);
            vbox.AddChild(activeRow);

            Texture2D? icon = TeamShirtService.LoadSponsorIcon(spId);
            if (icon != null)
            {
                activeRow.AddChild(new TextureRect
                {
                    Texture = icon,
                    CustomMinimumSize = new Vector2(72f, 34f),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
                });
            }

            string stars = new string('★', level);
            var infoLabel = new Label
            {
                Text = $"{spName} ({stars}) · {MoneyFormatter.Format(slotMonthly)}/mês · " +
                       $"{monthsRemaining} mês(es) restante(s) · Temporada: {MoneyFormatter.Format(seasonEarned)}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            infoLabel.AddThemeFontSizeOverride("font_size", 13);
            infoLabel.AddThemeColorOverride("font_color", new Color(0.84f, 0.90f, 0.96f));
            activeRow.AddChild(infoLabel);

            var endBtn = new Button
            {
                Text = "Encerrar",
                CustomMinimumSize = new Vector2(96f, 30f),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
            };
            SponsorUiStyle.StyleDangerButton(endBtn);
            endBtn.Pressed += () =>
            {
                MultiSlotStore.RemoveSlotContract(saveData, _currentTeamId, slotCfg.Id);
                ToastManager.ShowSuccess($"Slot '{slotCfg.DisplayName}' liberado.");
                RebuildSlots();
                _onChanged?.Invoke();
            };
            activeRow.AddChild(endBtn);

            return card;
        }

        // Slot disponível (vazio ou expirado)
        HashSet<string> usedIds = MultiSlotStore.GetActiveUsedBrandIds(saveData, _currentTeamId, excludeSlotId: slotCfg.Id);
        List<SlotBrandCandidate> eligible = MultiSlotCalculator.FilterEligibleBrands(
            allCandidates,
            reputation,
            usedIds,
            cfg.AllowSameBrandInMultipleSlots);

        if (eligible.Count == 0)
        {
            var noneLabel = new Label { Text = "Nenhuma marca disponível para este slot no momento." };
            noneLabel.AddThemeFontSizeOverride("font_size", 13);
            noneLabel.AddThemeColorOverride("font_color", new Color(0.75f, 0.78f, 0.84f));
            vbox.AddChild(noneLabel);
            return card;
        }

        string previousId = existing != null ? MultiSlotStore.ReadString(existing, "sponsor_id") : string.Empty;
        int previousLevel = existing != null ? MultiSlotStore.ReadInt(existing, "level", 1) : 0;

        var pickRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        pickRow.AddThemeConstantOverride("separation", 10);
        vbox.AddChild(pickRow);

        var dropdown = new OptionButton
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 32f)
        };

        var orderedIds = new List<string>(eligible.Count);
        foreach (SlotBrandCandidate cand in eligible)
        {
            if (!sponsorById.TryGetValue(cand.Id, out Dictionary<string, Variant>? def))
            {
                continue;
            }

            int offeredLvl = MultiSlotCalculator.ComputeNextLevel(previousId, previousLevel, cand.Id);
            long val = MultiSlotStore.ResolveSponsorValue(def, offeredLvl);
            long monthly = MultiSlotCalculator.ScaleAmount(
                SponsorService.CalculateMonthlyRetainer(cand.Type, val, reputation),
                slotCfg.RevenueShare);

            string typeTag = cand.Type switch
            {
                2 => "Torcedor",
                3 => $"Cashback {val}%",
                _ => "Fixo/jogo"
            };
            string renewTag = string.Equals(previousId, cand.Id, StringComparison.Ordinal)
                ? $" [Renovar ★{offeredLvl}]"
                : string.Empty;

            dropdown.AddItem($"{cand.Name}{renewTag} — {MoneyFormatter.Format(monthly)}/mês ({typeTag})");
            orderedIds.Add(cand.Id);
        }

        pickRow.AddChild(dropdown);

        var signBtn = new Button
        {
            Text = "Assinar (12m)",
            CustomMinimumSize = new Vector2(128f, 32f)
        };
        SponsorUiStyle.StylePrimaryButton(signBtn);
        signBtn.Pressed += () =>
        {
            int selectedIdx = dropdown.Selected;
            if (selectedIdx < 0 || selectedIdx >= orderedIds.Count)
            {
                return;
            }

            string chosenId = orderedIds[selectedIdx];
            if (!sponsorById.TryGetValue(chosenId, out Dictionary<string, Variant>? chosenDef))
            {
                return;
            }

            if (MultiSlotStore.SignSlotContract(saveData, _currentTeamId, slotCfg, chosenDef))
            {
                string brandName = MultiSlotStore.ReadString(chosenDef, "name", chosenId);
                ToastManager.ShowSuccess($"{slotCfg.DisplayName}: contrato assinado com {brandName}.");
                RebuildSlots();
                _onChanged?.Invoke();
            }
        };
        pickRow.AddChild(signBtn);

        return card;
    }
}
