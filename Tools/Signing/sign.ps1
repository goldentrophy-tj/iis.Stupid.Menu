param([switch]$Keygen, [int]$Serial, [string[]]$Domains, [string]$Key = "$env:USERPROFILE/.iimenu/cloudpatch_private.xml")

if ($Keygen) {
    if (Test-Path $Key) { throw "Key already exists at $Key" }
    New-Item -ItemType Directory -Force (Split-Path $Key) | Out-Null
    $rsa = [System.Security.Cryptography.RSA]::Create(3072)
    $rsa.ToXmlString($true) | Set-Content -NoNewline $Key
    $rsa.ToXmlString($false)
    return
}

if ($Domains) {
    $Domains = @($Domains -split ",")
    $rsa = [System.Security.Cryptography.RSA]::Create()
    $rsa.FromXmlString((Get-Content -Raw $Key))
    $json = [Text.Encoding]::UTF8.GetBytes((@{ serial = $Serial; domains = $Domains } | ConvertTo-Json -Compress))
    $sig = $rsa.SignData($json, [System.Security.Cryptography.HashAlgorithmName]::SHA256, [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
    [Convert]::ToBase64String($json) + "." + [Convert]::ToBase64String($sig)
    return
}
