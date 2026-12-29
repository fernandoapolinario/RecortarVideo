$ErrorActionPreference = 'Stop'
$dest = Join-Path $env:LOCALAPPDATA 'RecortarVideo'

function Find-FFmpeg {
    $env:Path = [Environment]::GetEnvironmentVariable('Path','Machine') + ';' +
                [Environment]::GetEnvironmentVariable('Path','User') + ';' +
                "$env:LOCALAPPDATA\Microsoft\WinGet\Links"
    $c = Get-Command ffmpeg.exe -ErrorAction SilentlyContinue
    if ($c) { $d = Split-Path $c.Source; if (Test-Path "$d\ffprobe.exe") { return $d } }
    $f = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages" -Recurse -Filter ffmpeg.exe -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($f) { return $f.DirectoryName }
    return $null
}

$ff = Find-FFmpeg
if (-not $ff) {
    Write-Host 'Instalando o FFmpeg (winget)...'
    winget install --id Gyan.FFmpeg -e
    $ff = Find-FFmpeg
    if (-not $ff) { throw 'Nao consegui instalar o FFmpeg.' }
}

# compilar exige o SDK do .NET 10 ou mais novo; rodar exige o Desktop Runtime 10 (ja incluso no SDK 10)
$dotnet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
function Test-Sdk {
    if (-not (Test-Path $dotnet)) { return $false }
    return [bool](& $dotnet --list-sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 10 })
}
function Test-Runtime {
    if (-not (Test-Path $dotnet)) { return $false }
    return [bool](& $dotnet --list-runtimes | Where-Object { $_ -match '^Microsoft\.WindowsDesktop\.App 10\.' })
}

if (-not (Test-Sdk)) {
    Write-Host 'Instalando o SDK do .NET 10 (winget)...'
    winget install --id Microsoft.DotNet.SDK.10 -e
    if (-not (Test-Sdk)) { throw 'Nao consegui instalar o SDK do .NET 10.' }
}
if (-not (Test-Runtime)) {
    Write-Host 'Instalando o .NET 10 Desktop Runtime (winget)...'
    winget install --id Microsoft.DotNet.DesktopRuntime.10 -e
    if (-not (Test-Runtime)) { throw 'Nao consegui instalar o .NET 10 Desktop Runtime.' }
}

Write-Host 'Compilando...'
New-Item -ItemType Directory -Force $dest | Out-Null
$exe = Join-Path $dest 'RecortarVideo.exe'
& $dotnet publish (Join-Path $PSScriptRoot 'RecortarVideo.csproj') -c Release -o $dest --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Falha na compilacao (feche o programa se estiver aberto).' }
[IO.File]::WriteAllText((Join-Path $dest 'ffmpeg.txt'), $ff, (New-Object Text.UTF8Encoding($false)))

Write-Host 'Adicionando ao menu do botao direito...'
foreach ($ext in '.mp4','.mkv','.mov','.avi','.webm','.wmv','.m4v','.ts','.mts','.m2ts','.flv','.mpg','.mpeg','.3gp') {
    $key = "HKCU:\Software\Classes\SystemFileAssociations\$ext\shell\RecortarVideo"
    New-Item -Path "$key\command" -Force | Out-Null
    Set-ItemProperty -Path $key -Name '(default)' -Value 'Recortar'
    Set-ItemProperty -Path $key -Name 'Icon' -Value "`"$exe`""
    Set-ItemProperty -Path "$key\command" -Name '(default)' -Value "`"$exe`" `"%1`""
}
Write-Host 'Pronto! Clique com o botao direito em um video > Mostrar mais opcoes > Recortar.' -ForegroundColor Green
