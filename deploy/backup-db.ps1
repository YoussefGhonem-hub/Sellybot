# Daily backup of Sellybot's live SQL database to D:\hermes-files\backup (one .bacpac: the newest; the older one goes only after the new one is checked).
#   powershell -NoProfile -ExecutionPolicy Bypass -File d:\hermes-files\deploy\backup-db.ps1
# The task «Sellybot DB backup» (Task Scheduler) runs it every day; install-backup-task.ps1 makes the task.
# Reads the connection from deploy.settings.ps1 + db-password.txt (both git-ignored); prints and logs no secret.
# The backup holds every merchant's and customer's data: the folder is git-ignored (/backup/); never copy it into the repo.
param([string]$Out = "d:\hermes-files\backup", [int]$MinMB = 1)
$ErrorActionPreference = "Stop"
$deploy = Split-Path -Parent $MyInvocation.MyCommand.Path
New-Item -ItemType Directory -Force $Out | Out-Null
$log = Join-Path $Out "backup.log"
function Log($m) {
  $line = "{0:yyyy-MM-dd HH:mm:ss}  {1}" -f (Get-Date), $m
  Add-Content -Path $log -Value $line -Encoding UTF8
  Write-Host $line
  # keep the log short: the last 120 lines
  $all = Get-Content $log -ErrorAction SilentlyContinue; if ($all.Count -gt 160) { Set-Content $log ($all | Select-Object -Last 120) -Encoding UTF8 }
}
# one run at a time
$mutex = New-Object Threading.Mutex($false, "Global\SellybotDbBackup")
if (-not $mutex.WaitOne(0)) { Log "another backup is running: skipped"; exit 0 }
$tmp = $null
try {
  $t0 = Get-Date
  $settings = Get-Content -Raw (Join-Path $deploy "deploy.settings.ps1")
  function Val($n) { if ($settings -match ('\$' + $n + '\s*=\s*"([^"]*)"')) { $Matches[1] } else { throw "no $n in deploy.settings.ps1" } }
  $pw = (Get-Content (Join-Path $deploy "db-password.txt") -Raw).Trim()
  $cs = "Data Source=$(Val 'DbServer');Initial Catalog=$(Val 'DbName');User ID=$(Val 'DbUser');Password=$pw;Encrypt=True;TrustServerCertificate=True;Connect Timeout=60"
  $sp = Join-Path $env:USERPROFILE ".dotnet\tools\sqlpackage.exe"
  if (-not (Test-Path $sp)) { $c = Get-Command sqlpackage -ErrorAction SilentlyContinue; if ($c) { $sp = $c.Source } else { throw "sqlpackage is not installed (dotnet tool install -g microsoft.sqlpackage --version 162.5.57)" } }
  $stamp = Get-Date -Format "yyyy-MM-dd"
  $tmp = Join-Path $Out ("_new-" + $stamp + ".bacpac")
  Get-ChildItem $Out -Filter "_new-*.bacpac" | Remove-Item -Force -ErrorAction SilentlyContinue   # a half-written one from a run that was cut
  Log "export starting"
  # the password is on this command line only while it runs; the output is filtered of the connection string
  $o = & $sp /Action:Export /SourceConnectionString:"$cs" /TargetFile:"$tmp" /Quiet:True /p:VerifyFullTextDocumentTypesSupported=False 2>&1 | Out-String
  if ($LASTEXITCODE -ne 0 -or -not (Test-Path $tmp)) { throw ("sqlpackage failed (code $LASTEXITCODE): " + ($o -replace [regex]::Escape($pw), '***').Trim().Substring(0, [Math]::Min(400, $o.Trim().Length))) }
  $f = Get-Item $tmp
  if ($f.Length -lt $MinMB * 1MB) { throw "the new backup is only $([int]($f.Length/1KB)) KB: not trusted, the old one stays" }
  # a .bacpac is a zip: it must open, hold the schema (model.xml) and the data
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  $z = [IO.Compression.ZipFile]::OpenRead($tmp)
  try {
    $names = $z.Entries | ForEach-Object { $_.FullName }
    if (-not ($names -contains "model.xml") -or -not ($names | Where-Object { $_ -like "Data/*" })) { throw "the new backup is not a complete .bacpac (no model.xml or no data): the old one stays" }
    $tables = ($names | Where-Object { $_ -like "Data/*/*" } | ForEach-Object { ($_ -split "/")[1] } | Select-Object -Unique).Count
  } finally { $z.Dispose() }
  # good: the old backups go, the new one takes its name
  $final = Join-Path $Out ("sellybot-db-" + $stamp + ".bacpac")
  Get-ChildItem $Out -Filter "sellybot-db-*.bacpac" | Remove-Item -Force
  Move-Item $tmp $final -Force; $tmp = $null
  $mb = [math]::Round((Get-Item $final).Length / 1MB, 1)
  Log ("OK  {0}  {1} MB  {2} tables with data  {3} s" -f (Split-Path $final -Leaf), $mb, $tables, [int]((Get-Date) - $t0).TotalSeconds)
  Set-Content (Join-Path $Out "last-backup.txt") ("{0:yyyy-MM-dd HH:mm}  {1}  {2} MB" -f (Get-Date), (Split-Path $final -Leaf), $mb) -Encoding UTF8
} catch {
  Log ("FAILED  " + $_.Exception.Message)
  if ($tmp) { Remove-Item $tmp -Force -ErrorAction SilentlyContinue }
  Set-Content (Join-Path $Out "last-failure.txt") ("{0:yyyy-MM-dd HH:mm}  {1}" -f (Get-Date), $_.Exception.Message) -Encoding UTF8
  exit 1
} finally { $mutex.ReleaseMutex() }
# a good run clears an old failure note
Remove-Item (Join-Path $Out "last-failure.txt") -Force -ErrorAction SilentlyContinue
