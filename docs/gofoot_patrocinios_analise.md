# Análise Técnica: Funcionalidade "Patrocínios" — GoFoot

Análise baseada na engenharia reversa de `BrasfootRevival.dll` e dos recursos embutidos no PCK v4 de `Gofoot.exe` em `C:\Program Files (x86)\Steam\steamapps\common\Gofoot Playtest`.

> [!NOTE]
> **Stack do jogo:** GoFoot **v0.5.0** — Godot Engine **4.7.0** com **C# / .NET 8.0.8** (`net8.0`). Toda a lógica reside em `data_BrasfootRevival_windows_x86_64/BrasfootRevival.dll` (5,8 MB, sem ofuscação). O catálogo de patrocinadores (`res://data/core/sponsors.json`), cenas (`.scn`) e logos (`res://assets/images/sponsors/*.png`) ficam no PCK embutido no `Gofoot.exe`.
>
> **Limitação do sistema nativo de Patches:** diferente de clubes/jogadores/ligas, `SponsorCatalog` lê sempre `res://data/core/sponsors.json` (hardcoded) e `PatchData` remove `sponsors.json` de bancos customizados. Logo, alterar regras, valores, contratos ou adicionar marcas exige um **mod C# via Harmony** no **GoFoot Mod Loader** (`D:\dev\jogos\GoFoot\mods\gofoot-mod-loader`, API `IGoFootMod`).

---

## 1. Resumo Executivo: Como Funciona Hoje

O sistema de **Patrocínios** no GoFoot possui um núcleo principal (**Patrocinador Master de Camisa**, gerido por `SponsorService`) e um subsistema paralelo que consome o mesmo catálogo e a mesma categoria contábil (**Naming Rights de Estádio**, gerido por `StadiumNamingRightsService`):

- **Slot único:** cada clube pode ter apenas **1 patrocinador ativo** simultâneo (`saveData["team_sponsors"]`). Não há slots secundários (manga, costas, fornecedor de material esportivo, CT).
- **Catálogo fixo:** 10 marcas pré-definidas em `res://data/core/sponsors.json` (9 fictícias + 1 marca real: *Bunny Beast*), filtradas por faixa de reputação (`min_reputation` a `max_reputation`).
- **3 modalidades de pagamento (`type`):**
  1. **Tipo 1 — Fixo por jogo:** parcela mensal + valor fixo por partida oficial.
  2. **Tipo 2 — Por torcedor no estádio:** parcela mensal + valor proporcional ao público da partida oficial.
  3. **Tipo 3 — Cashback em compras de jogadores:** parcela mensal + % de retorno sobre o valor pago em transferências de entrada.
- **Progressão por fidelidade (`level` 1 → 3):** ao renovar com a **mesma marca** na virada de temporada/contrato, o nível sobe até 3 estrelas, usando o array `progression_values[level - 1]`. Trocar de marca reinicia `level = 1` e zera `total_earned`.
- **Discrepância relevante entre UI e pagamento real:** `SponsorService.DescribePayment()` exibe o `value` bruto (ex.: `€50.000/jogo` ou `€13/torcedor`), mas `CalculateMatchPayment()` aplica um redutor oculto de **40%** no Tipo 1 e **15%** no Tipo 2.
- **Mecânica dormente:** existe implementação completa no backend para **renovação negociada no meio do contrato** (`RenewSponsorIntent`, `TryRenewContract`, `SuggestRenewalValue`), porém **nenhum elemento da UI** a chama (`SponsorInfoModal` é somente leitura).
- **Naming Rights:** clubes humanos com reputação bruta ≥ 65 têm 20% de chance/ano de receber proposta de naming rights de uma marca do `SponsorCatalog` (1, 3 ou 5 anos, **€5.000.000/ano fixos** creditados em `FinanceCategory.Sponsorship`).

---

## 2. Arquitetura e Fluxo de Execução

```mermaid
flowchart TD
    Catalog["res://data/core/sponsors.json<br/>(PCK embutido)"] --> SC["SponsorCatalog<br/>(Lazy&lt;Dictionary&gt;)"]
    SC --> DB["DatabaseService<br/>GetAllSponsors / GetSponsorById"]
    SC --> NR["StadiumNamingRightsService<br/>(sorteio de marcas para Arena)"]

    subgraph CicloJogador["Ciclo do Clube Humano"]
        Dash["Dashboard.cs<br/>ShowSponsorProposalIfNeeded()"] -->|"TeamNeedsPlayerSponsor == true"| Offers["SponsorService.GetOffersForTeam()<br/>(3 ofertas: atual + 2 aleatórias)"]
        Offers --> PropModal["SponsorProposalModal.cs<br/>+ SponsorOfferCard.cs"]
        PropModal -->|"Confirmar"| Intent["SignSponsorIntent<br/>(via GameIntents.SubmitAsync)"]
        Intent --> Sign["SponsorService.SignSponsorForTeam()"]
        Sign --> SaveArr["saveData['team_sponsors']<br/>+ InvalidateIndex()"]
        Dash -->|"Botão SponsorBtn"| InfoModal["SponsorInfoModal.cs<br/>(somente leitura + gráfico)"]
    end

    subgraph Receitas["Gatilhos de Pagamento"]
        Month["WorldAdvanceService (dia 1)<br/>→ SaveManager.ProcessMonthlyFinances()"] --> EnsureCPU["SponsorService.EnsureCpuSponsors()"]
        Month --> Retainer["SponsorService.ProcessMonthlyRetainers()"]
        Match["MatchRoundService<br/>→ MatchFinanceService.Apply()<br/>(exceto amistosos)"] --> MatchPay["SponsorService.ProcessPaymentForMatch()<br/>(mandante E visitante)"]
        Transfer["TransferService.ApplyTransferMoney()"] --> Cashback["SponsorService.ApplyPlayerPurchaseCashback()<br/>(apenas Tipo 3)"]
        Year["SeasonService.StartYear /<br/>WorldAdvanceService.AdvanceYear"] --> NRPay["StadiumNamingRightsService.Pay()<br/>(€5M/ano fixos)"]
    end

    Retainer --> Fin["FinanceService.Credit()<br/>FinanceCategory.Sponsorship"]
    MatchPay --> Fin
    Cashback --> FinCB["FinanceService.CreditSponsorCashback()<br/>FinanceCategory.Sponsorship"]
    NRPay --> Fin

    Fin --> Balance["team['dinheiro']<br/>team['financeiro']['patrocinio']<br/>saveData['finance_ledger']"]
    FinCB --> Balance

    SaveArr --> Shirt["TeamShirtService.ApplyTeamIdentity()<br/>→ TeamShirt / PlayerAvatar"]
```

