# Patrocínios Expandidos — Mod GoFoot

Mod C# (Harmony + GoFoot Mod Loader) estruturado de forma totalmente modular para implementar os hooks recomendados em [docs/gofoot_patrocinios_analise.md](docs/gofoot_patrocinios_analise.md).

## Arquitetura Modular (pronta para o lançamento oficial)

Cada funcionalidade é um módulo isolado em `src/Features/<Modulo>/` implementando `ISponsorFeature`:

- **Desativação temporária (`patrocinios.json`)**: defina `"enabled": false` na seção do módulo. Nenhum patch Harmony daquela feature será aplicado.
- **Isolamento de falhas**: cada módulo é patcheado em um bloco `try/catch` com rollback atômico — se um update do jogo alterar a assinatura de um método, apenas a feature afetada é isolada.
- **Remoção permanente**: basta apagar a pasta `src/Features/<Modulo>/` e remover 1 linha em `src/PatrociniosMod.cs` (`Registry = new FeatureRegistry(...)`), pois os módulos não têm dependência de compilação entre si.

## Status dos Módulos (Mapa 9.2)

### Fase 1 — Implementado
1. **`CustomCatalog`**: catálogo extensível via `config/brands.json` (novas marcas + overrides/desativação de marcas vanilla), 6 marcas curadas prontas e correção de progressão estagnada (`skal`, `au`).
2. **`CustomLogos`**: carregamento de logos `.png`/`.webp`/`.jpg`/`.jpeg` de `config/logos/` e `<mod>/logos/` com cache `Texture2D` e emblema procedural de fallback para marcas sem arquivo.
3. **`PaymentFormulas`**: rebalanceamento dos Tipos 1, 2 e 3, UI transparente (`DescribePayment` alinhada com pagamento real) e correção do público visitante no Tipo 2 (`awayAttendanceFactor`).
4. **`JobChangeSponsorReset`**: libera o patrocinador da IA ao aceitar proposta de novo clube (`CoachJobMarketService.CompleteAcceptance`).

### Fase 2 — Implementado
5. **`PerformanceBonuses`**: bônus por vitória, clean sheet e vitória fora via `MatchFinanceService.Apply`.
6. **`OfferGeneration`**: quantidade configurável de ofertas, variedade garantida de tipos e adaptação automática de layout/scroll do `SponsorProposalModal`.
7. **`ContractManagement`**: botões de renovação negociada (`RenewSponsorIntent`, com correção de bug vanilla do Tipo 3) e rescisão com multa (`FinanceCategory.TerminationFees`) no `SponsorInfoModal`.

### Fase 3 — Implementado
8. **`MultiSlotSponsors`**: slots extras (**Fornecedor Esportivo**, **Manga**, **Costas**, **Calção**) persistidos em `saveData["mod_sponsor_slots"]` com receita mensal/por partida/cashback + modal dedicada acessível pelo `SponsorInfoModal`.
9. **`NamingRights`**: valores anuais dinâmicos escalados por reputação, chance e durações configuráveis em `StadiumNamingRightsService` (`StartYear`, `Respond`, `Pay`).

## Build e Testes

```powershell
dotnet build GoFootPatrocinios.csproj -c Release
dotnet test Tests\GoFootPatrocinios.Tests.csproj -c Release
```

O build faz deploy automático em `..\gofoot-mod-loader\dist\mods\patrocinios\`.
