#requires -Version 5.1
[CmdletBinding(DefaultParameterSetName='Signed')]
param(
    [Parameter(Mandatory,ParameterSetName='Unsigned')][switch]$Unsigned,
    [Parameter(ParameterSetName='Signed')][string]$CertificateThumbprint,
    [Parameter(ParameterSetName='Signed')][ValidateSet('CurrentUser','LocalMachine')][string]$StoreLocation='CurrentUser',
    [Parameter(ParameterSetName='Signed')][uri]$TimestampUrl='http://timestamp.digicert.com',
    [Parameter(ParameterSetName='Signed')][string]$SignTool,
    [string]$OutputDirectory=(Join-Path $PSScriptRoot 'build\release')
)
$ErrorActionPreference='Stop'
if (!$Unsigned) {
    $thumb=($CertificateThumbprint -replace '\s','').ToUpperInvariant()
    if ($thumb -notmatch '^[0-9A-F]{40}$') { throw 'Supply -CertificateThumbprint for signing or explicitly select -Unsigned for a local package.' }
    $cert=Get-ChildItem -LiteralPath "Cert:\$StoreLocation\My" -CodeSigningCert |
        Where-Object { $_.Thumbprint -eq $thumb -and $_.HasPrivateKey -and $_.NotBefore -le (Get-Date) -and $_.NotAfter -gt (Get-Date) }
    if (!$cert) { throw 'No matching, current code signing certificate with a private key found.' }
    if (!$TimestampUrl.IsAbsoluteUri -or $TimestampUrl.Scheme -notin 'http','https') { throw 'Provide an HTTP(S) RFC 3161 timestamp URL.' }
    if (!$SignTool) {
        $SignTool=(Get-Command signtool.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1).Source
        if (!$SignTool) {
            $SignTool=(Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
                Sort-Object -Property FullName -Descending | Select-Object -First 1).FullName
        }
    }
    if (!$SignTool -or !(Test-Path -LiteralPath $SignTool -PathType Leaf)) { throw 'Install the Windows SDK signing tools or specify -SignTool.' }
}

& (Join-Path $PSScriptRoot 'build.ps1') -Test
$binary=Get-Item -LiteralPath (Join-Path $PSScriptRoot 'build\XingyuDesk.exe')
$v=$binary.VersionInfo
$version='{0}.{1}.{2}' -f $v.FileMajorPart,$v.FileMinorPart,$v.FileBuildPart
$baseName="XingyuDesk-$version"
$exeName="星屿桌面-$version.exe"
$zipName="$baseName-win-x64.zip"
$manifestName="$baseName-SHA256.txt"
$release=New-Item -ItemType Directory -Path $OutputDirectory -Force
foreach ($name in $zipName,$manifestName) {
    if (Test-Path -LiteralPath (Join-Path $release.FullName $name)) { throw "Output $name already exists. Choose another -OutputDirectory." }
}
$temp=Join-Path $PSScriptRoot ('build\package-'+[guid]::NewGuid().ToString('N'))
$stage=Join-Path $temp 'files'
$assets=Join-Path $stage 'assets'
New-Item -ItemType Directory -Path $assets -Force | Out-Null
$exe=Join-Path $stage $exeName
Copy-Item -LiteralPath $binary.FullName -Destination $exe
if (!$Unsigned) {
    $options=@('sign','/s','My','/sha1',$thumb,'/fd','SHA256','/tr',$TimestampUrl.AbsoluteUri,'/td','SHA256')
    if ($StoreLocation -eq 'LocalMachine') { $options+='/sm' }
    & $SignTool @options $exe
    if ($LASTEXITCODE -ne 0) { throw 'Code signing or timestamping failed.' }
    & $SignTool verify /pa /all /v $exe
    if ($LASTEXITCODE -ne 0) { throw 'Windows signature verification failed.' }
}
$signature=Get-AuthenticodeSignature -LiteralPath $exe
if ($Unsigned) {
    if ($signature.Status -ne 'NotSigned') { throw 'Unexpected signature in the unsigned build.' }
    $signing='此版本未进行数字签名。请核对随压缩包提供的 SHA-256 校验文件。'
} else {
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Thumbprint -ne $thumb -or !$signature.TimeStamperCertificate) {
        throw 'Signer or timestamp did not pass Authenticode verification.'
    }
    $signing='此版本已进行数字签名。可在程序属性的「数字签名」页查看签名信息。'
}
# Stage an explicit allowlist. Never archive the repository, preview profiles or user data.
$guideAssets=@('home-2.0.0.png','games.png','settings-2.0.0.png','effects.png','dock.gif','scenes.gif','island.png','island-themes.png','island-size.png','island-settings.png','island-v2-overview.png','island-v2-devices.png','island-v2-players.png','obsidian-home.png','garden-home.png','wings-home.png','launch.gif','launch.png','audio.png','appearance.png','dock-groups.png','dock-folder.png')
$guideAssets+=@('widgets-overview.png','widgets-calendar.png','widgets-editor.png','widgets-weather.png')
foreach ($name in $guideAssets) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "docs\$name") -Destination $assets
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'src\Mark.png') -Destination $assets
$html=Get-Content -LiteralPath (Join-Path $PSScriptRoot "docs\guide-$version.html") -Encoding UTF8 -Raw
if (!$html.Contains($exeName) -or !$html.Contains('<!--signature-->')) { throw 'Check the guide version and signature marker.' }
$html=$html.Replace('../src/Mark.png','Mark.png').Replace('src="','src="assets/').Replace('<!--signature-->',$signing)
foreach ($ref in [regex]::Matches($html,'src="([^"]+)"')) {
    if (!(Test-Path -LiteralPath (Join-Path $stage $ref.Groups[1].Value) -PathType Leaf)) { throw 'Missing guide resource.' }
}
$utf8=New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText((Join-Path $stage '使用指南.html'),$html,$utf8)
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=Join-Path $temp $zipName
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$zip,[IO.Compression.CompressionLevel]::Optimal,$false,[Text.Encoding]::UTF8)
$check=Join-Path $temp 'verify'
[IO.Compression.ZipFile]::ExtractToDirectory($zip,$check,[Text.Encoding]::UTF8)
$files=Get-ChildItem -LiteralPath $stage -File -Recurse
if ($files.Count -ne ($guideAssets.Count+3) -or @(Get-ChildItem -LiteralPath $check -File -Recurse).Count -ne $files.Count) { throw 'Unexpected package contents.' }
foreach ($entry in $files) {
    $expanded=Join-Path $check $entry.FullName.Substring($stage.Length+1)
    if ((Get-FileHash -LiteralPath $expanded -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $entry.FullName -Algorithm SHA256).Hash) {
        throw "Archive mismatch for $($entry.Name)."
    }
}
$sums=foreach ($path in $zip,$exe) {
    '{0}  {1}' -f (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant(),[IO.Path]::GetFileName($path)
}
[IO.File]::WriteAllLines((Join-Path $temp $manifestName),[string[]]$sums,$utf8)
foreach ($name in $zipName,$manifestName) {
    [IO.File]::Copy((Join-Path $temp $name),(Join-Path $release.FullName $name),$false)
}
Write-Output "Authenticode $($signature.Status)"
Write-Output $sums
