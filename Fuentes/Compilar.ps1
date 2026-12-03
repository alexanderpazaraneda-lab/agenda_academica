param([switch]$Publicado)

$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$options=@()
if($Publicado){$options+='/define:PUBLICADO'}
& $compiler @options /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll ("/out:"+ (Join-Path $PSScriptRoot '..\Academia.exe')) (Join-Path $PSScriptRoot 'Academia.cs') (Join-Path $PSScriptRoot 'Interfaz.cs') (Join-Path $PSScriptRoot 'Alertas.cs')
if($LASTEXITCODE){throw 'Falló la compilación.'}