---

## 3. Catálogo de Patrocinadores (`sponsors.json`)

Carregado 1 única vez por execução em `SponsorCatalog.cs` (`Lazy<Dictionary<string, Dictionary<string, Variant>>>`) a partir de `res://data/core/sponsors.json`. Entradas com `"enabled": false` são filtradas em `SponsorCatalog.GetAll()`, mas continuam visíveis em `SponsorCatalog.GameSponsors()` e `GetById()`.

### Esquema JSON de cada patrocinador

| Campo | Tipo | Uso no código |
| :--- | :---: | :--- |
| `id` | `string` | Chave única; também define o arquivo da logo em `res://assets/images/sponsors/{id}.{png\|jpg\|jpeg\|webp}` |
| `name` | `string` | Nome exibido nos modais e usado no sorteio de `Arena {name}` no Naming Rights |
| `marcareal` | `bool` | Exibe o container `SponsorBrandBadges` (selo de marca real) |
| `link` | `string` | URL HTTP/HTTPS aberta via `SteamService.OpenWebPage(url)` ao clicar na pill `WebsitePill` |
| `level` | `int` | Presente no JSON (`1`), mas ignorado na assinatura (o nível é controlado dinamicamente pelo contrato) |
| `min_reputation` / `max_reputation` | `int` | Faixa de elegibilidade comparada contra `ClubEconomy.RoundedReputation(team)` |
| `type` | `int` | `1` = Fixo por jogo, `2` = Por torcedor, `3` = Cashback em compras (clamp `1..3`) |
| `value` | `long` | Valor fallback caso `progression_values` não exista |
| `progression_values` | `long[3]` | Valores por nível de fidelidade: índice `0` = Nível 1 (★), `1` = Nível 2 (★★), `2` = Nível 3 (★★★) |
| `description` | `string` | Texto traduzido via `Loc.T(...)` no `SponsorOfferCard` |
| `enabled` *(opcional)* | `bool` | Se ausente, assume `true`; se `false`, oculta de `GetAll()` |

### Os 10 patrocinadores embutidos no jogo base

| ID | Nome | Tipo | Reputação | Progressão (★ → ★★ → ★★★) | Marca Real | Mensal @ Rep mín* (★) | Mensal @ Rep máx (★) | Mensal @ Rep máx (★★★) | Por jogo @ 20k púb. (★ / ★★★) |
| :--- | :--- | :---: | :---: | :---: | :---: | ---: | ---: | ---: | ---: |
| `BB` | Bunny Beast | 2 | 75–100 | `13 → 16 → 19` | Sim (`montink.com`) | €455.000 | €585.000 | €855.000 | €39.000 / €57.000 |
| `apostano` | Apostano | 2 | 70–100 | `12 → 15 → 18` | Não | €396.000 | €540.000 | €810.000 | €36.000 / €54.000 |
| `monsert` | Monsert | 2 | 55–100 | `11 → 11 → 12` | Não | €233.357 | €495.000 | €540.000 | €33.000 / €36.000 |
| `tiki taka` | Tiki Taka | 2 | 0–75 | `7 → 7 → 8` | Não | €9.000 | €245.000 | €280.000 | €21.000 / €24.000 |
| `ardidas` | Ardidas | 2 | 45–100 | `4 → 5 → 6` | Não | €59.143 | €180.000 | €270.000 | €12.000 / €18.000 |
| `lei tchê` | Lei Tchê | 2 | 0–55 | `4 → 5 → 6` | Não | €5.143 | €84.857 | €127.286 | €12.000 / €18.000 |
| `bacia` | CASAS BACIA | 2 | 0–45 | `4 → 5 → 6` | Não | €5.143 | €59.143 | €88.714 | €12.000 / €18.000 |
| `skal` | Skål | 1 | 0–65 | `80.000 → 80.000 → 80.000` | Não | €22.857 | €148.571 | €148.571 | €32.000 / €32.000 |
| `tonhao` | Tonhão Pizza | 1 | 45–100 | `50.000 → 62.500 → 75.000` | Não | €64.286 | €100.000 | €150.000 | €20.000 / €30.000 |
| `au` | Pet shop AU | 3 | 25–80 | `3% → 3% → 4%` | Não | €35.714 | €210.000 | €210.000 | €0 *(cashback)* |

*\*Para marcas com `min_reputation = 0`, a coluna "Rep mín" usa reputação 10 como referência prática (com reputação 0, `SizeRatio(0) = 0`, resultando em €0/mês).*

