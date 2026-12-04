# (miglioria di Claude) Prepara il driver dei monitor virtuali (Virtual Display Driver, MIT, github.com/VirtualDrivers/Virtual-Display-Driver)
# durante l'installazione di IP-DESK-CTRL, come amministratore. Non crea nessun monitor: il primo lo crea
# «Aggiungi un monitor virtuale» dal visore. Passi: Visual C++ se manca, certificato del driver tra gli editori
# attendibili (preso dal catalogo firmato del driver stesso), pacchetto del driver nell'archivio dei driver di Windows.
param([string]$Dir = $PSScriptRoot)
$ErrorActionPreference = 'Continue'
$log = Join-Path $env:ProgramData 'IP-DESK-CTRL\vdd-installazione.log'
New-Item -ItemType Directory -Force (Split-Path $log) | Out-Null
function Log($t) { Add-Content -Path $log -Value ((Get-Date -Format 's') + ' ' + $t) }

$vc = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64' -ErrorAction SilentlyContinue
if (-not $vc -or $vc.Installed -ne 1) {
    $redist = Join-Path $Dir 'vc_redist.x64.exe'
    if (Test-Path $redist) { $p = Start-Process $redist -ArgumentList '/install','/quiet','/norestart' -Wait -PassThru; Log "Visual C++: $($p.ExitCode)" }
}

$cat = Join-Path $Dir 'VirtualDisplayDriver\mttvdd.cat'
if (Test-Path $cat) {
    $certs = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2Collection
    $certs.Import([System.IO.File]::ReadAllBytes($cat))
    $store = New-Object System.Security.Cryptography.X509Certificates.X509Store('TrustedPublisher', 'LocalMachine')
    $store.Open('ReadWrite')
    foreach ($c in $certs) { if ($c.Subject -notmatch 'Microsoft') { $store.Add($c); Log "certificato: $($c.Subject)" } }
    $store.Close()
}

$inf = Join-Path $Dir 'VirtualDisplayDriver\MttVDD.inf'
if (Test-Path $inf) { $o = & "$env:SystemRoot\System32\pnputil.exe" /add-driver $inf 2>&1; Log "pnputil: $o" }
