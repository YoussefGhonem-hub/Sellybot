# Builds the site and publishes it to SmarterASP with Web Deploy.
# Used by GitHub Actions (push to the "uat" branch) and by deploy.ps1 on your PC.
# Everything comes from environment variables, so no secret is ever stored in the repository:
#   WEBDEPLOY_SERVER   e.g. winXXXX.site4now.net
#   WEBDEPLOY_SITE     e.g. abc123-001-site1
#   WEBDEPLOY_USER     e.g. abc123-001
#   WEBDEPLOY_PASSWORD
#   DB_SERVER, DB_NAME, DB_USER, DB_PASSWORD
#   ANTHROPIC_API_KEY, AUTH_SECRET, ADMIN_SIGNUP_CODE
# Options: -DryRun builds and prepares everything but does not upload.
param([switch]$DryRun, [switch]$SkipBuild)
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$inCI = $env:GITHUB_ACTIONS -eq "true"

function Say($t, $c = "Gray") { Write-Host $t -ForegroundColor $c }
function Fail($t) { if ($inCI) { Write-Host "::error::$t" } else { Write-Host "X $t" -ForegroundColor Red }; exit 1 }
function Xml($s) { [Security.SecurityElement]::Escape($s) }
function CsValue($v) { if ($v -match '[;"''=]' -or $v -ne $v.Trim()) { return '"' + $v.Replace('"', '""') + '"' } return $v }

# ---- 1) settings ----
$names = "WEBDEPLOY_SERVER", "WEBDEPLOY_SITE", "WEBDEPLOY_USER", "WEBDEPLOY_PASSWORD", "DB_SERVER", "DB_NAME", "DB_USER", "DB_PASSWORD", "ANTHROPIC_API_KEY", "AUTH_SECRET", "ADMIN_SIGNUP_CODE"
$cfg = @{}
$missing = @()
foreach ($n in $names) {
  $v = [Environment]::GetEnvironmentVariable($n)
  if ($v) { $v = ($v -replace '[\x00-\x1F\x7F]', '').Trim() }   # e.g. a Ctrl+V typed into a hidden prompt (0x16) crashes Web Deploy
  if ([string]::IsNullOrWhiteSpace($v)) { $missing += $n } else { $cfg[$n] = $v }
}
if ($DryRun) { foreach ($n in $missing) { $cfg[$n] = ("dry-run-" + $n.ToLower()).PadRight(40, "x") }; $missing = @() }
if ($missing.Count -gt 0) {
  if ($inCI) { Write-Host "::warning::Deploy skipped: these GitHub secrets are not set yet: $($missing -join ', '). Add them in the repository Settings > Secrets and variables > Actions (or run deploy/set-github-secrets.ps1)."; exit 0 }
  Fail "Missing settings: $($missing -join ', ')"
}
if (-not $DryRun -and $cfg.ANTHROPIC_API_KEY -notmatch '^sk-ant-') { Fail "ANTHROPIC_API_KEY does not look like an Anthropic key (it should start with sk-ant-)." }
if ($cfg.AUTH_SECRET.Length -lt 32) { Fail "AUTH_SECRET must be at least 32 characters." }
if ($cfg.WEBDEPLOY_PASSWORD -match '[,"'' ]') { Fail "The Web Deploy password has a comma, quote or space, which Web Deploy can't take. Change it in SmarterASP." }
Say "OK  settings loaded" Green

# ---- 2) build ----
if (-not $SkipBuild) {
  & dotnet build (Join-Path $here "src\RiwaqChat\RiwaqChat.csproj") -c Release --nologo -v quiet
  if ($LASTEXITCODE -ne 0) { Fail "Building the backend failed." }
}
& (Join-Path $here "make-webconfig.ps1")
Say "OK  backend and config built" Green

