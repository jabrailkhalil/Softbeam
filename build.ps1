[CmdletBinding()]
param(
    [switch]$Test, [switch]$Package, [switch]$Artwork, [string]$OutputDirectory = 'dist',
    [switch]$SignUpdate, [switch]$RequireSignature, [string]$CertificateThumbprint,
    [ValidateSet('CurrentUser','LocalMachine')][string]$CertificateStore = 'CurrentUser',
    [string]$SignToolPath
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $sign = $RequireSignature -or ![string]::IsNullOrWhiteSpace($CertificateThumbprint)
    if ($SignUpdate) { & .\tools\SignUpdate.ps1 -Mode Check }
    if ($sign) {
        $signOptions = @{
            Thumbprint = $CertificateThumbprint
            Store = $CertificateStore
            SignToolPath = $SignToolPath
        }
        & .\tools\SignWindows.ps1 -Mode Check @signOptions
    }
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    if (!(Test-Path -LiteralPath $framework)) { $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
    $compiler = Join-Path $framework 'csc.exe'
    if (!(Test-Path -LiteralPath $compiler)) { throw 'Install Windows .NET Framework 4.8.' }
    foreach ($directory in @($OutputDirectory,'obj')) {
        New-Item -ItemType Directory -Force -Path $directory | Out-Null
    }
    function Invoke-SoftbeamCompiler([string[]]$Options) {
        & $compiler /nologo /noconfig /utf8output /warn:4 /warnaserror+ /optimize+ /codepage:65001 /langversion:5 /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll @Options
        if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
    }
    Invoke-SoftbeamCompiler @('/target:exe', '/out:obj\Icon.exe','tools\Icon.cs')
    & .\obj\Icon.exe 'obj\Softbeam.ico'
    if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed.' }
    $common = @('/platform:anycpu', '/win32manifest:src\app.manifest', '/win32icon:obj\Softbeam.ico',
        '/reference:System.Windows.Forms.dll','/reference:System.Xaml.dll','/reference:System.Xml.dll',
        '/reference:System.Net.Http.dll','/reference:System.Web.Extensions.dll','/reference:Microsoft.CSharp.dll',
        '/reference:System.IO.Compression.dll','/reference:System.Management.dll',
        "/reference:$framework\WPF\PresentationFramework.dll", "/reference:$framework\WPF\PresentationCore.dll",
        "/reference:$framework\WPF\WindowsBase.dll", '/resource:src\Theme.xaml,Softbeam.Theme',
        '/resource:obj\Softbeam.ico,Softbeam.Icon', '/resource:src\UpdateKey.txt,Softbeam.UpdateKey')
    $common += @(Get-ChildItem -LiteralPath 'src' -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
    $target = Join-Path $OutputDirectory 'Softbeam.exe'
    if (!$SignUpdate -and (Test-Path -LiteralPath "$target.sig")) {
        throw 'This directory contains a signed update. Choose another output directory or use -SignUpdate.'
    }
    Invoke-SoftbeamCompiler (@('/target:winexe',"/out:$target") + $common)
    if ($Test) {
        New-Item -ItemType Directory -Force -Path 'obj\update-fixture' | Out-Null
        Invoke-SoftbeamCompiler @('/target:exe','/out:obj\update-fixture\Softbeam.exe','tests\UpdateFixture.cs')
        Invoke-SoftbeamCompiler (@('/target:exe','/define:TEST','/out:obj\Checks.exe','/main:Softbeam.Checks','tests\Checks.cs','tests\BacklightChecks.cs') + $common)
        & .\obj\Checks.exe $target
        if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
    }
    if ($Artwork) {
        Invoke-SoftbeamCompiler (@('/target:exe','/out:obj\Artwork.exe','/main:Softbeam.Artwork','tools\Artwork.cs') + $common)
        & .\obj\Artwork.exe
        if ($LASTEXITCODE -ne 0) { throw 'Artwork rendering failed.' }
    }
    if ($sign) {
        & .\tools\SignWindows.ps1 -Mode Sign -File $target @signOptions
    }
    if ($SignUpdate) {
        & .\tools\SignUpdate.ps1 -Mode Sign -File $target
        & .\tools\SignUpdate.ps1 -Mode Verify -File $target
    }
    $binary = Get-Item -LiteralPath $target
    $version = $binary.VersionInfo.ProductVersion
    Write-Output ("Softbeam {0}  {1} bytes" -f $version, $binary.Length)
    if ($Package) {
        if ($sign) { & .\tools\SignWindows.ps1 -Mode Verify -File $target @signOptions }
        $items = @($binary.FullName, 'README.md', 'README.ru.md', 'docs')
        $assets = @($binary.FullName)
        if ($SignUpdate) {
            $items += "$target.sig"
            $assets += "$target.sig"
        }
        if (Test-Path -LiteralPath 'LICENSE') { $items += 'LICENSE' }
        $zip = Join-Path $OutputDirectory "Softbeam-Windows.zip"
        Compress-Archive -LiteralPath $items -DestinationPath $zip -Force
        $assets += $zip
        Get-FileHash -LiteralPath $assets -Algorithm SHA256 | ForEach-Object {
            '{0}  {1}' -f $_.Hash.ToLowerInvariant(), (Split-Path -Leaf $_.Path)
        } | Set-Content -LiteralPath (Join-Path $OutputDirectory 'SHA256SUMS.txt') -Encoding Ascii
    }
} finally {
    Pop-Location
}
