param([switch]$Preview)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
 $fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
 $compiler = "$fx\csc.exe"
 if (!(Test-Path '.\FlowCopy.ico')) {
   & $compiler /nologo /target:exe /out:IconBuilder.exe Icon.cs
   if($LASTEXITCODE){throw 'Icon compilation failed'}
   & .\IconBuilder.exe
 }
 $opts = @('/nologo','/optimize+', '/platform:x64', '/win32icon:FlowCopy.ico','/resource:Window.xaml,Window.xaml',"/reference:$fx\WPF\WindowsBase.dll","/reference:$fx\WPF\PresentationFramework.dll","/reference:$fx\WPF\PresentationCore.dll","/reference:$fx\System.Xaml.dll")
 if ($Preview) { $opts += @('/define:PREVIEW','/target:exe','/out:Preview.exe') }
 else { $opts += @('/target:winexe','/out:FlowCopy.exe') }
 $assembly = if ($Preview) { 'Preview' } else { 'FlowCopy' }
 $resource = "$assembly.g.resources"
 $writer = New-Object System.Resources.ResourceWriter -ArgumentList (Join-Path $PSScriptRoot $resource)
 try {
    foreach ($face in 'Light','Regular','Medium','SemiBold','Bold') {
       $file = "fonts/HindSiliguri-$face.ttf"
       $writer.AddResource($file.ToLowerInvariant(), [IO.File]::OpenRead((Join-Path $PSScriptRoot $file)), $true)
    }
 } finally { $writer.Dispose() }
 & $compiler @opts "/resource:$resource,$resource" /resource:fonts/OFL.txt,HindSiliguri.OFL.txt /codepage:65001 /win32manifest:app.manifest Engine.cs Explorer.cs App.cs
 if($LASTEXITCODE){throw 'Compilation failed'}
 if($Preview){ & .\Preview.exe; if($LASTEXITCODE){throw 'Preview failed'} }
} finally { Pop-Location }
