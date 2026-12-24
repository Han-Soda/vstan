# Builds bin\Vstan.exe, or bin\Check.exe with the automated checks when -QA is given.
# Needs a .NET SDK 8 or newer (for the C# compiler) and a Windows 10/11 SDK (for Windows.winmd). Nothing is downloaded.
param([switch]$QA)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
function Newest($pattern,$depth){
  Get-ChildItem $pattern -ErrorAction SilentlyContinue |
    Sort-Object { $v=$_.FullName.Split('\')[$depth] -replace '-.*','';[version]$v } -Descending | Select-Object -First 1 -ExpandProperty FullName
}
$dotnet=(Get-Command dotnet -ErrorAction SilentlyContinue).Source
if(!$dotnet){throw 'The .NET SDK is not installed: https://dotnet.microsoft.com/download'}
$csc=Newest "$(Split-Path $dotnet)\sdk\*\Roslyn\bincore\csc.dll" -4
$meta=Newest "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\10.0.*\Windows.winmd" -2
if(!$csc){throw 'No C# compiler found. Install the .NET SDK 8 or newer, not only the runtime.'}
if(!$meta){throw 'Windows.winmd not found. Install the Windows 10/11 SDK.'}

$refs='mscorlib','System','System.Core','System.Xml','System.Runtime.Serialization','System.Runtime.WindowsRuntime','System.Drawing','System.Windows.Forms',
  'System.Web.Extensions','System.Xaml','System.IO.Compression','System.Security','Microsoft.CSharp','WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase' |
  ForEach-Object { "/r:$fx\$_.dll" }
$refs+="/r:$meta","/r:$root\webview2\Microsoft.Web.WebView2.Core.dll"
foreach($n in 'System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Collections','System.Threading.Tasks','System.IO'){
  $refs+="/r:$((Get-Item "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\$n\*\$n.dll" | Select-Object -First 1).FullName)"
}
# Everything the program needs travels inside the EXE: the pose model, languages, and the WebView2 library with its loader.
$res=@(Get-ChildItem -LiteralPath "$root\assets","$root\webview2" -File | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
$res+="/resource:$root\LICENSE,LICENSE"
$res+=Get-ChildItem -LiteralPath "$root\assets\lang" -Filter '*.json' | ForEach-Object { "/resource:$($_.FullName),lang.$($_.Name)" }
$src=Get-ChildItem -LiteralPath "$root\src" -Filter '*.cs' | ForEach-Object { $_.FullName }

New-Item -ItemType Directory -Force -Path "$root\bin" | Out-Null
$opt='/noconfig','/nostdlib','/nologo','/langversion:latest','/codepage:65001','/deterministic+','/optimize+','/platform:x64','/warn:4',
  "/win32icon:$root\assets\app.ico","/win32manifest:$root\src\app.manifest"
if($QA){$out="$root\bin\Check.exe";$opt+='/define:QA','/target:exe'}else{$out="$root\bin\Vstan.exe";$opt+='/target:winexe'}
& $dotnet $csc @opt "/out:$out" @refs @res @src
if($LASTEXITCODE -ne 0){throw "The compiler failed ($LASTEXITCODE)"}
Get-Item -LiteralPath $out | Select-Object Name,Length
