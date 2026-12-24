# Run once on the release machine. Never put the private key in this checkout.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Security
$dir = Join-Path $env:LOCALAPPDATA 'IMMLock-Publishing'
$private = Join-Path $dir 'signing-key.dpapi'
$public = Join-Path $PSScriptRoot '..\assets\update-key.xml'
if ((Test-Path $private) -or (Test-Path $public)) {
    throw 'Refusing to overwrite an existing signing key.'
}
$null = New-Item $dir -ItemType Directory -Force
$rsa = [Security.Cryptography.RSACryptoServiceProvider]::new(3072)
$rsa.PersistKeyInCsp = $false
try {
    $data = [Text.Encoding]::UTF8.GetBytes($rsa.ToXmlString($true))
    $encrypted = [Security.Cryptography.ProtectedData]::Protect($data, $null, 'CurrentUser')
    [IO.File]::WriteAllBytes($private, $encrypted)
    [IO.File]::WriteAllText($public, $rsa.ToXmlString($false))
    Write-Host "Created public verification key. Private key protected by Windows DPAPI in $dir"
} finally {
    if ($data) { [Array]::Clear($data, 0, $data.Length) }
    $rsa.Dispose()
}
