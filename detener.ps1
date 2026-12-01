<#
.SYNOPSIS
    Script para detener el entorno de desarrollo local de SmartPantry en Windows.

.DESCRIPTION
    Busca los procesos que están escuchando en los puertos de SmartPantry
    (44374 y 5000 para el backend; 4200 para Angular) y los detiene sin afectar
    otros procesos `dotnet` o `node` que no pertenezcan a este entorno.
#>

$puertos = @(44374, 5000, 4200)

Write-Host "Buscando servicios activos de SmartPantry en los puertos $($puertos -join ', ')..." -ForegroundColor Cyan

$pids = $puertos | ForEach-Object {
    Get-NetTCPConnection -LocalPort $_ -State Listen -ErrorAction SilentlyContinue |
        Select-Object -ExpandProperty OwningProcess
} | Where-Object { $_ -and $_ -gt 0 } | Sort-Object -Unique

if (-not $pids) {
    Write-Host "No se encontraron servicios de SmartPantry ejecutándose en los puertos indicados." -ForegroundColor Yellow
    exit 0
}

foreach ($procId in $pids) {
    $proc = Get-Process -Id $procId -ErrorAction SilentlyContinue
    if ($proc) {
        try {
            Stop-Process -Id $procId -Force -ErrorAction Stop
            Write-Host "Detenido: $($proc.ProcessName) (PID $procId)" -ForegroundColor Green
        }
        catch {
            Write-Host "No se pudo detener $($proc.ProcessName) (PID $procId): $($_.Exception.Message)" -ForegroundColor Red
        }
    }
}

Write-Host "SmartPantry detenido." -ForegroundColor Green
