# Patrocínios Expandidos — Mod para GoFoot

Mod modular para o **GoFoot** (`com.gofoot.patrocinios`) carregado via **GoFoot Mod Loader**, que expande o sistema de patrocínios do jogo com catálogo e logos customizados, fórmulas rebalanceadas e transparentes, bônus por desempenho, múltiplos slots de patrocínio, gestão de contrato e naming rights dinâmico.

| Propriedade | Valor |
|---|---|
| Versão do mod | `0.1.0` |
| GoFoot Mod Loader mínimo | `1.0.0` |
| GoFoot mínimo | `0.5.0` |
| Testado no GoFoot | `0.6.1` |
| Sessões online | Não (`allowOnline: false` — suspenso automaticamente pelo loader) |

## Requisitos

- **GoFoot** (Windows / Steam)
- **[GoFoot Mod Loader](https://gofoot-forge.smmm.com.br/pt/projects/gofoot-mod-loader)** (`v1.0.0` ou mais novo) — código-fonte e releases disponíveis no [GitHub](https://github.com/silviohmartins/gofoot-mod-loader).

## Instalação

> Nos exemplos abaixo, `<PastaDoJogo>` representa o diretório onde o GoFoot está instalado no seu computador. Para encontrá-lo na Steam: clique com o botão direito em **Gofoot** → **Gerenciar** → **Ver arquivos locais**.

1. Instale o **[GoFoot Mod Loader](https://gofoot-forge.smmm.com.br/pt/projects/gofoot-mod-loader)** seguindo as instruções do loader na `<PastaDoJogo>\`.
2. Baixe o pacote `patrocinios-v<versão>.zip` na seção de releases deste mod.
3. Extraia o conteúdo em `<PastaDoJogo>\GoFootLoader\mods\`, resultando em `<PastaDoJogo>\GoFootLoader\mods\patrocinios\` com `GoFootPatrocinios.dll` e `mod.json`.
4. Abra o **GoFoot** normalmente pela Steam e confirme que **Patrocínios Expandidos** aparece como **ATIVO** no botão **Mods** do menu principal.

Após a primeira execução, a estrutura de pastas fica assim:

```text
<PastaDoJogo>\
└── GoFootLoader\
    ├── mods\
    │   └── patrocinios\
    │       ├── mod.json
    │       ├── GoFootPatrocinios.dll
    │       └── logos\                       (opcional: logos distribuídas com o mod)
    ├── config\
    │   └── com.gofoot.patrocinios\          (criada automaticamente na 1ª execução)
    │       ├── patrocinios.json             (configurações e liga/desliga por módulo)
    │       ├── brands.json                  (marcas customizadas e overrides)
    │       └── logos\                       (suas logos customizadas)
    └── logs\
        └── loader.log                       (logs com prefixo [com.gofoot.patrocinios])
```

## Funcionalidades

Cada funcionalidade é um módulo independente que pode ser ativado ou desativado em `patrocinios.json`:

1. **Catálogo Customizado (`customCatalog`)**: inclui 6 marcas curadas prontas (**Vortex Energy**, **Banco Aura**, **Kronos Bet**, **Supermercado Sul**, **GolPay** e **AeroWings**), corrige a progressão estagnada de marcas do jogo base (`skal`, `au`) e permite adicionar novas marcas ou editar/desativar marcas existentes via `brands.json`.
2. **Logos Customizadas (`customLogos`)**: carrega imagens `.png`, `.webp`, `.jpg` ou `.jpeg` do disco com cache de textura e gera um emblema procedural de fallback para marcas sem arquivo de logo.
3. **Fórmulas Rebalanceadas e UI Transparente (`paymentFormulas`)**: rebalanceia os patrocínios Tipos 1, 2 e 3, alinha os valores exibidos na interface com os valores reais pagos por partida/torcedor e corrige o cálculo de público visitante no Tipo 2 (`awayAttendanceFactor`).
4. **Bônus por Desempenho (`performanceBonuses`)**: adiciona premiações extras por vitória, jogo sem sofrer gols (*clean sheet*) e vitória fora de casa.
5. **Geração de Ofertas (`offerGeneration`)**: quantidade configurável de propostas (padrão: `4`), garantia de variedade entre tipos e ajuste automático de layout/scroll na janela de propostas.
6. **Gestão de Contrato (`contractManagement`)**: adiciona botões de renovação antecipada negociada (com correção do bug vanilla do Tipo 3) e rescisão contratual com multa na janela de informações do patrocinador.
7. **Múltiplos Slots de Patrocínio (`multiSlotSponsors`)**: libera slots extras configuráveis — por padrão **Fornecedor Esportivo**, **Manga**, **Costas** e **Calção** — com receita mensal, por partida ou cashback, persistidos no save em `mod_sponsor_slots` e gerenciados por uma modal dedicada acessível pela janela de patrocínio.
8. **Naming Rights Dinâmico (`namingRights`)**: valores anuais escalados pela reputação do clube, com reputação mínima, chance anual e durações configuráveis (padrão: `1`, `3` e `5` anos).
9. **Reset ao Trocar de Clube (`jobChangeSponsorReset`)**: libera automaticamente o patrocinador definido pela IA quando o técnico humano aceita proposta para assumir um novo clube.

## Configuração e Personalização

Todos os arquivos de usuário ficam em `<PastaDoJogo>\GoFootLoader\config\com.gofoot.patrocinios\` e são criados automaticamente na primeira execução.

### Ativar/desativar módulos (`patrocinios.json`)

Cada seção do `patrocinios.json` possui a opção `"enabled"` (`true`/`false`) além dos parâmetros de balanceamento do módulo. Quando `"enabled": false`, nenhum patch daquela funcionalidade é aplicado.

- Edições manuais no arquivo são preservadas ao fechar o jogo.
- Valores fora de faixa ou inválidos são normalizados automaticamente na carga, com aviso registrado no log.

### Adicionar ou editar marcas (`brands.json`)

O arquivo `brands.json` é criado como template vazio na pasta de configuração e aceita dois arrays: `"brands"` (novas marcas) e `"overrides"` (edição parcial ou desativação de marcas do jogo base ou embutidas).

```json
{
  "brands": [
    {
      "id": "minha_marca",
      "name": "Minha Marca",
      "type": 1,
      "minReputation": 40,
      "maxReputation": 85,
      "value": 50000,
      "progressionValues": [50000, 62000, 75000],
      "description": "Descrição exibida na proposta.",
      "accentColorHex": "#1E88E5",
      "enabled": true
    }
  ],
  "overrides": [
    {
      "id": "skal",
      "enabled": false
    }
  ]
}
```

Ordem de prioridade (o último vence): marcas embutidas → correções de progressão vanilla → `<PastaDoMod>\brands.json` → `<PastaDoJogo>\GoFootLoader\config\com.gofoot.patrocinios\brands.json`.

### Logos customizadas (`logos\`)

Coloque arquivos `<id>.png`, `<id>.webp`, `<id>.jpg` ou `<id>.jpeg` correspondentes ao `id` da marca (funciona tanto para marcas novas quanto para substituir logos do jogo base).

Ordem de busca:
1. `<PastaDoJogo>\GoFootLoader\config\com.gofoot.patrocinios\logos\` (prioridade do usuário)
2. `<PastaDoJogo>\GoFootLoader\mods\patrocinios\logos\` (logos embutidas na pasta do mod)

## Solução de Problemas e Logs

- **Logs:** consulte `<PastaDoJogo>\GoFootLoader\logs\loader.log` filtrando por `[com.gofoot.patrocinios]`.
- **Isolamento de falhas:** cada módulo aplica seus patches em bloco isolado com rollback atômico — se uma atualização do jogo alterar um método interno, apenas o módulo afetado é desativado sem derrubar o restante do mod nem o jogo.
- **Modo online:** o mod é suspenso automaticamente pelo GoFoot Mod Loader ao entrar em sessões online e reativado ao voltar para partidas offline.
- **Desativação rápida:** use o painel **Mods** no menu principal ou inicie o jogo segurando `Shift` (Modo Seguro do GoFoot Mod Loader).

## Desenvolvimento (Compilação e Testes)

### Pré-requisitos

- **.NET 8 SDK**
- **GoFoot** instalado (para referenciar `BrasfootRevival.dll` e `GodotSharp.dll`)
- **GoFoot Mod Loader** instalado no jogo ou compilado localmente a partir do [repositório do loader](https://github.com/silviohmartins/gofoot-mod-loader) (para referenciar `GoFootLoader.Core.dll`)

### Comandos

Os testes unitários são puro .NET e não exigem o jogo nem o loader instalados:

```powershell
dotnet test Tests\GoFootPatrocinios.Tests.csproj -c Release
```

Para compilar o mod, informe os caminhos da sua máquina via propriedades MSBuild (`GameDir` e `ModLoaderDistDir`):

```powershell
dotnet build GoFootPatrocinios.csproj -c Release `
  -p:GameDir="<PastaDoJogo>" `
  -p:ModLoaderDistDir="<PastaComGoFootLoaderCore>"
```

- `<PastaComGoFootLoaderCore>` pode apontar para `<PastaDoJogo>\GoFootLoader` (loader instalado na pasta do jogo) ou para a pasta `dist` de um clone local do GoFoot Mod Loader.
- Quando `GoFootLoader.Core.dll` existe em `ModLoaderDistDir`, o build também copia automaticamente `GoFootPatrocinios.dll` e `mod.json` para `$(ModDeployDir)` (padrão: `$(ModLoaderDistDir)\mods\patrocinios`). Você pode sobrescrever o destino com `-p:ModDeployDir="<OutraPasta>"`.

### Arquitetura Modular

Cada funcionalidade reside isoladamente em `src/Features/<Modulo>/` implementando `ISponsorFeature`, sem dependência de compilação entre módulos, e é registrada em `src/PatrociniosMod.cs` (`FeatureRegistry`). Para detalhes técnicos dos hooks e da análise original do jogo, consulte [docs/gofoot_patrocinios_analise.md](docs/gofoot_patrocinios_analise.md).
