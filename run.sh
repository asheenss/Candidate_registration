#!/usr/bin/env bash
# Starts the API and the UI for local development. Press Ctrl+C to stop both.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
api="$root/backend/CandidateRegistration.API"
ui="$root/candidate-portal-ui"
api_pid=""
ui_pid=""

stop() {
  trap - EXIT
  echo "Stopping..."
  kill $api_pid $ui_pid 2>/dev/null || true
  wait 2>/dev/null || true
}
trap stop EXIT
trap 'exit 130' INT TERM

for tool in dotnet node npm; do
  command -v "$tool" >/dev/null || { echo "$tool is not installed or not on your PATH." >&2; exit 1; }
done

if [ ! -d "$ui/node_modules" ]; then
  echo "Installing UI packages (first run only)..."
  (cd "$ui" && npm install)
fi

echo "Building the API..."
dotnet build "$api" -nologo -v quiet

# Both programs are started directly, not through "dotnet run" or "npm start": those start a second
# process, which would keep running after this script stops.
cd "$api"
ASPNETCORE_ENVIRONMENT=Development \
  dotnet bin/Debug/net10.0/CandidateRegistration.API.dll --urls http://localhost:5033 &
api_pid=$!

cd "$ui"
node node_modules/@angular/cli/bin/ng.js serve --port 4200 &
ui_pid=$!

echo "UI:  http://localhost:4200 (ready when the build below completes)"
echo "API: http://localhost:5033/swagger"

# If either one stops, stop the other too.
while kill -0 "$api_pid" 2>/dev/null && kill -0 "$ui_pid" 2>/dev/null; do
  sleep 1
done
echo "The API or the UI stopped unexpectedly. See the messages above." >&2
exit 1
