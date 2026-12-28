param([Parameter(Mandatory)][string[]]$Files)
$ErrorActionPreference = 'Stop'
$thumbprint = if ($env:WAKEBYTE_SIGNING_THUMBPRINT) { $env:WAKEBYTE_SIGNING_THUMBPRINT } else { '04219B0D64BF087A9B8A39E5A0734832DD7A2C41' }
$certificate = Get-Item "Cert:\CurrentUser\My\$thumbprint"
if (-not $certificate.HasPrivateKey -or $certificate.NotAfter -lt (Get-Date)) { throw 'A valid local signing certificate is required.' }
foreach ($file in $Files) {
    $signature = Set-AuthenticodeSignature -FilePath $file -Certificate $certificate -HashAlgorithm SHA256
    if ($signature.Status -ne 'Valid') { throw "Invalid signature: $file" }
}
