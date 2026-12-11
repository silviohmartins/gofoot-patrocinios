<#
.SYNOPSIS
    Publica um release deste mod do GoFoot no GitHub a partir desta máquina.

.DESCRIPTION
    1. Verifica pré-requisitos: gh autenticado, branch main, working tree limpo, main igual a origin/main,
       mod.json válido, tag v<versão> e release ainda inexistentes, GoFootLoader.Core.dll disponível.
    2. Compila em Release (versão do assembly = "version" do mod.json) e roda os testes, se houver.
    3. Monta o zip com a pasta do mod (DLL + mod.json) e o arquivo .sha256, em dist\release\.
    4. Pede confirmação, cria a tag anotada v<versão>, faz push da tag e cria o release com o zip anexado.

    A versão vem do campo "version" do mod.json. Para lançar uma nova versão, altere-a (e o
    "testedGameVersion", se for o caso), faça commit/push e rode este script.

.PARAMETER DryRun
    Faz todas as verificações, o build, os testes e o pacote, mas não cria tag nem release.

.PARAMETER PackageOnly
    Só compila, testa e gera o zip, sem nenhuma verificação de git/GitHub (útil com alterações não commitadas).

.PARAMETER Draft
    Cria o release como rascunho.

.PARAMETER Prerelease
    Marca o release como pré-release.

.PARAMETER Yes
    Não pede confirmação antes de criar a tag e o release.

.PARAMETER LoaderDistDir
    Pasta com GoFootLoader.Core.dll usada na compilação (padrão: ..\gofoot-mod-loader\dist).

.EXAMPLE
    .\scripts\publish-release.ps1 -DryRun
    .\scripts\publish-release.ps1 -Draft
    .\scripts\publish-release.ps1
#>
param(
    [switch]$DryRun,
    [switch]$PackageOnly,
    [switch]$Draft,
    [switch]$Prerelease,
    [switch]$Yes,
    [string]$LoaderDistDir = ""
)

# ==================================================================================================
# Configuração deste mod
# ==================================================================================================
$ProjectFile   = "GoFootPatrocinios.csproj"     # projeto principal (relativo à raiz do repositório)
$TestProject   = "Tests\GoFootPatrocinios.Tests.csproj"                         # projeto de testes, ou "" se não houver
$ModFolderName = "patrocinios"                 # nome da pasta dentro de GoFootLoader\mods\
$ExtraFiles    = @()                        # outros arquivos do repositório a incluir na pasta do mod
# ==================================================================================================

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = (Resolve-Path (Join-Path $scriptDir "..")).Path

function Write-Step([string]$text) { Write-Host "`n=== $text ===" -ForegroundColor Cyan }
function Fail([string]$text) { Write-Host "ERRO: $text" -ForegroundColor Red; exit 1 }

function Invoke-Git {
    $output = & git -C $repoRoot @args 2>&1
    if ($LASTEXITCODE -ne 0) { Fail "git $($args -join ' ') falhou:`n$output" }
    return $output
}

# --- mod.json -------------------------------------------------------------------------------------
$manifestPath = Join-Path $repoRoot "mod.json"
if (-not (Test-Path $manifestPath)) { Fail "mod.json não encontrado em $repoRoot." }
try { $manifest = Get-Content -Raw $manifestPath | ConvertFrom-Json }
catch { Fail "mod.json inválido: $($_.Exception.Message)" }

$version = "$($manifest.version)".Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { Fail "Campo 'version' do mod.json inválido: '$version' (esperado MAJOR.MINOR.PATCH)." }
foreach ($field in 'id', 'entryAssembly') {
    if ([string]::IsNullOrWhiteSpace("$($manifest.$field)")) { Fail "Campo obrigatório '$field' ausente no mod.json." }
}

$tag = "v$version"
$entryAssembly = "$($manifest.entryAssembly)".Trim()
$releaseDir = Join-Path $repoRoot "dist\release"
$stageDir = Join-Path $releaseDir "stage"
$modStageDir = Join-Path $stageDir $ModFolderName
$zipName = "$ModFolderName-$tag.zip"
$zipPath = Join-Path $releaseDir $zipName
$shaPath = "$zipPath.sha256"

if ([string]::IsNullOrWhiteSpace($LoaderDistDir)) {
    $LoaderDistDir = Join-Path $repoRoot "..\gofoot-mod-loader\dist"
}
$LoaderDistDir = [System.IO.Path]::GetFullPath($LoaderDistDir)

