[CmdletBinding()]
param([switch]$Test, [switch]$Package, [switch]$Artwork, [string]$OutputDirectory = 'dist')
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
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
        "/reference:$framework\WPF\PresentationFramework.dll", "/reference:$framework\WPF\PresentationCore.dll",
        "/reference:$framework\WPF\WindowsBase.dll", '/resource:src\Theme.xaml,Softbeam.Theme',
        '/resource:obj\Softbeam.ico,Softbeam.Icon')
    $common += @(Get-ChildItem -LiteralPath 'src' -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
    $target = Join-Path $OutputDirectory 'Softbeam.exe'
    Invoke-SoftbeamCompiler (@('/target:winexe',"/out:$target") + $common)
    if ($Test) {
        Invoke-SoftbeamCompiler (@('/target:exe','/define:TEST','/out:obj\Checks.exe','/main:Softbeam.Checks','tests\Checks.cs') + $common)
        & .\obj\Checks.exe
        if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
    }
    if ($Artwork) {
        Invoke-SoftbeamCompiler (@('/target:exe','/out:obj\Artwork.exe','/main:Softbeam.Artwork','tools\Artwork.cs') + $common)
        & .\obj\Artwork.exe
        if ($LASTEXITCODE -ne 0) { throw 'Artwork rendering failed.' }
    }
    $binary = Get-Item -LiteralPath $target
    $version = $binary.VersionInfo.ProductVersion
    Write-Output ("Softbeam {0}  {1} bytes" -f $version, $binary.Length)
    if ($Package) {
        $items = @($binary.FullName, 'README.md', 'README.ru.md', 'docs')
        if (Test-Path -LiteralPath 'LICENSE') { $items += 'LICENSE' }
        $zip = Join-Path $OutputDirectory "Softbeam-Windows.zip"
        Compress-Archive -LiteralPath $items -DestinationPath $zip -Force
        Get-FileHash -LiteralPath @($binary.FullName, $zip) -Algorithm SHA256 | ForEach-Object {
            '{0}  {1}' -f $_.Hash.ToLowerInvariant(), (Split-Path -Leaf $_.Path)
        } | Set-Content -LiteralPath (Join-Path $OutputDirectory 'SHA256SUMS.txt') -Encoding Ascii
    }
} finally {
    Pop-Location
}
