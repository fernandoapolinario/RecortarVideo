$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = 'Tls12'
$dest = Join-Path $env:LOCALAPPDATA 'RecortarVideo\upscale'
$url = 'https://github.com/xinntao/Real-ESRGAN/releases/download/v0.2.5.0/realesrgan-ncnn-vulkan-20220424-windows.zip'
Write-Host 'Baixando o Real-ESRGAN do GitHub oficial do projeto:'
Write-Host "  $url"
$zip = Join-Path $env:TEMP 'realesrgan-ncnn-vulkan.zip'
Invoke-WebRequest $url -OutFile $zip -UseBasicParsing
$hash = 'abc02804e17982a3be33675e4d471e91ea374e65b70167abc09e31acb412802d'
if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $hash) { Remove-Item $zip; throw 'O arquivo baixado e diferente do que foi testado. Instalacao cancelada.' }
if (Test-Path $dest) { Remove-Item $dest -Recurse -Force }
Expand-Archive $zip $dest -Force
Remove-Item $zip
$exe = Get-ChildItem $dest -Recurse -Filter 'realesrgan-ncnn-vulkan.exe' | Select-Object -First 1
if (-not $exe) { throw 'O pacote baixado nao tem o programa esperado.' }
if ($exe.DirectoryName -ne $dest) { Get-ChildItem $exe.DirectoryName | Move-Item -Destination $dest }
foreach ($m in 'realesr-animevideov3-x2','realesr-animevideov3-x4','realesrgan-x4plus') {
    if (-not (Test-Path "$dest\models\$m.bin")) { throw "Faltou o modelo $m no pacote." }
}
Write-Host 'Pronto! Abra um video em Recortar e escolha o Upscale por IA.' -ForegroundColor Green
