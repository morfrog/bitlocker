<#
.SYNOPSIS
Builds the app and service, signs them if given a certificate, and makes the MSI.
.PARAMETER Certificate
The thumbprint of a code signing certificate in your Windows certificate store. Without one, nothing is signed.
.PARAMETER TimestampServer
Records when the files were signed, so they stay valid after the certificate expires. Needs the internet.
#>
param(
	[string]$Certificate,
	[string]$TimestampServer
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$output = Join-Path $PSScriptRoot 'bin'
$stage = Join-Path $PSScriptRoot 'obj\files'

function Invoke-Checked([scriptblock]$command) {
	& $command
	if ($LASTEXITCODE -ne 0) { throw "Failed with exit code $LASTEXITCODE." }
}

$signer = $null
if ($Certificate) {
	$signer = Get-ChildItem Cert:\CurrentUser\My, Cert:\LocalMachine\My -CodeSigningCert |
		Where-Object { $_.Thumbprint -eq $Certificate -and $_.HasPrivateKey } | Select-Object -First 1
	if (-not $signer) { throw "There is no code signing certificate with the thumbprint $Certificate." }
	if ($signer.NotAfter -lt (Get-Date)) { throw "That certificate expired on $($signer.NotAfter.ToString('d MMMM yyyy'))." }
}

function Add-Signature([string]$path) {
	$options = @{ FilePath = $path; Certificate = $signer; HashAlgorithm = 'SHA256'; IncludeChain = 'NotRoot' }
	if ($TimestampServer) { $options.TimestampServer = $TimestampServer }
	$result = Set-AuthenticodeSignature @options
	# A certificate this PC doesn't trust still signs, but reports UnknownError.
	if (-not $result.SignerCertificate -or $result.Status -notin 'Valid', 'UnknownError') { throw "Couldn't sign ${path}: $($result.StatusMessage)" }
	if ($result.Status -ne 'Valid') { Write-Warning "$(Split-Path $path -Leaf) is signed, but Windows doesn't trust it: $($result.StatusMessage)" }
}

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = & $vswhere -latest -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if (-not $msbuild) { throw 'Visual Studio with MSBuild is needed.' }

foreach ($project in 'bitlocker\Bitlocker.csproj', 'bitlocker.service\bitlocker.service.csproj') {
	Invoke-Checked { & $msbuild (Join-Path $root $project) -restore -t:Rebuild -p:Configuration=Release -v:q -nologo }
}

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory $stage | Out-Null
Copy-Item (Join-Path $root 'bitlocker\bin\Release\*') $stage -Include *.exe, *.dll, *.config
Copy-Item (Join-Path $root 'bitlocker.service\bin\Release\net48\BitlockerService.exe*') $stage
if ($signer) { Get-ChildItem $stage -Include *.exe, *.dll -Recurse | ForEach-Object { Add-Signature $_.FullName } }

Push-Location $PSScriptRoot
try {
	Invoke-Checked { dotnet build installer.wixproj -c Release -v:q -nologo "-p:Files=$stage" -o $output }
}
finally {
	Pop-Location
}
$msi = Join-Path $output 'BitLockerManager.msi'
if ($signer) { Add-Signature $msi } else { Write-Warning 'Not signed, as no certificate was given. Windows will show an unknown publisher.' }
Write-Output $msi