Write-Host "$($manifest.name) ($($manifest.id)) - publicação do release $tag" -ForegroundColor White
if ($DryRun) { Write-Host "(DryRun: nenhuma tag ou release será criado)" -ForegroundColor Yellow }

# --- 1. Pré-requisitos ----------------------------------------------------------------------------
Write-Step "[1/4] Verificando pré-requisitos"

if ($PackageOnly) {
    Write-Host "(PackageOnly: verificações de git/GitHub ignoradas)" -ForegroundColor Yellow
} else {
if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { Fail "GitHub CLI (gh) não encontrado. Instale em https://cli.github.com/." }
& gh auth status *> $null
if ($LASTEXITCODE -ne 0) { Fail "gh não está autenticado. Rode 'gh auth login'." }

$branch = (Invoke-Git rev-parse --abbrev-ref HEAD | Out-String).Trim()
if ($branch -ne "main") { Fail "Branch atual é '$branch'. Releases são feitos a partir de 'main'." }

$dirty = Invoke-Git status --porcelain
if ($dirty) { Fail "Working tree com alterações não commitadas:`n$($dirty -join "`n")" }

Invoke-Git fetch origin main --tags --quiet | Out-Null
$local = (Invoke-Git rev-parse HEAD | Out-String).Trim()
$remote = (Invoke-Git rev-parse origin/main | Out-String).Trim()
if ($local -ne $remote) { Fail "main local ($($local.Substring(0,7))) difere de origin/main ($($remote.Substring(0,7))). Faça pull/push antes." }

if (Invoke-Git tag --list $tag) { Fail "A tag $tag já existe. Atualize 'version' no mod.json para lançar uma nova versão." }

& gh release view $tag --json tagName *> $null
if ($LASTEXITCODE -eq 0) { Fail "Já existe um release $tag no GitHub." }
}

$coreDll = Join-Path $LoaderDistDir "GoFootLoader.Core.dll"
if (-not (Test-Path $coreDll)) { Fail "GoFootLoader.Core.dll não encontrado em $LoaderDistDir. Compile o loader ou use -LoaderDistDir." }

if ([string]::IsNullOrWhiteSpace("$($manifest.testedGameVersion)")) {
    Write-Host "AVISO: 'testedGameVersion' não preenchido no mod.json." -ForegroundColor Yellow
}

if (-not $PackageOnly) { Write-Host "OK: versão $tag, commit $($local.Substring(0,7)), main sincronizada com origin." }
Write-Host "    testedGameVersion=$($manifest.testedGameVersion), minLoaderVersion=$($manifest.minLoaderVersion), allowOnline=$($manifest.allowOnline)"

# --- 2. Build e testes ----------------------------------------------------------------------------
Write-Step "[2/4] Compilando (Release) e testando"

if (Test-Path $stageDir) { Remove-Item -Recurse -Force $stageDir }
New-Item -ItemType Directory -Force -Path $modStageDir | Out-Null

# ModDeployDir aponta para a pasta de stage: o build não mexe na pasta dist\mods do loader.
& dotnet build (Join-Path $repoRoot $ProjectFile) -c Release --nologo `
    "-p:Version=$version" `
    "-p:ModLoaderDistDir=$LoaderDistDir" `
    "-p:ModDeployDir=$modStageDir"
if ($LASTEXITCODE -ne 0) { Fail "Build falhou. Release cancelado." }

if (-not [string]::IsNullOrWhiteSpace($TestProject)) {
    & dotnet test (Join-Path $repoRoot $TestProject) -c Release --nologo
    if ($LASTEXITCODE -ne 0) { Fail "Testes falharam. Release cancelado." }
}

# --- 3. Pacote ------------------------------------------------------------------------------------
Write-Step "[3/4] Gerando pacote"

if (-not (Test-Path (Join-Path $modStageDir $entryAssembly))) {
    Fail "$entryAssembly não foi copiado para $modStageDir pelo build (target DeployToModLoader)."
}
if (-not (Test-Path (Join-Path $modStageDir "mod.json"))) {
    Copy-Item $manifestPath $modStageDir
}
foreach ($extra in $ExtraFiles) {
    $src = Join-Path $repoRoot $extra
    if (-not (Test-Path $src)) { Fail "Arquivo extra não encontrado: $extra" }
    Copy-Item $src $modStageDir -Recurse -Force
}

$forbidden = @("*.pdb", "*.deps.json", "0Harmony.dll", "GoFootLoader.*", "BrasfootRevival.dll", "GodotSharp.dll")
foreach ($pattern in $forbidden) {
    $leaked = Get-ChildItem -Path $modStageDir -Recurse -File -Filter $pattern -ErrorAction SilentlyContinue
    if ($leaked) { $leaked | Remove-Item -Force }
}

if (Test-Path $zipPath) { Remove-Item -Force $zipPath }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($stageDir, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)

$hash = (Get-FileHash -Path $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path $shaPath -Value "$hash  $zipName" -Encoding ASCII -NoNewline

Write-Host "Conteúdo do pacote:"
Get-ChildItem -Path $stageDir -Recurse -File | ForEach-Object {
    Write-Host ("  - {0} ({1:N1} KB)" -f $_.FullName.Substring($stageDir.Length + 1), ($_.Length / 1KB))
}

if ($PackageOnly) {
    Write-Host "`nPacote gerado em $zipPath (SHA-256 $hash). Nada foi publicado." -ForegroundColor Yellow
    exit 0
}

$dirtyAfter = Invoke-Git status --porcelain
if ($dirtyAfter) { Fail "O build alterou arquivos versionados:`n$($dirtyAfter -join "`n")" }

# --- 4. Tag e release -----------------------------------------------------------------------------
Write-Step "[4/4] Tag e release no GitHub"
$sizeKb = [Math]::Round((Get-Item $zipPath).Length / 1KB, 1)
Write-Host "Tag      : $tag (commit $($local.Substring(0,7)))"
Write-Host "Arquivo  : $zipName ($sizeKb KB)"
Write-Host "SHA-256  : $hash"
$options = @()
if ($Draft) { $options += "rascunho" }
if ($Prerelease) { $options += "pré-release" }
Write-Host "Opções   : $(if ($options) { $options -join ', ' } else { 'nenhuma' })"

if ($DryRun) {
    Write-Host "`nDryRun concluído. Nada foi publicado." -ForegroundColor Yellow
    exit 0
}

if (-not $Yes) {
    $answer = Read-Host "`nCriar a tag $tag, fazer push e publicar o release no GitHub? (s/N)"
    if ($answer -notmatch '^(s|sim|y|yes)$') {
        Write-Host "Cancelado. Nada foi publicado." -ForegroundColor Yellow
        exit 0
    }
}

$repoUrl = (& gh repo view --json url --jq .url 2>$null)
$onlineText = if ($manifest.allowOnline) { "sim" } else { "não (suspenso automaticamente em sessões online)" }
$notes = @"
## Instalação

1. Instale o [GoFoot Mod Loader](https://github.com/silviohmartins/gofoot-mod-loader/releases/latest) $(if ($manifest.minLoaderVersion) { "(versão $($manifest.minLoaderVersion) ou mais nova)" }).
2. Baixe ``$zipName`` e extraia em ``Gofoot\GoFootLoader\mods\`` (deve ficar ``GoFootLoader\mods\$ModFolderName\``).
3. Abra o Gofoot pela Steam e confira o mod no painel **Mods** do menu principal.

| | |
|---|---|
| Testado no GoFoot | $($manifest.testedGameVersion) |
| GoFoot mínimo | $($manifest.minGameVersion) |
| Funciona online | $onlineText |

$(if ($repoUrl) { "Detalhes no [README]($repoUrl/blob/$tag/README.md)." })

**SHA-256** do ``$zipName``: ``$hash``
"@

Invoke-Git tag -a $tag -m "$($manifest.name) $tag" | Out-Null
Invoke-Git push origin $tag | Out-Null
Write-Host "Tag $tag enviada."

$ghArgs = @("release", "create", $tag, $zipPath, $shaPath,
    "--title", "$($manifest.name) $tag",
    "--notes", $notes,
    "--generate-notes",
    "--verify-tag")
if ($Draft) { $ghArgs += "--draft" }
if ($Prerelease) { $ghArgs += "--prerelease" }

& gh @ghArgs
if ($LASTEXITCODE -ne 0) {
    Fail "gh release create falhou. A tag $tag já foi enviada; corrija o problema e rode: gh release create $tag `"$zipPath`" `"$shaPath`" --generate-notes"
}

Write-Host "`nRelease $tag publicado." -ForegroundColor Green
