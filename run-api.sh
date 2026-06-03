#!/usr/bin/env bash
# Convenience launcher for the API. Uses a locally-installed .NET 8 SDK if present.
set -euo pipefail

if [ -d "$HOME/.dotnet" ] && [ ! -x "$(command -v dotnet || true)" ]; then
  export DOTNET_ROOT="$HOME/.dotnet"
  export PATH="$HOME/.dotnet:$HOME/.dotnet/tools:$PATH"
fi

export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1

cd "$(dirname "$0")"
dotnet run --project src/GameLobby.Api
