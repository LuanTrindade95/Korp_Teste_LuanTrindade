<#
.SYNOPSIS
    Sobe os dois microsserviços e o front-end da aplicação de notas fiscais.

.DESCRIPTION
    Abre uma janela para cada processo (Estoque, Faturamento e Angular), espera os
    serviços responderem e mostra os endereços. Para encerrar tudo, use parar-tudo.ps1.

.EXAMPLE
    .\iniciar-tudo.ps1
#>

$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot

function Wait-Servico {
    param([string]$Nome, [string]$Url, [int]$TimeoutSegundos = 90)

    for ($i = 0; $i -lt $TimeoutSegundos; $i++) {
        try {
            Invoke-WebRequest -Uri $Url -TimeoutSec 3 -UseBasicParsing | Out-Null
            Write-Host "  [OK] $Nome respondendo em $Url" -ForegroundColor Green
            return $true
        } catch {
            Start-Sleep -Seconds 1
        }
    }

    Write-Host "  [FALHA] $Nome nao respondeu em $TimeoutSegundos segundos ($Url)" -ForegroundColor Red
    return $false
}

Write-Host ""
Write-Host "Iniciando o sistema de emissao de notas fiscais..." -ForegroundColor Cyan
Write-Host ""

Start-Process -FilePath "dotnet" `
    -ArgumentList "run --no-launch-profile --urls http://localhost:5101" `
    -WorkingDirectory (Join-Path $raiz "backend\src\Estoque.Api")

Start-Process -FilePath "dotnet" `
    -ArgumentList "run --no-launch-profile --urls http://localhost:5102" `
    -WorkingDirectory (Join-Path $raiz "backend\src\Faturamento.Api")

Start-Process -FilePath "cmd" `
    -ArgumentList "/c npm start" `
    -WorkingDirectory (Join-Path $raiz "frontend")

Write-Host "Aguardando os servicos subirem..." -ForegroundColor Yellow
$estoque = Wait-Servico -Nome "Estoque" -Url "http://localhost:5101/health"
$faturamento = Wait-Servico -Nome "Faturamento" -Url "http://localhost:5102/health"
$frontend = Wait-Servico -Nome "Front-end" -Url "http://localhost:4200"

Write-Host ""
if ($estoque -and $faturamento -and $frontend) {
    Write-Host "Tudo no ar:" -ForegroundColor Green
    Write-Host "  Aplicacao ........ http://localhost:4200"
    Write-Host "  API Estoque ...... http://localhost:5101/swagger"
    Write-Host "  API Faturamento .. http://localhost:5102/swagger"
    Write-Host ""
    Write-Host "Para encerrar: .\parar-tudo.ps1" -ForegroundColor DarkGray
} else {
    Write-Host "Algum servico nao subiu. Verifique as janelas abertas para ver o erro." -ForegroundColor Red
}
Write-Host ""
