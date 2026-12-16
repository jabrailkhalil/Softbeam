# Windows release signing

Softbeam 1.1.1 was released without a Windows publisher signature. An SHA-256 match confirms that two files have identical contents. Windows checks the publisher through Authenticode separately. A new signed file may still have limited [SmartScreen reputation](https://learn.microsoft.com/windows/apps/package-and-deploy/smartscreen-reputation).

## Softbeam update key

The Windows app pins the public key in `src\UpdateKey.txt`. A release build can create a detached ECDSA P-256 signature over the SHA-256 digest of the final `Softbeam.exe`. The 64-byte signature uses fixed-width `r || s` encoding. This lets a previously trusted copy of Softbeam authenticate an update independently of GitHub. It does not establish a Windows publisher identity or protect the initial download.

Run the following as the Windows user who owns the release key. Verify mode works with the public key alone.

```powershell
.\tools\SignUpdate.ps1 -Mode Check
.\build.ps1 -Test -Package -SignUpdate -OutputDirectory obj\windows-release
.\tools\SignUpdate.ps1 -Mode Verify -File obj\windows-release\Softbeam.exe
```

For a release, keep `Softbeam.exe`, `Softbeam.exe.sig`, `Softbeam-Windows.zip` and `SHA256SUMS.txt` together. The ZIP also contains a copy of the signature. GitHub needs the separate `Softbeam.exe.sig` asset for the update check. A normal build without `-SignUpdate` does not use a private key. The build never publishes files.

The release key `Softbeam.Release.Windows.v1` lives in the current user's Windows CNG software key storage provider. Its export policy is disabled. The repository contains only its public key. Keep the Windows account and signing computer secure. Before retiring that profile or reinstalling Windows, plan a key transition while the current key can still sign an update containing the next public key. Losing the private key requires users to install a new trusted build manually. The one-time `.\tools\SignUpdate.ps1 -Mode Init` operation refuses to replace an existing pin.

## Building with a publisher certificate

Use an identity issued for code signing by a certificate authority trusted on the target Windows computers. Install the Windows SDK Signing Tools and the issuer’s token software if needed. Keep the private key in its provider. The build only takes a public certificate thumbprint.

```powershell
Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
    Select-Object Subject, Issuer, NotAfter, HasPrivateKey, Thumbprint
```

Choose the intended publisher explicitly and use a fresh output directory for each release.

```powershell
$thumbprint = Read-Host 'Public certificate thumbprint'
.\tools\SignWindows.ps1 -Mode Check -Thumbprint $thumbprint
.\build.ps1 -Test -Package -OutputDirectory obj\release-signed -SignUpdate -RequireSignature -CertificateThumbprint $thumbprint
.\tools\SignWindows.ps1 -Mode Verify -Thumbprint $thumbprint -File obj\release-signed\Softbeam.exe
```

Use `-CertificateStore LocalMachine` for a machine-store certificate and `-Store LocalMachine` on the check command. Use `-SignToolPath` for a Windows SDK installed outside the standard location. The signing tool checks its own Microsoft signature before use.

The build checks the certificate before compiling, runs tests, signs `Softbeam.exe` with SHA-256 and an RFC 3161 timestamp, verifies the embedded signature with [SignTool](https://learn.microsoft.com/windows/win32/seccrypto/using-signtool-to-sign-a-file), then generates the detached Softbeam signature, ZIP and checksums. A failed signing check stops that build. Publish only the files from the successful build, unchanged. No command in this procedure publishes a release or changes the Windows trust store.

## Updates

Only a newer stable release from `jabrailkhalil/Softbeam` is eligible. GitHub’s release metadata supplies the size and SHA-256 for each asset. Softbeam checks the small signature file against that metadata, then verifies the EXE digest with the public key embedded in the running app. If the signature is absent or invalid, installation is disabled. The in-app installer accepts the verified EXE or the verified Windows ZIP containing exactly one matching root EXE. The ZIP is read in memory. Other archive files are never installed.

After confirmation, Softbeam passes the candidate to Windows Attachment Services, checks its product, version, digest and publisher, then replaces the running executable and keeps the previous file as a backup. A trusted installed signature requires a trusted update with the same certificate subject. Plan for a manual transition if the publisher changes. If Windows blocks installation, review the warning and the official release details.

To restore the previous version, quit Softbeam, keep the current file separately and rename the trusted backup to the original EXE name. Settings are kept separately in `%LOCALAPPDATA%\Softbeam\settings.ini`.