> [!NOTE]
> **Assets órfãos no PCK:** a pasta `res://assets/images/sponsors/` contém 12 arquivos `.png`, mas apenas 10 estão em `sponsors.json`. Os arquivos `bairro.png` e `casas bacia.png` não são referenciados pelo catálogo atual.

---

## 4. Fórmulas Matemáticas e Economia Real

### 4.1 Reputação Efetiva e Fator de Porte

Antes de calcular elegibilidade ou parcela mensal, o sistema calcula a reputação econômica do clube (`ClubEconomy.cs` + `LeaguePrestigeService.cs`):

$$\text{rep}_{\text{efetiva}} = \text{round}\Big(\text{clamp}\big(\text{team}[\text{"reputacao"}] + \text{EconomicShift}(\text{country}),\; 0,\; 100\big)\Big)$$

onde $\text{EconomicShift} = \text{clamp}\big(0{,}5 \times (\text{prestigioPais} - \text{mediaMundial}),\; -15,\; +15\big)$.

O multiplicador de porte (`ClubFinancePlanningService.SizeRatio`) satura em reputação 70:

$$\text{SizeRatio}(r) = \text{clamp}\left(\frac{r}{70},\; 0,\; 1\right)$$

### 4.2 Parcela Mensal (`CalculateMonthlyRetainer`)

Executada todo **dia 1 do mês** por `SponsorService.ProcessMonthlyRetainers(saveData, yearMonth)`:

```csharp
public static long CalculateMonthlyRetainer(int type, long value, int reputation)
{
    if (value <= 0) return 0L;
    reputation = Math.Clamp(reputation, 0, 100);
    double baseMonthly = type switch
    {
        2 => (double)value * (5000.0 + (double)reputation * 400.0),
        3 => 50000.0 + (double)reputation * 2000.0,
        _ => (double)value * 2.0,
    };
    return (long)Math.Round(baseMonthly * ClubFinancePlanningService.SizeRatio(reputation), MidpointRounding.AwayFromZero);
}
```

| Tipo | Fórmula mensal (Euros) | Comportamento ao subir `level` (★ → ★★★) |
| :---: | :--- | :--- |
| **1 (Fixo/jogo)** | $\text{round}\big(2 \cdot V \cdot \text{SizeRatio}(r)\big)$ | Sobe proporcionalmente a `V` (exceto *Skål*, que tem progressão constante) |
| **2 (Torcedor)** | $\text{round}\big(V \cdot (5000 + 400r) \cdot \text{SizeRatio}(r)\big)$ | Sobe proporcionalmente a `V` e quadraticamente com `r` até $r = 70$ |
| **3 (Cashback)** | $\text{round}\big((50000 + 2000r) \cdot \text{SizeRatio}(r)\big)$ | **Não muda** com `V` (a fórmula ignora `value`, desde que `value > 0`) |

> [!IMPORTANT]
> Como `CalculateMonthlyRetainer` lê `ClubEconomy.RoundedReputation(team)` dinamicamente a cada mês, a parcela mensal do clube **flutua durante o contrato** conforme sua reputação (ou o prestígio da liga) muda — mesmo sem renovar o contrato.

### 4.3 Pagamento por Partida (`CalculateMatchPayment`)

Chamado ao final de cada partida **não-amistosa** via `MatchFinanceService.Apply()` para **ambos os clubes** (mandante e visitante):

```csharp
public static long CalculateMatchPayment(int type, long value, int attendance)
{
    if (value <= 0) return 0L;
    return type switch
    {
        2 => value * Math.Max(0, attendance) * 15 / 100, // 15% do valor anunciado!
        3 => 0L,
        _ => value * 40 / 100,                           // 40% do valor anunciado!
    };
}
```

> [!WARNING]
> **Divergência entre texto da UI e pagamento efetivo:**
> - `DescribePayment(type, value, rep)` mostra `"{monthly}/mês + {value}/jogo"` (Tipo 1) e `"{monthly}/mês + {value}/torcedor"` (Tipo 2).
> - Na prática, `CalculateMatchPayment` multiplica por **`0,40`** (Tipo 1) e **`0,15`** (Tipo 2) usando divisão inteira. Exemplo: *Bunny Beast* Nível 1 anuncia `€13/torcedor`, mas com 40.000 torcedores paga `13 × 40.000 × 15 / 100 = €78.000` (`€1,95/torcedor`).
> - Além disso, **o visitante recebe pelo público do estádio do mandante**, pois `MatchFinanceService.Apply` passa o mesmo `liveMatch.Attendance` para `HomeTeamId` e `AwayTeamId`.

### 4.4 Cashback em Compras de Jogadores (`ApplyPlayerPurchaseCashback`)

Chamado em `TransferService.ApplyTransferMoney()` imediatamente após `FinanceService.Transfer(...)`:

$$\text{cashback} = \left\lfloor \frac{\text{purchaseValue} \times V}{100} \right\rfloor \quad (\text{apenas se } \text{type} == 3 \text{ e } V > 0)$$

- Credita diretamente via `FinanceService.CreditSponsorCashback(teamId, cashback, reason)` (categoria `FinanceCategory.Sponsorship`, dispara toast `"Cashback de patrocinador"` para clubes humanos).
- Acumula em `season_earned` e `total_earned`, mas **não** adiciona entrada em `season_match_earnings` (aparece no gráfico do `SponsorInfoModal` porque o gráfico consulta `finance_ledger`).
- Não há teto anual nem validação de contrato expirado (`GetContractMonthsRemaining`).

### 4.5 Comparativo de Receita Anual Projetada (50 jogos oficiais/ano)

