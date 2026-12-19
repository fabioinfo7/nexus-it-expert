[CmdletBinding()]
param(
    [string]$OutputDirectory = "artifacts\AURIX-Portable",
    [ValidateSet("win-x64", "win-arm64")]
    [string]$RuntimeIdentifier = "win-x64"
)

$ErrorActionPreference = "Stop"

if ($env:OS -ne "Windows_NT") {
    throw "A publicação do AURIX WPF deve ser executada no Windows."
}

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$outputPath = if ([System.IO.Path]::IsPathRooted($OutputDirectory)) { [System.IO.Path]::GetFullPath($OutputDirectory) } else { [System.IO.Path]::GetFullPath((Join-Path $repositoryRoot $OutputDirectory)) }
$appProject = Join-Path $repositoryRoot "src\Nexus.App\Nexus.App.csproj"
$agentProject = Join-Path $repositoryRoot "src\Nexus.DesktopAgent\Nexus.DesktopAgent.csproj"

if (-not (Test-Path $appProject) -or -not (Test-Path $agentProject)) {
    throw "Projetos AURIX não encontrados. Execute o script a partir do repositório."
}

New-Item -ItemType Directory -Path $outputPath -Force | Out-Null

$common = @(
    "publish",
    "-c", "Release",
    "-r", $RuntimeIdentifier,
    "--self-contained", "true",
    "-p:PublishSingleFile=false",
    "-p:PublishTrimmed=false",
    "-p:UseAppHost=true",
    "-p:DebugType=None",
    "-p:DebugSymbols=false",
    "-o", $outputPath
)

Write-Host "Publicando interface AURIX ($RuntimeIdentifier)..." -ForegroundColor Cyan
& dotnet @common $appProject
if ($LASTEXITCODE -ne 0) {
    throw "Falha ao publicar a interface AURIX (código $LASTEXITCODE)."
}

Write-Host "Publicando agente local AURIX..." -ForegroundColor Cyan
& dotnet @common $agentProject
if ($LASTEXITCODE -ne 0) {
    throw "Falha ao publicar o agente AURIX (código $LASTEXITCODE)."
}

@("Data\AI\Models", "Runtime\Ollama", "Reports", "Logs") | ForEach-Object {
    New-Item -ItemType Directory -Path (Join-Path $outputPath $_) -Force | Out-Null
}

$instructions = @"
AURIX IT EXPERT — PACOTE PORTÁTIL

1. Mantenha esta pasta no SSD/HD externo.
2. Execute AURIX.exe para abrir a interface.
3. Acesse Central de modelos de IA e escolha Preparar runtime oficial no SSD.
4. Depois que o runtime estiver pronto, baixe um modelo compatível.
5. Os modelos e dados ficam dentro desta pasta.

O primeiro download exige internet e espaço livre. A AURIX usa CPU, RAM e GPU do computador conectado.
Nenhum serviço Ollama do Windows é adotado. O runtime portátil é iniciado e gerenciado pela AURIX.
Não remova a pasta Runtime\Ollama nem Data\AI\Models enquanto a IA estiver em uso.

Para iniciar o agente IPC separadamente, execute:
AURIXAgent.exe --pipe-server

A versão atual mantém reparos do Windows bloqueados; as operações disponíveis nesta fase são de diagnóstico e leitura.
"@
Set-Content -LiteralPath (Join-Path $outputPath "LEIA-ME-PORTATIL.txt") -Value $instructions -Encoding UTF8

if (-not (Test-Path (Join-Path $outputPath "AURIX.exe"))) {
    throw "AURIX.exe não foi encontrado na pasta de publicação."
}

Write-Host ""
Write-Host "Publicação portátil concluída:" -ForegroundColor Green
Write-Host $outputPath
Write-Host "Execute AURIX.exe. O runtime Ollama e os modelos serão preparados pela própria AURIX."
