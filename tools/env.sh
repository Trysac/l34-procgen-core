# Source me: puts the project-local toolchains first on PATH and keeps caches inside .tools/.
_root="$(cd "$(dirname "${BASH_SOURCE[0]:-$0}")/.." && pwd)"
export PATH="$_root/.tools/dotnet:$_root/.tools/zig:$_root/.tools/cmake/bin:$_root/.tools/ninja:$PATH"
export DOTNET_ROOT="$_root/.tools/dotnet"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
export DOTNET_CLI_HOME="$_root/.tools/dotnet-home"
export NUGET_PACKAGES="$_root/.tools/nuget"
export ZIG_GLOBAL_CACHE_DIR="$_root/.tools/zig-cache"
export ZIG_LOCAL_CACHE_DIR="$_root/.tools/zig-cache"
export MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER=1 UseSharedCompilation=false
export PLAYWRIGHT_BROWSERS_PATH="$_root/.tools/ms-playwright"