| Perfil do Clube | Marca | Nível | Tipo | Mensal (×12) | Por Jogo (×50) | Total Anual (sem cashback) |
| :--- | :--- | :---: | :---: | ---: | ---: | ---: |
| **Pequeno** (Rep 35, 8k púb.) | Skål | ★ | 1 | €80.000 | €32.000 | **€2.560.000** |
| **Pequeno** (Rep 35, 8k púb.) | Tiki Taka | ★ / ★★★ | 2 | €66.500 / €76.000 | €8.400 / €9.600 | **€1.218.000 / €1.392.000** |
| **Pequeno** (Rep 35, 8k púb.) | Pet shop AU | ★ / ★★★ | 3 | €60.000 | €0 | **€720.000** (+3–4% compras) |
| **Pequeno** (Rep 35, 8k púb.) | CASAS BACIA / Lei Tchê | ★ / ★★★ | 2 | €38.000 / €57.000 | €4.800 / €7.200 | **€696.000 / €1.044.000** |
| **Médio** (Rep 55, 20k púb.) | Monsert | ★ / ★★★ | 2 | €233.357 / €254.571 | €33.000 / €36.000 | **€4.450.284 / €4.854.852** |
| **Médio** (Rep 55, 20k púb.) | Skål | ★ | 1 | €125.714 | €32.000 | **€3.108.568** |
| **Médio** (Rep 55, 20k púb.) | Tiki Taka | ★ / ★★★ | 2 | €148.500 / €169.714 | €21.000 / €24.000 | **€2.832.000 / €3.236.568** |
| **Médio** (Rep 55, 20k púb.) | Tonhão Pizza | ★ / ★★★ | 1 | €78.571 / €117.857 | €20.000 / €30.000 | **€1.942.852 / €2.914.284** |
| **Grande** (Rep 80, 40k púb.) | Bunny Beast | ★ / ★★★ | 2 | €481.000 / €703.000 | €78.000 / €114.000 | **€9.672.000 / €14.136.000** |
| **Grande** (Rep 80, 40k púb.) | Apostano | ★ / ★★★ | 2 | €444.000 / €666.000 | €72.000 / €108.000 | **€8.928.000 / €13.392.000** |
| **Grande** (Rep 80, 40k púb.) | Monsert | ★ / ★★★ | 2 | €407.000 / €444.000 | €66.000 / €72.000 | **€8.184.000 / €8.928.000** |
| **Grande** (Rep 80, 40k púb.) | Tonhão Pizza | ★ / ★★★ | 1 | €100.000 / €150.000 | €20.000 / €30.000 | **€2.200.000 / €3.300.000** |

**Análise de balanceamento:**
- Em clubes pequenos (Rep ≤ 45), **Skål** (Tipo 1) domina completamente (mais que o triplo de CASAS BACIA/Lei Tchê).
- Em clubes grandes (Rep ≥ 70), **Tipo 2** (Bunny Beast / Apostano) domina em 4× sobre Tipo 1 (Tonhão Pizza).
- **Pet shop AU** (Tipo 3) só compete com Bunny Beast (Rep 80) se o clube gastar mais de **€180M–€290M/ano** em compras de jogadores.

---

## 5. Ciclo de Vida do Contrato, Ofertas e Renovação

### 5.1 Inicialização do Save (`SaveManager`)
- Ao criar uma carreira, `CreateInitialTeamSponsorMappings()` atribui aleatoriamente 1 patrocinador elegível (`signed_by_player = false`, `level = 1`, `contract_months = 12`) para **todos os clubes NPC**.
- O(s) clube(s) humano(s) começam **sem patrocinador**, para que o `Dashboard` exiba o `SponsorProposalModal` imediatamente no `_Ready()` via `CallDeferred("ShowSponsorProposalIfNeeded")`.
- Em carreiras online, quando um novo jogador entra via `JoinCareerIntent`, `SponsorService.ReleaseCpuSponsor(save, teamId)` remove o patrocinador da IA (`signed_by_player == false`) para que o humano escolha o seu.

### 5.2 Regra de Elegibilidade e Geração das 3 Ofertas (`GetOffersForTeam`)
1. Filtra `DatabaseService.Instance.GetAllSponsors()` onde `min_reputation <= rep <= max_reputation`.
2. **Fallback:** se menos de 3 marcas forem elegíveis, ordena **todas** as marcas pela menor distância até a faixa `[min_reputation, max_reputation]` e pega as 3 mais próximas.
3. **Slot 1 (Renovação):** se o clube já tiver `sponsor_id` anterior, essa marca é **sempre incluída primeiro** com `offered_level = Clamp(level + 1, 1, 3)` — mesmo que a reputação do clube tenha saído da faixa dela!
4. **Slots 2 e 3 (Alternativas):** embaralha os elegíveis com `RandomNumberGenerator.Randomize()` e escolhe até completar `count = 3` marcas distintas com `offered_level = 1`.

### 5.3 Quando o Jogador Precisa Assinar / Renovar (`TeamNeedsPlayerSponsor`)

```csharp
public static bool TeamNeedsPlayerSponsor(Dictionary<string, Variant> saveData, string teamId)
{
    var mapping = GetTeamSponsorMapping(saveData, teamId);
    if (mapping == null) return true;
    int currentYear = GetCurrentYear(saveData);
    int seasonYear = mapping.TryGetFast("season_year", out var v) ? v.AsInt32() : currentYear;
    if (seasonYear >= currentYear)
        return GetContractMonthsRemaining(saveData, mapping) <= 0;
    return true; // virou o ano → força escolha/renovação!
}
```

