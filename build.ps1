param([switch]$Test, [switch]$VerifyRelease, [switch]$Package)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $fx = "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
    if (!(Test-Path "$fx\csc.exe")) { $fx = "$env:SystemRoot\Microsoft.NET\Framework\v4.0.30319" }
    if (!(Test-Path "assets\app.ico")) {
        & powershell.exe -NoProfile -Sta -ExecutionPolicy Bypass -File "$PSScriptRoot\src\icon.ps1"
        if ($LASTEXITCODE) { throw 'Icon rendering failed' }
    }
    $options = @('/nologo','/optimize+','/platform:anycpu','/codepage:65001',
        '/win32manifest:src\app.manifest','/win32icon:assets\app.ico',
        '/resource:src\Styles.xaml,Styles.xaml','/resource:assets\app.ico,app.ico',
        '/resource:assets\update-key.xml,update-key.xml',
        '/r:System.Net.Http.dll','/r:System.Web.Extensions.dll',
        '/r:System.Xaml.dll',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll",
        "/r:$fx\WPF\PresentationFramework.dll")
    $options += '/resource:assets\repository.txt,repository.txt'
    foreach ($wall in Get-ChildItem assets -Filter '*.jpg') {
        $options += "/resource:$($wall.FullName),$($wall.Name)"
    }
    if ($VerifyRelease) {
        $null = New-Item dist -ItemType Directory -Force
        $options += '/target:exe','/define:VERIFY_RELEASE','/out:dist\ReleaseProbe.exe'
    } elseif ($Test) {
        $options += '/target:exe','/define:TEST','/out:IMM.Tests.exe'
    } elseif ($Package) {
        $null = New-Item dist -ItemType Directory -Force
        $options += '/target:winexe','/out:dist\IMM-Lock.exe'
    } else {
        $options += '/target:winexe','/out:IMM Lock.exe'
    }
    & "$fx\csc.exe" @options src\*.cs
    if ($LASTEXITCODE) { throw 'Build failed' }
    if ($VerifyRelease) {
        & '.\dist\ReleaseProbe.exe'
        if ($LASTEXITCODE) { throw 'Release verification failed' }
        if ((Get-FileHash 'dist\ReleaseProbe.exe').Hash -ne (Get-FileHash 'dist\IMM-Lock.exe').Hash) {
            throw 'Downloaded release does not match local package'
        }
        Write-Host 'Release matches the local package.'
        Remove-Item -LiteralPath 'dist\ReleaseProbe.exe','dist\ReleaseProbe.exe.previous'
    } elseif ($Test) {
        & '.\IMM.Tests.exe'
        if ($LASTEXITCODE) { throw 'Tests failed' }
        Remove-Item -LiteralPath 'IMM.Tests.exe.previous'
    }
} finally { Pop-Location }
