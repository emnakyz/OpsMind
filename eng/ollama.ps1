# Runs the local language model for development. Everything it writes stays in the git-ignored .cache folder.
# Usage: ./eng/ollama.ps1 serve        ./eng/ollama.ps1 pull qwen3.5:4b        ./eng/ollama.ps1 list
. (Join-Path $PSScriptRoot 'env.ps1')
$home_ = Join-Path $cache 'ollama-home'
New-Item -ItemType Directory -Force $home_ | Out-Null

# Ollama keeps a key, history and logs in the user profile. It sees another one; the shell that called this script gets its own back.
$profileBefore = $env:USERPROFILE, $env:LOCALAPPDATA, $env:APPDATA
$env:USERPROFILE = $home_
$env:LOCALAPPDATA = $home_
$env:APPDATA = $home_
$env:OLLAMA_MODELS = Join-Path $cache 'models'
# A loaded model fills the memory, and Windows then grows its page file on the system drive.
$system = Get-PSDrive ($env:SystemDrive.TrimEnd(':'))
if ($args[0] -eq 'serve' -and $system.Free -lt 25GB) {
    throw ('Only {0:N0} GB are free on {1}. The model needs at least 25 GB there while it runs.' -f ($system.Free / 1GB), $env:SystemDrive)
}

# Loopback only, and no cloud models: prompts never leave this computer.
$env:OLLAMA_HOST = '127.0.0.1:11434'
$env:OLLAMA_NO_CLOUD = '1'
# One request at a time, released after five idle minutes: the graphics memory is shared with the desktop.
# Two models, because an answer from documents needs the small one for the search and the large one right after it.
$env:OLLAMA_MAX_LOADED_MODELS = '2'
$env:OLLAMA_NUM_PARALLEL = '1'
$env:OLLAMA_KEEP_ALIVE = '5m'
$env:OLLAMA_CONTEXT_LENGTH = '8192'
# Five minutes are not enough when the disk is slow and the memory nearly full.
$env:OLLAMA_LOAD_TIMEOUT = '10m'
try {
    & (Join-Path $cache 'tools\ollama\ollama.exe') @args
}
finally {
    $env:USERPROFILE, $env:LOCALAPPDATA, $env:APPDATA = $profileBefore
}
exit $LASTEXITCODE