- **Meses restantes:** `Math.Max(0, contract_months - CountMonthsBetween(signed_date[0..7], current_date[0..7]))` (diferença puramente por `YYYY-MM`, ignorando o dia).
- **Assinatura (`SignSponsorForTeam`):**
  - Exige `TeamNeedsPlayerSponsor(saveData, teamId) == true` (bloqueia trocar de patrocinador no meio do contrato!).
  - Se `sponsorId == currentSponsorId`: `level = Clamp(level + 1, 1, 3)` e preserva `total_earned`.
  - Se `sponsorId != currentSponsorId`: `level = 1` e `total_earned = 0` (`SponsorProposalModal` exibe um `ConfirmDialogModal` avisando da perda de progressão).
  - Remove o registro anterior de `saveData["team_sponsors"]`, adiciona o novo e chama `InvalidateIndex(saveData)`.
- **Interação com outros modais:**
  - `SponsorProposalModal` bloqueia fechamento (`ShowCloseButton = false`, `CloseOnBackdrop = false`), forçando uma escolha.
  - `Dashboard.ShowAnnualJuniorTryoutIfNeeded()`, `ShowPendingTransferWindow()`, `ShowReceivedTransferOfferIfNeeded()` e `ShowAuctionIfNeeded()` aguardam o fechamento do `SponsorProposalModal`.
  - Note que `AdvanceBlockers.GetAll()` **não** lista falta de patrocinador como blocker explícito, mas `Dashboard.cs` chama `ShowSponsorProposalIfNeeded()` no `_Ready()` e ao clicar em avançar quando há blockers.

### 5.4 Renovação de Clubes NPC (`EnsureCpuSponsors`)
- Executada no início de `SaveManager.ProcessMonthlyFinances()` (todo dia 1 do mês).
- Para cada clube não-humano sem contrato ou com `GetContractMonthsRemaining <= 0`, sorteia um novo patrocinador elegível com `level = 1` e `signed_by_player = false`.
- **Observação:** clubes NPC nunca sobem de nível (`level` é sempre 1).

### 5.5 Mecânica Dormente de Renovação Antecipada (`RenewSponsorIntent` / `TryRenewContract`)

Embora não exista botão na UI para acioná-la, `SponsorService` contém uma mecânica completa de negociação de aumento durante o contrato:

- **Sugestão de valor (`SuggestRenewalValue`):**
  - `monthsElapsed = Clamp(12 - monthsRemaining, 0, 12)`
  - $\text{fator} = \text{clamp}\big(0{,}04 + \frac{\text{monthsElapsed}}{12}\cdot 0{,}08 + \frac{\text{rep}}{100}\cdot 0{,}04,\; 0{,}05,\; 0{,}18\big)$
  - Tipo 2: `max(val + 1, ceil(val * (1 + fator)))`
  - Demais tipos: arredonda para cima em múltiplos de `1.000`, mínimo `val + 1.000`.
- **Probabilidade de aceite (`TryRenewContract`):**
  - Limite: **1 tentativa por mês** (`last_renewal_attempt_month == YYYY-MM`).
  - $\text{baseTempo} = 0{,}12 + \frac{\text{monthsElapsed}}{12} \cdot 0{,}68$ (vai de 12% no início a 80% no 12º mês).
  - $\text{aumento} = \max\big(0,\; \frac{\text{proposed} - \text{atual}}{\text{atual}}\big)$
  - $\text{chance} = \text{clamp}\left(\frac{\text{baseTempo}}{1 + 2{,}6 \cdot \text{aumento}},\; 0{,}03,\; 0{,}90\right)$
  - Se aceito: atualiza `value`, `signed_date = current_date`, `contract_months = 12`, limpa `last_renewal_attempt_month`. **Não altera `level`**.

---

## 6. Subsistema Relacionado: Naming Rights do Estádio (`StadiumNamingRightsService`)

Embora separado de `SponsorService`, compartilha o catálogo de marcas e a contabilidade de patrocínio:

- **Gatilhos:**
  - `SeasonService.GenerateNewSeason()` → `StadiumNamingRightsService.StartYear(saveData, newYear)` (sorteia proposta para clubes humanos).
  - `WorldAdvanceService.AdvanceTemporalStep()` (quando `newDate.Year > previousDate.Year`) → `StadiumNamingRightsService.AdvanceYear(saveData, newDate.Year)` (paga parcelas anuais ou encerra contrato vencido para todos os clubes).
- **Regras da proposta:**
  - Apenas clubes humanos com `team["reputacao"] >= 65` (usa reputação **bruta**, sem `LeaguePrestigeService.EconomicShift`) e sem naming rights ativo.
  - Chance determinística de **20%** por ano (`CompetitionRandom` com seed `"{simulation_seed}:naming:{teamId}:{year}"`).
  - Duração sorteada uniformemente entre **1, 3 ou 5 anos**; marca sorteada de `SponsorCatalog.GetAll()`.
  - Mensagem interativa `"stadium_naming_rights"` na caixa de entrada (`MessageService.Respond`).
- **Efeitos ao aceitar:**
  - Salva `estadio["naming_original_name"]`, renomeia `estadio["nome"] = "Arena " + brand`, grava `estadio["naming_until"] = year + years - 1`.
  - Paga **`AnnualPayment = 5.000.000L`** (€5M/ano) imediatamente e a cada virada de ano via `FinanceService.Credit(..., FinanceCategory.Sponsorship, "Naming rights: {arena} ({year})")`.
  - Ao encerrar (`naming_until < year`), restaura `nome` original, remove chaves `naming_*` e envia notificação `"stadium_naming_ended"`.

