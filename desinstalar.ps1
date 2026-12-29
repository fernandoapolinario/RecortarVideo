foreach ($ext in '.mp4','.mkv','.mov','.avi','.webm','.wmv','.m4v','.ts','.mts','.m2ts','.flv','.mpg','.mpeg','.3gp') {
    Remove-Item "HKCU:\Software\Classes\SystemFileAssociations\$ext\shell\RecortarVideo" -Recurse -Force -ErrorAction SilentlyContinue
}
Remove-Item (Join-Path $env:LOCALAPPDATA 'RecortarVideo') -Recurse -Force -ErrorAction SilentlyContinue
Write-Host 'Removido.'
