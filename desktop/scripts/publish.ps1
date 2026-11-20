param([string]$Output = "")
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
if (-not $Output) { $Output = Join-Path $root "artifacts" }
$items = @{ "Crm.Desktop" = "client"; "Crm.Retail.Server" = "server"; "Crm.LicenseTool" = "owner" }
foreach ($project in $items.Keys) {
  $target = Join-Path $Output $items[$project]
  New-Item -ItemType Directory -Force -Path $target | Out-Null
  dotnet publish (Join-Path $root "$project/$project.csproj") -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -p:RetailProduction=true -o $target
  if ($LASTEXITCODE -ne 0) { throw "Publish failed for $project" }
}
Copy-Item (Join-Path $root "branding/mizan.ico") (Join-Path $Output "client/mizan.ico")
Copy-Item (Join-Path $root "branding/Harmony-LICENSE.txt") (Join-Path $Output "client/Harmony-LICENSE.txt")
foreach ($name in @("OFL.txt", "LICENSE.txt", "copyright")) {
  $license = Join-Path $root "Crm.Desktop/Assets/Fonts/$name"
  if (Test-Path $license) { Copy-Item $license (Join-Path $Output "client/Noto-Font-LICENSE.txt"); break }
}
Copy-Item (Join-Path $root "README-AR.md") (Join-Path $Output "README-AR.md")
Copy-Item (Join-Path $PSScriptRoot "start-local-server.cmd") $Output
Copy-Item (Join-Path $PSScriptRoot "start-lan-server.cmd") $Output
Write-Host "Build complete. Keep owner keys outside customer packages."
