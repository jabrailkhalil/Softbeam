[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][ValidateSet('Init','Check','Sign','Verify')][string]$Mode,
    [string]$File
)
$ErrorActionPreference = 'Stop'
$name = 'Softbeam.Release.Windows.v1'
$provider = [Security.Cryptography.CngProvider]::MicrosoftSoftwareKeyStorageProvider
$format = [Security.Cryptography.CngKeyBlobFormat]::EccPublicBlob
$publicPath = Join-Path $PSScriptRoot '..\src\UpdateKey.txt'
$key = $null
$ecdsa = $null
$sha = $null
$stream = $null
try {
    if ($Mode -eq 'Verify') {
        $pin = [Convert]::FromBase64String([IO.File]::ReadAllText($publicPath))
        $key = [Security.Cryptography.CngKey]::Import($pin,$format,$provider)
    } else {
        if ([Security.Cryptography.CngKey]::Exists($name,$provider)) {
            $key = [Security.Cryptography.CngKey]::Open($name,$provider)
        } elseif ($Mode -eq 'Init' -and !(Test-Path -LiteralPath $publicPath)) {
            $options = [Security.Cryptography.CngKeyCreationParameters]::new()
            $options.Provider = $provider
            $options.ExportPolicy = [Security.Cryptography.CngExportPolicies]::None
            $options.KeyUsage = [Security.Cryptography.CngKeyUsages]::Signing
            $key = [Security.Cryptography.CngKey]::Create([Security.Cryptography.CngAlgorithm]::ECDsaP256,$name,$options)
        } else {
            throw 'The Softbeam update key is unavailable for this Windows user. No key was replaced.'
        }
        if ($key.ExportPolicy -ne [Security.Cryptography.CngExportPolicies]::None -or
            $key.IsMachineKey -or $key.KeySize -ne 256 -or $key.AlgorithmGroup -ne [Security.Cryptography.CngAlgorithmGroup]::ECDsa) {
            throw 'Expected a non-exportable per-user ECDSA P-256 key.'
        }
        $encoded = [Convert]::ToBase64String($key.Export($format))
        if ($Mode -eq 'Init' -and !(Test-Path -LiteralPath $publicPath)) {
            $writer = [IO.File]::Open($publicPath,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write)
            try {
                $bytes = [Text.Encoding]::ASCII.GetBytes($encoded+[Environment]::NewLine)
                $writer.Write($bytes,0,$bytes.Length)
            } finally { $writer.Dispose() }
        }
        if ([IO.File]::ReadAllText($publicPath).Trim() -cne $encoded) { throw 'The public key in the source tree does not match the signing key.' }
        if ($Mode -in 'Init','Check') { Write-Output 'Softbeam update key and public pin match.'; return }
    }
    $binary = Get-Item -LiteralPath $File
    if ($binary.Name -ine 'Softbeam.exe' -or $binary.VersionInfo.ProductName -cne 'Softbeam' -or
        $binary.VersionInfo.OriginalFilename -cne 'Softbeam.exe' -or $binary.Length -gt 32MB -or
        ($binary.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'Expected the compiled Softbeam.exe.'
    }
    $stream = [IO.File]::OpenRead($binary.FullName)
    $sha = [Security.Cryptography.SHA256]::Create()
    $hash = $sha.ComputeHash($stream)
    $ecdsa = [Security.Cryptography.ECDsaCng]::new($key)
    $signaturePath = $binary.FullName + '.sig'
    if ($Mode -eq 'Sign') {
        $proof = $ecdsa.SignHash($hash)
        if ($proof.Length -ne 64 -or !$ecdsa.VerifyHash($hash,$proof)) { throw 'Could not sign the update.' }
        if ((Test-Path -LiteralPath $signaturePath) -and ((Get-Item -LiteralPath $signaturePath).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Refusing to overwrite a link.'
        }
        [IO.File]::WriteAllBytes($signaturePath,$proof)
    }
    if ((Get-Item -LiteralPath $signaturePath).Length -ne 64 -or !$ecdsa.VerifyHash($hash,[IO.File]::ReadAllBytes($signaturePath))) {
        throw 'Invalid Softbeam update signature.'
    }
    Write-Output 'Verified Softbeam update signature (ECDSA P-256, SHA-256).'
} finally {
    foreach ($item in @($stream,$sha,$ecdsa,$key)) { if ($null -ne $item) { $item.Dispose() } }
}