---

## 7. Estrutura de Dados, Persistência e Camada Visual

### 7.1 Registro no Save (`saveData["team_sponsors"]`)

Armazenado em `saveData["team_sponsors"]` como `Godot.Collections.Array` de `Godot.Collections.Dictionary<string, Variant>`. Persistido em SQLite (`.gfsqlite`) pelo `SaveSnapshot` como seção `SaveSectionKind.Array` genérica — **qualquer chave extra compatível com `Variant` gravada por mods sobrevive automaticamente ao save/load**.

| Chave no dicionário | Tipo | Descrição |
| :--- | :---: | :--- |
| `team_id` | `string` | ID do clube |
| `sponsor_id` | `string` | ID da marca no `SponsorCatalog` |
| `type` | `int` | `1`, `2` ou `3` |
| `value` | `long` | Valor ativo do contrato (base para fórmulas) |
| `level` | `int` | Nível de fidelidade (`1..3`) |
| `signed_date` | `string` | Data de assinatura (`"yyyy-MM-dd"`) |
| `contract_months` | `int` | Duração em meses (padrão `12`) |
| `season_year` | `int` | Ano da temporada do registro |
| `season_earned` | `long` | Total recebido na temporada atual (resetado ao mudar `season_year`) |
| `total_earned` | `long` | Total acumulado com essa marca (preservado em renovações da mesma marca) |
| `season_match_earnings` | `Array<Dict>` | Histórico de jogos da temporada (`game_number`, `round`, `date`, `home_team_id`, `away_team_id`, `home_team_name`, `away_team_name`, `attendance`, `payment`) |
| `last_retainer_month` | `string` | Último mês pago (`"yyyy-MM"`) para evitar duplicidade mensal |
| `last_renewal_attempt_month` | `string` | Controle mensal da mecânica dormente `TryRenewContract` |
| `signed_by_player` | `bool` | `true` para contratos assinados por humano; `false` para IA |

### 7.2 Integração Contábil (`FinanceService`)
- Todas as receitas (mensalidade, por partida, cashback e naming rights) entram em `FinanceCategory.Sponsorship`, mapeada para `team["financeiro"]["patrocinio"]`.
- `patrocinio` compõe `FinanceService.RecurringIncomeKeys` (`ingressos`, `patrocinio`, `cotas_tv`, `multas_outros`), influenciando `GetMonthlyRecurringIncome` e projeções financeiras do clube/IA (`ClubFinancePlanningService`).
- Transações de clubes humanos são gravadas em `saveData["finance_ledger"]`, que alimenta o gráfico `PlayerHistoryChart` do `SponsorInfoModal` (via `SponsorService.GetPaymentHistory()`) e o extrato do `FinancasModal`.
- Cada partida gravada em `match_history` também armazena `home_sponsor_payment` e `away_sponsor_payment`.

### 7.3 Renderização na Camisa e UI (`TeamShirtService` / `TeamShirt` / Modais)

| Componente | Caminho / Classe | Detalhes para UI/Mods |
| :--- | :--- | :--- |
| **Ícones** | `TeamShirtService.LoadSponsorIcon(sponsorId)` | Procura `res://assets/images/sponsors/{sponsorId}.{png,jpg,jpeg,webp}` |
| **Camisa** | `TeamShirtService.ApplyTeamIdentity()` + `TeamShirt.cs` | Prioridade de `SponsorId`: config da camisa → `team["sponsor_id"]` → `SaveManager.GetTeamSponsorId(teamId)`. Posição padrão `(250, 255)`, escala `0.4..2.5` (padrão `1.0`). Cacheado por `BuildConfigCacheKey()` (inclui `GetTeamSponsorId`) |
| **Botão Dashboard** | `Dashboard.cs` | `MainVBox/HBoxContainer/TopBar/TopBarContent/MenuItems/SponsorBtn` → `OpenSponsorModal()` |
| **Modal de Info** | `SponsorInfoModal.cs` (`res://scenes/game/sponsor_info_modal.tscn`) | Nodes `%ModalShell`, `%SponsorName`, `%SponsorBrandBadges`, `%SponsorLogo`, `%TypeValue`, `%PaymentValue`, `%SeasonEarnedValue`, `%TotalEarnedValue`, `%ContractValue`, `%SponsorEarningsGraph` (760×520) |
| **Modal de Proposta** | `SponsorProposalModal.cs` (`res://scenes/game/sponsor_proposal_modal.tscn`) | Nodes `%ModalShell`, `%OffersContainer`, `%IntroLabel`, `%ConfirmButton` (940×560). Emite sinal `SponsorSigned` |
| **Card de Oferta** | `SponsorOfferCard.cs` (`res://scenes/ui/sponsor_offer_card.tscn`) | Nodes `%Logo`, `%SelectionOutline`, `%SponsorName`, `%Description`, `%SponsorBrandBadges`, `%ProgressionDescription`, `%ValueDescription`, `%CurrentSponsor`, `%Stars` |

---

## 8. Quirks, Bugs e Edge Cases Encontrados no Código Vanilla

