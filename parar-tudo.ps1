<#
.SYNOPSIS
    Encerra os processos iniciados por iniciar-tudo.ps1.

.DESCRIPTION
    Para os dois microsserviços e o dev server do Angular (identificado pela porta 4200).

.EXAMPLE
    .\parar-tudo.ps1
#>

Write-Host ""
Write-Host "Encerrando os servicos..." -ForegroundColor Cyan

Get-Process -Name "Estoque.Api", "Faturamento.Api" -ErrorAction SilentlyContinue | ForEach-Object {
    Write-Host "  parando $($_.ProcessName) (PID $($_.Id))" -ForegroundColor DarkGray
    Stop-Process -Id $_.Id -Force
}

# O dev server do Angular roda dentro de um processo node; localiza pela porta 4200.
$conexoes = Get-NetTCPConnection -LocalPort 4200 -State Listen -ErrorAction SilentlyContinue
foreach ($conexao in $conexoes) {
    $processo = Get-Process -Id $conexao.OwningProcess -ErrorAction SilentlyContinue
    if ($processo) {
        Write-Host "  parando $($processo.ProcessName) na porta 4200 (PID $($processo.Id))" -ForegroundColor DarkGray
        Stop-Process -Id $processo.Id -Force
    }
}

Write-Host "Pronto." -ForegroundColor Green
Write-Host ""
