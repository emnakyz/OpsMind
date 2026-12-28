# Runs the local language model for development. Everything it writes stays in the git-ignored .cache folder.
# Usage: ./eng/ollama.ps1 serve        ./eng/ollama.ps1 pull qwen3.5:4b        ./eng/ollama.ps1 list
. (Join-Path $PSScriptRoot 'env.ps1')
$home_ = Join-Path $cache 'ollama-home'
New-Item -ItemType Directory -Force $home_ | Out-Null

# Ollama keeps a key, history and logs in the user profile. Only this process sees another one.
$env:USERPROFILE = $home_
$env:LOCALAPPDATA = $home_
$env:APPDATA = $home_
$env:OLLAMA_MODELS = Join-Path $cache 'models'
# Loopback only, and no cloud models: prompts never leave this computer.
$env:OLLAMA_HOST = '127.0.0.1:11434'
$env:OLLAMA_NO_CLOUD = '1'
# One model, one request at a time, released after five idle minutes: the graphics memory is shared with the desktop.
$env:OLLAMA_MAX_LOADED_MODELS = '1'
$env:OLLAMA_NUM_PARALLEL = '1'
$env:OLLAMA_KEEP_ALIVE = '5m'
& (Join-Path $cache 'tools\ollama\ollama.exe') @args
exit $LASTEXITCODE
