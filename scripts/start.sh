#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet build MeridianSso.sln -c Release
pids=()
cleanup() { for pid in "${pids[@]}"; do kill "$pid" 2>/dev/null || true; done; }
trap cleanup EXIT INT TERM
for port in 5100 5101 5102; do
  if curl -fsS "http://localhost:$port/health" >/dev/null 2>&1; then
    echo "Port $port is in use. Stop the existing demo first."; exit 1
  fi
done
for name in IdentityHost Atlas.Projects Beacon.Benefits; do
  mkdir -p "src/$name/App_Data"
  (cd "src/$name" && exec env ASPNETCORE_ENVIRONMENT=Development dotnet "bin/Release/net10.0/$name.dll") >"src/$name/App_Data/stdout.log" 2>"src/$name/App_Data/stderr.log" &
  pids+=("$!")
done
for port in 5100 5101 5102; do
  ready=false
  for attempt in {1..100}; do
    if curl -fsS "http://localhost:$port/health" >/dev/null 2>&1; then ready=true; break; fi
    sleep 0.2
  done
  if [[ "$ready" != true ]]; then echo "Port $port failed to start. See src/*/App_Data/*.log"; exit 1; fi
done
echo 'Demo ready: Atlas http://localhost:5101 | Beacon http://localhost:5102 | Identity http://localhost:5100'
echo 'Account: alice@meridian.example / Meridian!Demo2026 | Ctrl+C to stop.'
wait "${pids[@]}"
