<#
  Compila e instala o Snapdive só para o seu usuário. Não pede administrador.
  -Remover  tira o programa e o atalho. As suas chaves e ajustes em %USERPROFILE%\.snapdive ficam.
  -NaoAbrir instala sem abrir no fim.
  -Dotnet   caminho do dotnet.exe, se ele não estiver no PATH.
#>
param([switch]$Remover, [switch]$NaoAbrir, [string]$Dotnet = 'dotnet')
$ErrorActionPreference = 'Stop'
$destino = Join-Path $env:LOCALAPPDATA 'Programs\Snapdive'
$exe = Join-Path $destino 'Snapdive.exe'
$atalho = Join-Path ([Environment]::GetFolderPath('Programs')) 'Snapdive.lnk'

if (Get-Process Snapdive -ErrorAction SilentlyContinue | Where-Object { -not $_.Path -or $_.Path -eq $exe }) {   # sem caminho: está aberto como administrador
    throw 'O Snapdive está aberto. Feche em "..." > Sair e rode de novo.' }

if ($Remover) {
    if (Test-Path $atalho) { Remove-Item $atalho }
    if (Test-Path $exe) { Remove-Item $destino -Recurse -Force }
    Write-Host 'Snapdive removido.'
    exit 0
}

if (-not (Get-Command $Dotnet -ErrorAction SilentlyContinue)) { throw 'Instale o SDK do .NET 10: https://dotnet.microsoft.com/download/dotnet/10.0' }
$pronto = Join-Path ([IO.Path]::GetTempPath()) ('snapdive-' + [guid]::NewGuid().ToString('N'))
try {
    & $Dotnet publish (Join-Path $PSScriptRoot 'Snapdive.csproj') -c Release -o $pronto --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'A compilação falhou. Nada foi instalado.' }
    if (Test-Path $exe) { Remove-Item $destino -Recurse -Force }
    New-Item -ItemType Directory -Force $destino | Out-Null
    Copy-Item (Join-Path $pronto '*') $destino -Recurse -Force
}
finally { if (Test-Path $pronto) { Remove-Item $pronto -Recurse -Force } }

$l = (New-Object -ComObject WScript.Shell).CreateShortcut($atalho)
$l.TargetPath = $exe; $l.WorkingDirectory = $destino; $l.Description = 'Fale ou digite, e ele mexe no PC por você'; $l.Save()
Write-Host 'Pronto. O Snapdive está no menu Iniciar.'
if (-not $NaoAbrir) { Start-Process $exe }
