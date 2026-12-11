<#
.SYNOPSIS
    Zera o estado de segurança do JFS Forge NESTA máquina (ferramenta do autor — não vai no instalador).

.DESCRIPTION
    Apaga as cópias do estado de controle (Camadas 1-4), o controle.dat antigo e o log de diagnóstico.
    Na próxima abertura do Revit o plugin trata como instalação nova e semeia tudo de novo.

    Apaga:
      %ProgramData%\JFSForge\estado.dat            (cópia principal)
      %ProgramData%\WinCfg\dcfg.bin                (cópia discreta, OCULTA + SISTEMA → precisa de -Force)
      HKLM\SOFTWARE\JFSForge  valor "Estado"       (cópia no registro; a chave e a permissão ficam)
      %ProgramData%\JFSForge\controle.dat          (formato antigo da Camada 0)
      %ProgramData%\JFSForge\diagnostico.log(.1)   (log de bloqueios)

    NÃO apaga a licença (licenca.lic) nem os arquivos do plugin.
    Feche o Revit antes. Para o valor do registro, rode como administrador se a chave não der escrita ao usuário.

.EXAMPLE
    .\ResetarEstadoDeSeguranca.ps1 -WhatIf     # só mostra o que faria
    .\ResetarEstadoDeSeguranca.ps1             # apaga
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param()

$programData = [Environment]::GetFolderPath('CommonApplicationData')
$arquivos = @(
    (Join-Path $programData 'JFSForge\estado.dat'),
    (Join-Path $programData 'WinCfg\dcfg.bin'),
    (Join-Path $programData 'JFSForge\controle.dat'),
    (Join-Path $programData 'JFSForge\diagnostico.log'),
    (Join-Path $programData 'JFSForge\diagnostico.log.1')
)

if (Get-Process -Name 'Revit' -ErrorAction SilentlyContinue) {
    Write-Warning 'O Revit está aberto. Feche-o antes: ao fechar ele regrava o estado.'
}

foreach ($arquivo in $arquivos) {
    if (Test-Path -LiteralPath $arquivo) {
        if ($PSCmdlet.ShouldProcess($arquivo, 'Apagar')) {
            # -Force: o dcfg.bin é Hidden+System; sem -Force o Remove-Item o ignora.
            Remove-Item -LiteralPath $arquivo -Force -ErrorAction Stop
            Write-Host "apagado: $arquivo"
        }
    }
    else {
        Write-Host "não existe: $arquivo"
    }
}

$chave = 'HKLM:\SOFTWARE\JFSForge'
if (Get-ItemProperty -Path $chave -Name 'Estado' -ErrorAction SilentlyContinue) {
    if ($PSCmdlet.ShouldProcess("$chave\Estado", 'Apagar valor do registro')) {
        try {
            Remove-ItemProperty -Path $chave -Name 'Estado' -ErrorAction Stop
            Write-Host "apagado: $chave\Estado"
        }
        catch {
            Write-Warning "Sem permissão para apagar $chave\Estado. Rode este script como administrador."
        }
    }
}
else {
    Write-Host "não existe: $chave\Estado"
}

# Conferência final: nada pode ter sobrado (foi o que falhou com Remove-Item sem -Force).
$sobrou = $arquivos | Where-Object { Test-Path -LiteralPath $_ }
if ($sobrou -and -not $WhatIfPreference) {
    Write-Warning ("Ainda existe: " + ($sobrou -join ', '))
    exit 1
}
Write-Host 'Pronto. Abra o Revit normalmente.'
