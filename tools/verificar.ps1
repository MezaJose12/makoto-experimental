<#
Verificación de Makoto antes de cada push y de cada despliegue en Render. Reemplaza a GitHub Actions
mientras esté deshabilitado (cuenta universitaria, D-14).

T2-35 (06/12): sin pruebas locales (decisión del 03/12). Ya no levanta Docker Compose ni la imagen:
se compila y se prueba aquí, y el sistema se prueba directamente en Render.
  1. Secretos: ningún .env ni URI/contraseña de Neon en los archivos versionados.
  2. Back-end: dotnet test.
  3. PWA: npm ci, lint y build.
  4. Pipeline de audio: pytest (si existe tools/audio-pipeline/.venv).

Uso, desde la raíz del repositorio:
  powershell -ExecutionPolicy Bypass -File tools\verificar.ps1
(-SinDocker se sigue aceptando y no cambia nada.)
#>
param([switch]$SinDocker)

$ErrorActionPreference = "Continue"
$raiz = Split-Path -Parent $PSScriptRoot
Set-Location $raiz
$resultados = New-Object System.Collections.ArrayList

function Registrar($paso, $ok, $detalle = "") {
    [void]$resultados.Add([pscustomobject]@{ Paso = $paso; Resultado = $(if ($ok) { "OK" } else { "FALLO" }); Detalle = $detalle })
    $color = if ($ok) { "Green" } else { "Red" }
    Write-Host ("[{0}] {1} {2}" -f $(if ($ok) { "OK" } else { "FALLO" }), $paso, $detalle) -ForegroundColor $color
}

# ── 1. Secretos ──────────────────────────────────────────────────────────
Write-Host "`n== 1. Secretos en los archivos versionados ==" -ForegroundColor Cyan
$versionados = git ls-files
$envVersionados = $versionados | Where-Object { $_ -match '(^|/)\.env$' -or ($_ -match '(^|/)\.env\.' -and $_ -notmatch '\.env\.(example|development|production)$') }
# URI con contraseña real (los ejemplos del README usan usuario:clave) y contraseñas de Neon (npg_…)
# T2-35: se admiten los ejemplos usuario:clave@ y el host ficticio ep-ejemplo (prueba de ConnectionStringResolver)
$patron = 'npg_[A-Za-z0-9]{8,}|postgres(ql)?://(?!usuario:clave@)(?![^\s"]*ep-ejemplo)[^:/\s]+:[^@\s]{6,}@'
$hallazgos = $versionados | Where-Object { Test-Path $_ -PathType Leaf } |
    Where-Object { $_ -notmatch '\.(mp3|wav|png|jpg|xlsx|drawio)$' } |
    ForEach-Object { Select-String -Path $_ -Pattern $patron -List } |
    ForEach-Object { "$($_.Path | Resolve-Path -Relative):$($_.LineNumber)" }
if ($envVersionados) { Registrar "Archivos .env en Git" $false ($envVersionados -join ", ") } else { Registrar "Archivos .env en Git" $true }
if ($hallazgos) { Registrar "URI o contraseña en archivos" $false ($hallazgos -join ", ") } else { Registrar "URI o contraseña en archivos" $true }
# El historial no se puede limpiar sin reescribirlo: si aparece algo, la clave debe estar ya cambiada
$historial = git log -p --all | Select-String -Pattern 'npg_[A-Za-z0-9]{8,}' -List
if ($historial) { Write-Host "AVISO: el historial de Git contiene una contraseña de Neon (npg_…). Confirme que ya la cambió en Neon." -ForegroundColor Yellow }
if ((git config core.hooksPath) -ne ".githooks") { Write-Host "AVISO: active el control de secretos antes de cada commit: git config core.hooksPath .githooks" -ForegroundColor Yellow }

# ── 2. Back-end ──────────────────────────────────────────────────────────
Write-Host "`n== 2. Back-end: dotnet test ==" -ForegroundColor Cyan
dotnet test Makoto.slnx --nologo
Registrar "dotnet test" ($LASTEXITCODE -eq 0)

# ── 3. PWA ───────────────────────────────────────────────────────────────
Write-Host "`n== 3. PWA: npm ci, lint y build ==" -ForegroundColor Cyan
Push-Location frontend/makoto-pwa
npm ci --no-audit --no-fund; $okCi = $LASTEXITCODE -eq 0
npm run lint; $okLint = $LASTEXITCODE -eq 0
npm run build; $okBuild = $LASTEXITCODE -eq 0
Pop-Location
Registrar "PWA (ci, lint, build)" ($okCi -and $okLint -and $okBuild)

# ── 4. Pipeline de audio ─────────────────────────────────────────────────
Write-Host "`n== 4. Pipeline de audio: pytest ==" -ForegroundColor Cyan
$python = Join-Path $raiz "tools/audio-pipeline/.venv/Scripts/python.exe"
if (Test-Path $python) {
    Push-Location tools/audio-pipeline
    & $python -m pytest -q tests
    Registrar "pytest del pipeline de audio" ($LASTEXITCODE -eq 0)
    Pop-Location
} else {
    Write-Host "Omitido: no existe tools/audio-pipeline/.venv (ver README, sección Audios)." -ForegroundColor Yellow
}

# ── Resumen ──────────────────────────────────────────────────────────────
Write-Host "`n== Resumen ==" -ForegroundColor Cyan
$resultados | Format-Table -AutoSize | Out-String | Write-Host
if ($resultados | Where-Object { $_.Resultado -eq "FALLO" }) {
    Write-Host "NO suba ni despliegue hasta corregir los fallos." -ForegroundColor Red
    exit 1
}
Write-Host "Todo en verde: puede hacer push y desplegar en Render." -ForegroundColor Green
exit 0
