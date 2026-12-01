<#
.SYNOPSIS
    Script de arranque para el entorno de desarrollo local de SmartPantry en Windows.

.DESCRIPTION
    Inicia el backend (.NET / ABP) y el frontend (Angular) en ventanas separadas de PowerShell,
    abre una pantalla de carga moderna en una carpeta temporal que monitorea ambos servicios
    y redirige automáticamente a http://localhost:4200 cuando están listos.

    Prerrequisitos asumidos:
    - Ya se ejecutó `yarn install` dentro de la carpeta `angular`.
    - Ya se ejecutó `SmartPantry.DbMigrator` para inicializar/migrar la base de datos.
#>

# Obtener la ruta raíz del repositorio a partir de la ubicación de este script
$repoRoot = $PSScriptRoot
$backendPath = Join-Path $repoRoot "src\SmartPantry.HttpApi.Host"
$frontendPath = Join-Path $repoRoot "angular"

# Definir la ruta temporal para la pantalla de carga y los logs (sin ensuciar el repositorio)
$launcherDir = Join-Path $env:TEMP "SmartPantryLauncher"
$loadingPath = Join-Path $launcherDir "loading.html"
$backendLog = Join-Path $launcherDir "backend.log"
$frontendLog = Join-Path $launcherDir "frontend.log"

if (-not (Test-Path $launcherDir)) {
    New-Item -ItemType Directory -Path $launcherDir -Force | Out-Null
}