# ---- 3) upload folder (_out) with the secrets filled in ----
$out = Join-Path $here "_out"
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
Copy-Item -Recurse (Join-Path $here "site") $out
$products = Join-Path $here "..\data\products.txt"
if (Test-Path $products) { Copy-Item $products (Join-Path $out "App_Data\products.txt") -Force }
# «متجري»'s files are kept a week by browsers and Cloudflare (web.template.config), so their version also carries their
# own fingerprint: a change shipped without a new SHOP_V still reaches everyone right away.
$sa = Get-ChildItem (Join-Path $out "shop-admin\*") -File -Include *.js, *.css | Sort-Object Name
$fp = [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash([Text.Encoding]::UTF8.GetBytes((($sa | ForEach-Object { $_.Name + ":" + (Get-FileHash -Algorithm SHA256 $_.FullName).Hash }) -join "|")))).Replace("-", "").Substring(0, 8).ToLower()
foreach ($s in @(@("dashboard.html", 'SHOP_V = "([^"]+)"', 'SHOP_V = "$1-FP"'), @("dashboard.html", 'shop-admin/brands\.js\?v=([\w-]+)', 'shop-admin/brands.js?v=$1-FP'), @("staff\index.html", '\bV = "(\d{8}[a-z]*)"', 'V = "$1-FP"'))) {
  $p = Join-Path $out $s[0]; $html = [IO.File]::ReadAllText($p, [Text.Encoding]::UTF8)
  $rx = [regex]$s[1]
  if (-not $rx.IsMatch($html)) { Remove-Item -Recurse -Force $out; Fail "Can't find the shop-admin files' version in $($s[0]) ($($s[1])). Fix ci-deploy.ps1 or the page." }
  [IO.File]::WriteAllText($p, $rx.Replace($html, $s[2].Replace("FP", $fp), 1), (New-Object Text.UTF8Encoding $false))
}
Say "OK  shop-admin files stamped ($fp)" Green
# The loader every page loads first (sb-loader.js, also kept a week): its ?v= in every page becomes its own fingerprint.
$lfp = (Get-FileHash -Algorithm SHA256 (Join-Path $out "sb-loader.js")).Hash.Substring(0, 8).ToLower(); $ln = 0
foreach ($f in Get-ChildItem $out -Recurse -Filter *.html) {
  $html = [IO.File]::ReadAllText($f.FullName, [Text.Encoding]::UTF8); $new = [regex]::Replace($html, 'sb-loader\.js\?v=[\w-]+', "sb-loader.js?v=$lfp")
  if ($new -ne $html) { [IO.File]::WriteAllText($f.FullName, $new, (New-Object Text.UTF8Encoding $false)); $ln++ }
}
if ($ln -lt 5) { Remove-Item -Recurse -Force $out; Fail "Only $ln pages load sb-loader.js?v=... (every Sellybot page should)." }
Say "OK  sb-loader.js stamped in $ln pages ($lfp)" Green
# The offer's script (offer.js, kept a week too: it stops the landing page from going on, so it must come from Cloudflare): the same stamp, and no page
# may load it without one (it would keep an old copy for a week).
$ofp = (Get-FileHash -Algorithm SHA256 (Join-Path $out "offer.js")).Hash.Substring(0, 8).ToLower(); $on = 0
foreach ($f in Get-ChildItem $out -Recurse -Filter *.html) {
  $html = [IO.File]::ReadAllText($f.FullName, [Text.Encoding]::UTF8); $new = [regex]::Replace($html, 'offer\.js\?v=[\w-]+', "offer.js?v=$ofp")
  if ($new -ne $html) { [IO.File]::WriteAllText($f.FullName, $new, (New-Object Text.UTF8Encoding $false)); $on++ }
  if ([regex]::IsMatch($new, 'src=["'']/?offer\.js["'']')) { Remove-Item -Recurse -Force $out; Fail "$($f.Name) loads offer.js without ?v=... (it is kept a week: write it as offer.js?v=1 and the deploy stamps it)." }
}
if ($on -lt 3) { Remove-Item -Recurse -Force $out; Fail "Only $on pages load offer.js?v=... (start, pricing and dashboard should)." }
Say "OK  offer.js stamped in $on pages ($ofp)" Green
# Sellybot's own confirm / prompt boxes (sb-dialog.js): the same, in the pages that ask something.
$dfp = (Get-FileHash -Algorithm SHA256 (Join-Path $out "sb-dialog.js")).Hash.Substring(0, 8).ToLower(); $dn = 0
foreach ($f in Get-ChildItem $out -Recurse -Filter *.html) {
  $html = [IO.File]::ReadAllText($f.FullName, [Text.Encoding]::UTF8); $new = [regex]::Replace($html, 'sb-dialog\.js\?v=[\w-]+', "sb-dialog.js?v=$dfp")
  if ($new -ne $html) { [IO.File]::WriteAllText($f.FullName, $new, (New-Object Text.UTF8Encoding $false)); $dn++ }
}
if ($dn -lt 5) { Remove-Item -Recurse -Force $out; Fail "Only $dn pages load sb-dialog.js?v=... (admin, dashboard, inbox, download and reels should)." }
Say "OK  sb-dialog.js stamped in $dn pages ($dfp)" Green
$conn = "Data Source=" + (CsValue $cfg.DB_SERVER) + ";Initial Catalog=" + (CsValue $cfg.DB_NAME) + ";User ID=" + (CsValue $cfg.DB_USER) +
        ";Password=" + (CsValue $cfg.DB_PASSWORD) + ";Encrypt=True;TrustServerCertificate=True"
