# Dot-source this file to keep every development write inside the repository: . ./eng/env.ps1
# Process-level only: no user or machine setting is changed.
$repo = Split-Path -Parent $PSScriptRoot
$cache = Join-Path $repo '.cache'

# Packages already on this machine are read from the user profile, never written there.
$existingPackages = Join-Path $env:USERPROFILE '.nuget\packages'
if ($env:USERPROFILE -and (Test-Path $existingPackages)) { $env:NUGET_FALLBACK_PACKAGES = $existingPackages }

$locations = [ordered]@{
    TEMP                     = 'tmp'
    TMP                      = 'tmp'
    NUGET_PACKAGES           = 'nuget\packages'
    NUGET_HTTP_CACHE_PATH    = 'nuget\http'
    NUGET_PLUGINS_CACHE_PATH = 'nuget\plugins'
    NUGET_SCRATCH            = 'nuget\scratch'
    DOTNET_CLI_HOME          = 'dotnet'
    npm_config_cache         = 'npm'
    npm_config_prefix        = 'npm-global'
    PLAYWRIGHT_BROWSERS_PATH = 'playwright'
}
foreach ($name in $locations.Keys) {
    $path = Join-Path $cache $locations[$name]
    New-Item -ItemType Directory -Force $path | Out-Null
    Set-Item "env:$name" $path
}

$env:DOTNET_NOLOGO = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:TESTINGPLATFORM_TELEMETRY_OPTOUT = '1'

# Fail loudly instead of silently writing to another drive.
$drive = (Get-Item $repo).PSDrive.Name
$stray = $locations.Keys | Where-Object { -not (Get-Item "env:$_").Value.StartsWith("${drive}:", 'OrdinalIgnoreCase') }
if ($stray) { throw "Not redirected to ${drive}: $($stray -join ', ')" }