1. **Discrepância UI × Pagamento (`DescribePayment` vs `CalculateMatchPayment`):** a UI mostra o `value` cheio por jogo/torcedor, mas paga 40% (Tipo 1) e 15% (Tipo 2).
2. **Visitante ganha por público alheio:** `MatchFinanceService.Apply()` usa o público do estádio do mandante também para o clube visitante no Tipo 2.
3. **`ProcessPaymentForMatch` e `ApplyPlayerPurchaseCashback` não validam vigência:** diferente de `ProcessMonthlyRetainers` (que checa `GetContractMonthsRemaining > 0`), pagamentos por jogo e cashback continuam funcionando mesmo com 0 meses restantes.
4. **Condição de corrida potencial na virada de ano:** se `ProcessMonthlyRetainers` rodar no dia `YYYY-01-01` **antes** de `ShowSponsorProposalIfNeeded()`, `ResetSeasonIfNeeded()` atualiza `mapping["season_year"] = currentYear`. Nesse cenário, se o contrato ainda tiver `months_remaining > 0` (ex.: assinado em março), `TeamNeedsPlayerSponsor` retornará `false` até completar os 12 meses!
5. **Troca de clube no meio da carreira:** aceitar proposta em `CoachJobMarketService` **não** chama `ReleaseCpuSponsor(save, newTeamId)`; o técnico herda o patrocinador da IA do novo clube até o vencimento/virada de ano.
6. **Cache `ConditionalWeakTable` em `SponsorService.Indexes`:** a validação do cache compara apenas `value2.SourceCount == array.Count`. Se um mod **substituir** um item no array mantendo o mesmo `Count` sem chamar `SponsorService.InvalidateIndex(saveData)`, o índice servirá o dicionário antigo!
7. **Progressão estagnada em marcas específicas:** *Skål* tem `[80000, 80000, 80000]` (renovar não aumenta nada); *Pet shop AU* tem `[3, 3, 4]` (Nível 2 é idêntico ao Nível 1 e a mensalidade ignora `value`).

---

## 9. Guia Técnico para Criar o Mod via GoFoot Mod Loader