$wc = Join-Path $out "web.config"
$xml = [IO.File]::ReadAllText($wc)
$xml = $xml.Replace("PUT-ANTHROPIC-KEY-HERE", (Xml $cfg.ANTHROPIC_API_KEY)).Replace("PUT-DB-CONNECTION-HERE", (Xml $conn)).Replace("PUT-AUTH-SECRET-HERE", (Xml $cfg.AUTH_SECRET)).Replace("PUT-ADMIN-CODE-HERE", (Xml $cfg.ADMIN_SIGNUP_CODE))
# Card payments (XPay.cs) are off until the XPay account is active: empty keys = nothing about cards anywhere on the site (the user, 2026-12-17)
$xml = $xml.Replace("PUT-XPAY-SECRET-HERE", "").Replace("PUT-XPAY-HOOK-HERE", "")
# Zid's app keys (Zid.cs) are optional: without the two secrets the link is simply off
$zid = "ZID_CLIENT_ID", "ZID_CLIENT_SECRET" | ForEach-Object { ("" + [Environment]::GetEnvironmentVariable($_) -replace '[\x00-\x1F\x7F]', '').Trim() }
$xml = $xml.Replace("PUT-ZID-ID-HERE", (Xml $zid[0])).Replace("PUT-ZID-SECRET-HERE", (Xml $zid[1]))
# Salla's app keys (Salla.cs) are optional in the same way
$salla = "SALLA_CLIENT_ID", "SALLA_CLIENT_SECRET", "SALLA_WEBHOOK_SECRET" | ForEach-Object { ("" + [Environment]::GetEnvironmentVariable($_) -replace '[\x00-\x1F\x7F]', '').Trim() }
$xml = $xml.Replace("PUT-SALLA-ID-HERE", (Xml $salla[0])).Replace("PUT-SALLA-SECRET-HERE", (Xml $salla[1])).Replace("PUT-SALLA-HOOK-HERE", (Xml $salla[2]))
# سيلّي's voice (Tts.cs) is optional too: Gemini's «Puck» first when its key is there, Azure Speech «شاكر» when Gemini fails; no key = the words only
$azs = "AZURE_SPEECH_KEY", "AZURE_SPEECH_REGION", "GEMINI_API_KEY" | ForEach-Object { ("" + [Environment]::GetEnvironmentVariable($_) -replace '[\x00-\x1F\x7F]', '').Trim() }
$xml = $xml.Replace("PUT-AZURE-SPEECH-KEY-HERE", (Xml $azs[0])).Replace("PUT-AZURE-SPEECH-REGION-HERE", (Xml $azs[1])).Replace("PUT-GEMINI-KEY-HERE", (Xml $azs[2]))
if ($xml -match 'PUT-') { Remove-Item -Recurse -Force $out; Fail "web.config still has an empty setting." }
[IO.File]::WriteAllText($wc, $xml, (New-Object Text.UTF8Encoding $false))
Say "OK  site prepared ($((Get-ChildItem -Recurse -File $out).Count) files)" Green

