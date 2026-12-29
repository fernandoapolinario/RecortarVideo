$ErrorActionPreference = 'Stop'
$dest = Join-Path $env:LOCALAPPDATA 'RecortarVideo'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path "$fw\csc.exe")) { $fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }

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

Write-Host 'Compilando...'
New-Item -ItemType Directory -Force $dest | Out-Null
$exe = Join-Path $dest 'RecortarVideo.exe'
& "$fw\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 "/out:$exe" `
    "/win32icon:$(Join-Path $PSScriptRoot 'icone.ico')" `
    "/r:$fw\WPF\PresentationFramework.dll" "/r:$fw\WPF\PresentationCore.dll" `
    "/r:$fw\WPF\WindowsBase.dll" "/r:$fw\System.Xaml.dll" `
    (Join-Path $PSScriptRoot 'RecortarVideo.cs') (Join-Path $PSScriptRoot 'Upscaler.cs')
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