### 9.1 Setup no Ecossistema Atual
Seguir o padrão dos mods em `D:\dev\jogos\GoFoot\mods\`:
- Criar projeto em `D:\dev\jogos\GoFoot\mods\gofoot-patrocinios\` (ou nome desejado) referenciando `GoFootLoader.Core.dll`, `BrasfootRevival.dll` e `GodotSharp.dll` (`<Private>false</Private>`) + `Lib.Harmony` (`ExcludeAssets="runtime"`).
- Implementar `IGoFootMod` (`OnLoad(IModContext ctx)` aplicando `ctx.Harmony.PatchAll(...)`).
- No `mod.json`, definir `"onlineSafe": false` caso o mod altere valores/regras econômicas ou adicione novos patrocinadores/slots (veja seção 9.4).

### 9.2 Mapa de Hooks Harmony Recomendados

| Objetivo do Mod | Classe & Método Alvo | Tipo de Patch | Observações Críticas |
| :--- | :--- | :---: | :--- |
| **Adicionar/editar catálogo de marcas** | `SponsorCatalog.GetAll()`, `SponsorCatalog.GetById(string)`, `SponsorCatalog.GameSponsors()` | `Postfix` / `Prefix` | `SponsorCatalog.Sponsors` é `private static readonly Lazy<...>`; também pode ser populado via reflexão uma vez, ou interceptado nos 3 métodos públicos. Atenção: `StadiumNamingRightsService.Brands` também usa `Lazy<string[]>` baseado em `SponsorCatalog.GetAll()`, então injete marcas **antes** do primeiro acesso (ex.: em `OnLoad`). |
| **Carregar logos customizadas do disco** | `TeamShirtService.LoadSponsorIcon(string sponsorId)` | `Prefix` / `Postfix` | Se o mod tiver PNGs próprios na pasta do mod, carregue com `Image.LoadFromFile(path)` + `ImageTexture.CreateFromImage(img)` e faça cache em `Dictionary<string, Texture2D>` para evitar I/O repetido por frame/card. |
| **Mudar fórmulas de pagamento** | `SponsorService.CalculateMonthlyRetainer(int, long, int)`<br>`SponsorService.CalculateMatchPayment(int, long, int)`<br>`SponsorService.DescribePayment(int, long, int)` | `Prefix` (`return false`) ou `Postfix` | Sempre mantenha `DescribePayment` coerente com `CalculateMonthlyRetainer` e `CalculateMatchPayment`. |
| **Novos tipos de pagamento / bônus por meta** | `SponsorService.ProcessMonthlyRetainers(...)`<br>`SponsorService.ProcessPaymentForMatch(...)`<br>`MatchFinanceService.Apply(...)` | `Postfix` | Para bônus por vitória, título, artilharia ou clean sheet, use `Postfix` em `MatchFinanceService.Apply` (onde `liveMatch` contém placar, competição, mandante/visitante) e credite via `FinanceService.Credit(..., FinanceCategory.Sponsorship, ...)`. |
| **Alterar ofertas (quantidade, filtros, exclusividade)** | `SponsorService.GetOffersForTeam(saveData, teamId, count)` | `Prefix` / `Postfix` | `SponsorProposalModal` usa `HBoxContainer` (`%OffersContainer`), portanto suporta mais de 3 cards (se aumentar muito, considere envolver em `ScrollContainer` ou ajustar `SetModalSize`). |
| **Múltiplos slots (Master, Manga, Costas, Fornecedor)** | `saveData["team_sponsors"]` ou chave dedicada `saveData["mod_extra_sponsors"]` + `SponsorService.ProcessMonthlyRetainers` + `MatchFinanceService.Apply` | `Postfix` + UI custom | Guarde slots extras em chave própria no `saveData` (ex.: `mod_sponsor_slots`) para não interferir com `SponsorService.BuildIndex` (que mapeia 1 registro por `team_id`). |
| **Reativar/melhorar renovação ou rescisão antecipada** | `SponsorInfoModal._Ready()` e `RefreshDisplay()` | `Postfix` | Injete botões ("Renovar Contrato", "Rescindir Contrato", "Negociar") dentro da árvore do `SponsorInfoModal`. Para rescisão com multa, debite via `FinanceService.Debit(...)` (`FinanceCategory.TerminationFees`), remova o item de `team_sponsors` e chame `SponsorService.InvalidateIndex(saveData)`. |
| **Personalizar Naming Rights** | `StadiumNamingRightsService.StartYear(...)`, `Respond(...)`, `Pay(...)` | `Prefix` / `Postfix` | `AnnualPayment` é `const long` (inlined pelo compilador), então alterar o valor exige patchear `StartYear`, `Respond` e `Pay` (ou substituir via `Prefix`). |
| **Limpar patrocinador IA ao trocar de clube** | `CoachJobMarketService` (ao aceitar oferta) | `Postfix` | Chamar `SponsorService.ReleaseCpuSponsor(save, newTeamId)` se quiser que o jogador escolha patrocinador ao assumir um novo clube. |

### 9.3 Armadilhas e Boas Práticas ao Modificar Estado

- **Sempre invalide o índice:** qualquer inclusão, remoção ou substituição em `saveData["team_sponsors"]` exige chamar `SponsorService.InvalidateIndex(saveData)`.
- **Cache de camisas:** `TeamShirtService` faz cache das configs com chave baseada em `SaveManager.Instance.GetTeamSponsorId(teamId)`. Se mudar apenas o ícone/textura de um mesmo `sponsor_id`, pode ser necessário limpar `_configCache` / `_textureCache` em `TeamShirtService` via reflexão.
- **Persistência limpa em `.gfsqlite`:** use apenas tipos `Variant` nativos (`string`, `long`, `int`, `bool`, `double`, `Godot.Collections.Dictionary<string, Variant>`, `Godot.Collections.Array`) para que `SaveSnapshot` serialize/restaure sem erros. Evite tipos .NET customizados dentro de `SaveData`.
- **Atualização do saldo na UI:** sempre use `FinanceService.Credit(...)` / `FinanceService.Debit(...)` em vez de alterar `team["dinheiro"]` diretamente — isso atualiza `financeiro["patrocinio"]`, grava no `finance_ledger`, dispara `BalanceChanged` e enfileira o toast de receita.

### 9.4 Considerações sobre Multiplayer (`IntentWire` e `SaveReplica`)
- `IntentWire` só registra subtipos de `GameIntent` contidos no assembly `BrasfootRevival.dll`. `SignSponsorIntent` e `RenewSponsorIntent` já estão registrados, mas **novos `GameIntent` definidos na DLL do mod não serão decodificados pelo servidor/clientes** sem patch em `IntentWire.Shapes`.
- `SaveReplica` invalida automaticamente `SponsorService.InvalidateIndex(Save)` quando recebe a seção `"team_sponsors"`.
- Em sessões online, o `GoFootLoader` suspende automaticamente mods com `"onlineSafe": false`, evitando dessincronização.

---

## 10. Referência Rápida de Classes no `BrasfootRevival.dll`

| Classe | Papel no Sistema |
| :--- | :--- |
| `SponsorService` | Toda a regra de negócio: índice em cache, ofertas, elegibilidade, assinatura, mensalidades, pagamento por jogo, cashback, histórico e renovação legada |
| `SponsorCatalog` | Carregamento estático de `res://data/core/sponsors.json` |
| `DatabaseService` | Facade (`GetAllSponsors`, `GetSponsorById`) delegando para `SponsorCatalog` |
| `SaveManager` | Wrappers GDScript/C#, criação inicial (`team_sponsors`) e execução mensal (`ProcessMonthlyFinances`) |
| `SignSponsorIntent` | Intent ativo usado pelo `SponsorProposalModal` para assinar/renovar |
| `RenewSponsorIntent` | Intent legado (não chamado pela UI) que aciona `SuggestRenewalValue` + `TryRenewContract` |
| `SponsorProposalModal` | Modal obrigatório de escolha/renovação de patrocinador |
| `SponsorOfferCard` | Card visual de cada uma das ofertas no modal de proposta |
| `SponsorInfoModal` | Modal de consulta do patrocinador atual + gráfico de pagamentos |
| `SponsorBrandBadges` | Selo de marca real + link externo (`SteamService.OpenWebPage`) |
| `MatchFinanceService` | Dispara `SponsorService.ProcessPaymentForMatch` para mandante e visitante em jogos oficiais |
| `MatchHistoryService` | Persiste `home_sponsor_payment` / `away_sponsor_payment` e serve fallback para histórico de ganhos |
| `TransferService` | Dispara `SponsorService.ApplyPlayerPurchaseCashback` ao finalizar transferências pagas |
| `FinanceService` | Credita `FinanceCategory.Sponsorship` (`patrocinio`), grava ledger e exibe toasts |
| `ClubEconomy` / `ClubFinancePlanningService` / `LeaguePrestigeService` | Calculam `RoundedReputation` e `SizeRatio` usados nas fórmulas de elegibilidade e mensalidade |
| `StadiumNamingRightsService` | Sistema paralelo de Naming Rights usando marcas do `SponsorCatalog` e `FinanceCategory.Sponsorship` |
| `TeamShirtService` / `TeamShirt` | Carregamento de logos (`LoadSponsorIcon`) e aplicação visual na camisa |
| `Dashboard` | Orquestra abertura automática de `SponsorProposalModal` e abertura manual de `SponsorInfoModal` |
| `JoinCareerIntent` | Chama `SponsorService.ReleaseCpuSponsor` ao jogador humano entrar em carreira online |