if ($DryRun) { Say "DRY RUN: not uploading. Prepared files are in $out" Yellow; exit 0 }

# ---- 4) publish ----
$msdeploy = "C:\Program Files\IIS\Microsoft Web Deploy V3\msdeploy.exe"
if (-not (Test-Path $msdeploy)) { Remove-Item -Recurse -Force $out; Fail "Web Deploy (msdeploy.exe) is not installed." }
$serviceUrl = "https://$($cfg.WEBDEPLOY_SERVER):8172/MsDeploy.axd?site=$($cfg.WEBDEPLOY_SITE)"
Say "..  uploading to SmarterASP ($($cfg.WEBDEPLOY_SITE))"
$msArgs = @(
  "-verb:sync",
  "-source:contentPath=$out",
  "-dest:contentPath=$($cfg.WEBDEPLOY_SITE),computerName=$serviceUrl,userName=$($cfg.WEBDEPLOY_USER),password=$($cfg.WEBDEPLOY_PASSWORD),authType=Basic",
  "-allowUntrusted",
  "-enableRule:DoNotDeleteRule",
  "-retryAttempts:3"
)
& $msdeploy $msArgs
$code = $LASTEXITCODE
Remove-Item -Recurse -Force $out
if ($code -ne 0) { Fail "Upload failed (msdeploy exit $code)." }

# ---- 5) files taken out of the site ----
# The upload never deletes anything on the server (DoNotDeleteRule keeps App_Data and uploaded files safe), so a file
# removed from deploy/site stays online. List it in removed-from-server.txt (a path under site/ per line) and every
# deploy deletes it if it's still there.
$removed = Join-Path $here "removed-from-server.txt"
if (Test-Path $removed) {
  foreach ($line in Get-Content $removed) {
    $p = ($line -replace '#.*$', '').Trim().Replace('\', '/')
    if (-not $p) { continue }
    if ($p -match '(^/|\.\.|:|^(App_Data|bin)(/|$)|^web\.config$)') { Say "!!  not removing $p from the server: that path isn't allowed" Yellow; continue }
    if (Test-Path (Join-Path (Join-Path $here "site") $p)) { Say "!!  not removing $p from the server: it's still in deploy/site" Yellow; continue }
    $ErrorActionPreference = "Continue"   # Windows PowerShell turns msdeploy's error text into a terminating error under "Stop"
    $res = & $msdeploy -verb:delete "-dest:contentPath=$($cfg.WEBDEPLOY_SITE)/$p,computerName=$serviceUrl,userName=$($cfg.WEBDEPLOY_USER),password=$($cfg.WEBDEPLOY_PASSWORD),authType=Basic" -allowUntrusted -retryAttempts:3 2>&1 | Out-String
    $ErrorActionPreference = "Stop"
    if ($LASTEXITCODE -eq 0) { Say "OK  removed $p from the server" Green }
    elseif ($res -match 'FileOrFolderNotFound') { Say "OK  $p is already gone from the server" Green }
    elseif ($inCI) { Write-Host "::warning::Could not remove $p from the server (msdeploy exit $LASTEXITCODE)." }
    else { Say "!!  could not remove $p from the server (msdeploy exit $LASTEXITCODE)" Yellow }
  }
  # msdeploy's exit code for a file that was already gone stayed in $LASTEXITCODE, and the script ended with it:
  # the deploy was live but the run showed as failed. A file we couldn't remove is a warning above, not a failed deploy.
  $global:LASTEXITCODE = 0
}
Say "DONE. The site is live on $($cfg.WEBDEPLOY_SITE)." Green