# Generar el archivo HTML de la pantalla de carga
$loadingHtml = @'
<!DOCTYPE html>
<html lang="es">
<head>
  <meta charset="UTF-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <title>SmartPantry — Iniciando entorno</title>
  <style>
    :root {
      --bg-base: #f5f7fb;
      --card-bg: rgba(255, 255, 255, 0.78);
      --card-border: rgba(15, 23, 42, 0.08);
      --text-primary: #0f172a;
      --text-secondary: #475569;
      --text-muted: #64748b;
      --accent: #10b981;
      --accent-soft: rgba(16, 185, 129, 0.12);
      --pending: #0ea5e9;
      --pending-soft: rgba(14, 165, 233, 0.12);
      --item-bg: rgba(248, 250, 252, 0.85);
      --item-border: rgba(15, 23, 42, 0.06);
    }

    * {
      box-sizing: border-box;
      margin: 0;
      padding: 0;
    }

    body {
      min-height: 100vh;
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 24px;
      font-family: "Segoe UI", "Inter", system-ui, -apple-system, BlinkMacSystemFont, sans-serif;
      color: var(--text-primary);
      background:
        radial-gradient(circle at 15% 20%, rgba(16, 185, 129, 0.14), transparent 45%),
        radial-gradient(circle at 85% 80%, rgba(14, 165, 233, 0.14), transparent 45%),
        linear-gradient(135deg, #f8fafc 0%, #eef2f7 100%);
    }

    .card {
      width: 100%;
      max-width: 460px;
      padding: 36px 32px 32px;
      border-radius: 20px;
      background: var(--card-bg);
      border: 1px solid var(--card-border);
      backdrop-filter: blur(18px);
      -webkit-backdrop-filter: blur(18px);
      box-shadow:
        0 20px 45px -15px rgba(15, 23, 42, 0.10),
        0 4px 12px -2px rgba(15, 23, 42, 0.04);
    }

    .header {
      display: flex;
      align-items: center;
      gap: 14px;
      margin-bottom: 24px;
    }

    .logo {
      width: 44px;
      height: 44px;
      border-radius: 12px;
      display: grid;
      place-items: center;
      background: linear-gradient(135deg, #10b981 0%, #059669 100%);
      color: #ffffff;
      box-shadow: 0 8px 18px -6px rgba(16, 185, 129, 0.55);
      flex-shrink: 0;
    }

    .title-group h1 {
      font-size: 1.35rem;
      font-weight: 700;
      letter-spacing: -0.02em;
      color: var(--text-primary);
      line-height: 1.2;
    }

    .title-group p {
      margin-top: 4px;
      font-size: 0.9rem;
      color: var(--text-secondary);
    }

    .progress-track {
      position: relative;
      height: 6px;
      width: 100%;
      border-radius: 999px;
      background: rgba(15, 23, 42, 0.07);
      overflow: hidden;
      margin-bottom: 24px;
    }

    .progress-bar {
      height: 100%;
      width: 38%;
      border-radius: 999px;
      background: linear-gradient(90deg, #0ea5e9, #10b981);
      animation: indeterminate 1.6s ease-in-out infinite;
      transition: width 0.45s ease, background 0.35s ease;
    }

    .progress-bar.complete {
      width: 100%;
      animation: none;
      background: linear-gradient(90deg, #10b981, #059669);
    }

    @keyframes indeterminate {
      0% {
        transform: translateX(-110%);
      }
      50% {
        transform: translateX(95%);
      }
      100% {
        transform: translateX(280%);
      }
    }

    .services {
      display: flex;
      flex-direction: column;
      gap: 12px;
    }

    .service-item {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 12px;
      padding: 14px 16px;
      border-radius: 14px;
      background: var(--item-bg);
      border: 1px solid var(--item-border);
      transition: border-color 0.3s ease, background-color 0.3s ease;
    }

    .service-item.ready {
      border-color: rgba(16, 185, 129, 0.28);
      background: rgba(16, 185, 129, 0.05);
    }

    .service-left {
      display: flex;
      align-items: center;
      gap: 12px;
      min-width: 0;
    }

    .status-icon {
      width: 30px;
      height: 30px;
      border-radius: 999px;
      display: grid;
      place-items: center;
      background: var(--pending-soft);
      color: var(--pending);
      flex-shrink: 0;
      transition: background-color 0.3s ease, color 0.3s ease;
    }

    .service-item.ready .status-icon {
      background: var(--accent-soft);
      color: var(--accent);
    }

    .spinner {
      width: 15px;
      height: 15px;
      border: 2px solid currentColor;
      border-right-color: transparent;
      border-radius: 50%;
      animation: spin 0.8s linear infinite;
    }

    @keyframes spin {
      to {
        transform: rotate(360deg);
      }
    }

    .service-info {
      min-width: 0;
    }

    .service-name {
      font-size: 0.9rem;
      font-weight: 600;
      color: var(--text-primary);
    }

    .service-status {
      margin-top: 2px;
      font-size: 0.8rem;
      color: var(--text-muted);
      transition: color 0.3s ease;
    }

    .service-item.ready .service-status {
      color: #047857;
      font-weight: 500;
    }

    .badge {
      font-size: 0.75rem;
      font-weight: 600;
      padding: 4px 10px;
      border-radius: 999px;
      background: var(--pending-soft);
      color: #0369a1;
      flex-shrink: 0;
      transition: background-color 0.3s ease, color 0.3s ease;
    }

    .service-item.ready .badge {
      background: var(--accent-soft);
      color: #047857;
    }

    .footer-message {
      margin-top: 20px;
      min-height: 22px;
      display: flex;
      align-items: center;
      justify-content: center;
      gap: 8px;
      font-size: 0.88rem;
      font-weight: 500;
      color: var(--text-muted);
      opacity: 0.9;
      transition: color 0.3s ease, opacity 0.3s ease;
    }

    .footer-message.ready {
      color: #047857;
      font-weight: 600;
    }
  </style>
</head>
<body>
  <main class="card">
    <div class="header">
      <div class="logo" aria-hidden="true">
        <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.1" stroke-linecap="round" stroke-linejoin="round">
          <path d="M6 2 3 6v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2V6l-3-4Z" />
          <path d="M3 6h18" />
          <path d="M16 10a4 4 0 0 1-8 0" />
        </svg>
      </div>
      <div class="title-group">
        <h1>SmartPantry</h1>
        <p>Preparando tu despensa inteligente...</p>
      </div>
    </div>

    <div class="progress-track" aria-hidden="true">
      <div id="progressBar" class="progress-bar"></div>
    </div>

    <section class="services" aria-label="Estado de los servicios">
      <div id="backendItem" class="service-item">
        <div class="service-left">
          <div id="backendIcon" class="status-icon">
            <div class="spinner"></div>
          </div>
          <div class="service-info">
            <div class="service-name">Backend (.NET / API — puerto 44374)</div>
            <div id="backendText" class="service-status">Compilando y levantando servidor...</div>
          </div>
        </div>
        <span id="backendBadge" class="badge">Iniciando</span>
      </div>

      <div id="frontendItem" class="service-item">
        <div class="service-left">
          <div id="frontendIcon" class="status-icon">
            <div class="spinner"></div>
          </div>
          <div class="service-info">
            <div class="service-name">Frontend (Angular — puerto 4200)</div>
            <div id="frontendText" class="service-status">Compilando aplicación...</div>
          </div>
        </div>
        <span id="frontendBadge" class="badge">Iniciando</span>
      </div>
    </section>

    <div id="footerMessage" class="footer-message">
      Verificando disponibilidad cada 2 segundos...
    </div>
  </main>

  <script>
    const BACKEND_URL = "https://localhost:44374/swagger/index.html";
    const FRONTEND_URL = "http://localhost:4200";
    const CHECK_ICON = '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"><polyline points="20 6 9 17 4 12"></polyline></svg>';

    let backendReady = false;
    let frontendReady = false;
    let redirecting = false;

    async function checkService(url) {
      const controller = new AbortController();
      const timeoutId = setTimeout(() => controller.abort(), 1800);
      try {
        await fetch(url, {
          mode: "no-cors",
          cache: "no-store",
          signal: controller.signal
        });
        return true;
      } catch {
        return false;
      } finally {
        clearTimeout(timeoutId);
      }
    }

    function markReady(itemId, iconId, textId, badgeId) {
      const item = document.getElementById(itemId);
      const icon = document.getElementById(iconId);
      const text = document.getElementById(textId);
      const badge = document.getElementById(badgeId);

      item.classList.add("ready");
      icon.innerHTML = CHECK_ICON;
      text.textContent = "Listo";
      badge.textContent = "Activo";
    }

    async function pollServices() {
      if (redirecting) return;

      const [isBackendUp, isFrontendUp] = await Promise.all([
        backendReady ? Promise.resolve(true) : checkService(BACKEND_URL),
        frontendReady ? Promise.resolve(true) : checkService(FRONTEND_URL)
      ]);

      if (isBackendUp && !backendReady) {
        backendReady = true;
        markReady("backendItem", "backendIcon", "backendText", "backendBadge");
      }

      if (isFrontendUp && !frontendReady) {
        frontendReady = true;
        markReady("frontendItem", "frontendIcon", "frontendText", "frontendBadge");
      }

      if (backendReady && frontendReady && !redirecting) {
        redirecting = true;
        document.getElementById("progressBar").classList.add("complete");
        const footer = document.getElementById("footerMessage");
        footer.classList.add("ready");
        footer.textContent = "Todo listo, abriendo SmartPantry...";

        setTimeout(() => {
          window.location.replace(FRONTEND_URL);
        }, 700);
        return;
      }

      setTimeout(pollServices, 2000);
    }

    pollServices();
  </script>
</body>
</html>
'@

[System.IO.File]::WriteAllText($loadingPath, $loadingHtml, [System.Text.UTF8Encoding]::new($false))

# 1. Iniciar el backend en segundo plano (ventana oculta) y guardar salida/errores en backend.log
# Se fuerzan los puertos https://localhost:44374 y http://localhost:5000 para respetar la configuración de OpenIddict.
Write-Host "Iniciando el backend (SmartPantry.HttpApi.Host) en segundo plano..." -ForegroundColor Cyan
Start-Process powershell -WindowStyle Hidden -WorkingDirectory $backendPath -ArgumentList '-NoProfile', '-Command', "dotnet run --urls 'https://localhost:44374;http://localhost:5000' *> '$backendLog'"

# 2. Iniciar el frontend (Angular) en segundo plano (ventana oculta) y guardar salida/errores en frontend.log
Write-Host "Iniciando el frontend (Angular) en segundo plano..." -ForegroundColor Cyan
Start-Process powershell -WindowStyle Hidden -WorkingDirectory $frontendPath -ArgumentList '-NoProfile', '-Command', "yarn start *> '$frontendLog'"

# Informar ubicación de logs y recordatorio sobre procesos ocultos
Write-Host "Logs disponibles en:" -ForegroundColor Gray
Write-Host "  - Backend : $backendLog" -ForegroundColor Gray
Write-Host "  - Frontend: $frontendLog" -ForegroundColor Gray
Write-Host "Nota: Al estar ocultas las ventanas, recuerda detener los procesos 'dotnet' y 'node' manualmente (o con un script de apagado) al terminar." -ForegroundColor DarkYellow

# 3. Abrir la pantalla de carga en el navegador predeterminado
Write-Host "Abriendo pantalla de carga en el navegador..." -ForegroundColor Cyan
Start-Process $loadingPath

# 4. Esperar en esta consola hasta que ambos puertos (44374 y 4200) estén aceptando conexiones TCP
Write-Host "Esperando a que el backend (puerto 44374) y Angular (puerto 4200) estén listos..." -ForegroundColor Yellow

do {
    Start-Sleep -Seconds 3
    $backendConn = Test-NetConnection localhost -Port 44374 -WarningAction SilentlyContinue
    $frontendConn = Test-NetConnection localhost -Port 4200 -WarningAction SilentlyContinue
} until ($backendConn.TcpTestSucceeded -and $frontendConn.TcpTestSucceeded)

Write-Host "SmartPantry está listo en http://localhost:4200." -ForegroundColor Green
