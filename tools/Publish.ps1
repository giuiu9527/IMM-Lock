param([switch]$Publish, [string]$Notes)
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $repo = [IO.File]::ReadAllText((Resolve-Path 'assets\repository.txt')).Trim()
    if ($repo -notmatch '^[\w-]+/[\w.-]+$') { throw 'Invalid repository' }
    if ($Publish) {
        if (!$Notes -or !(Test-Path -LiteralPath $Notes -PathType Leaf)) { throw 'Supply -Notes with the changelog path.' }
        $null = Get-Command git,gh
        $commit = git rev-parse HEAD
        if ($LASTEXITCODE) { throw 'Cannot determine the current commit.' }
        $changes = git status --porcelain
        if ($LASTEXITCODE -or $changes) { throw 'Commit or remove uncommitted changes before publishing.' }
        $remote = gh api "repos/$repo/commits/main" --jq .sha
        if ($LASTEXITCODE -or $remote -ne $commit) { throw 'Push the intended commit to main first.' }
    }
    & .\build.ps1 -Package
    $file = (Resolve-Path 'dist\IMM-Lock.exe').Path
    $version = [version]([Diagnostics.FileVersionInfo]::GetVersionInfo($file).FileVersion)
    $tag = 'v' + $version.ToString(3)
    $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
    $payload = [Text.Encoding]::UTF8.GetBytes("$repo`n$tag`n$hash")
    Add-Type -AssemblyName System.Security
    $private = Join-Path $env:LOCALAPPDATA 'IMMLock-Publishing\signing-key.dpapi'
    $bytes = [Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($private), $null, 'CurrentUser')
    $rsa = [Security.Cryptography.RSACryptoServiceProvider]::new()
    $rsa.PersistKeyInCsp = $false
    try {
        $rsa.FromXmlString([Text.Encoding]::UTF8.GetString($bytes))
        $pub = [IO.File]::ReadAllText((Resolve-Path 'assets\update-key.xml')).Trim()
        if ($pub -cne $rsa.ToXmlString($false)) { throw 'Signing key does not match public key.' }
        $signature = $rsa.SignData($payload, 'SHA256')
        if (!$rsa.VerifyData($payload, 'SHA256', $signature)) { throw 'Signature verification failed.' }
        [IO.File]::WriteAllBytes("$file.sig", $signature)
    } finally {
        [Array]::Clear($bytes, 0, $bytes.Length)
        $rsa.Dispose()
    }
    Write-Host "$repo $tag SHA256: $hash"
    if ($Publish) {
        gh release create $tag $file "$file.sig" --repo $repo --target $commit --title "IMM Lock $tag" --notes-file $Notes --latest
        if ($LASTEXITCODE) { throw 'GitHub release failed.' }
    }
} finally { Pop-Location }
