#!/usr/bin/env bash
# Starts the app. The first time, it also asks for the first account: that is only allowed from the
# computer running the app, and in Codespaces your browser is not on that computer.
set -euo pipefail
cd "$(dirname "$0")/../backend"
site=http://localhost:5000

if curl -s -o /dev/null "$site"; then
  echo "The app is already running. Open port 5000 in the Ports tab."
  exit 0
fi

dotnet run -c Release --no-build &
app=$!
trap 'kill "$app" 2>/dev/null || true' EXIT
trap 'exit 130' INT TERM
until curl -sf -o /dev/null "$site/api/setup"; do
  kill -0 "$app" 2>/dev/null || { echo "The app could not start. The reason is above."; exit 1; }
  sleep 1
done

while curl -s "$site/api/setup" | grep -q '"needed":true'; do
  echo
  echo "Create the first account (SuperAdmin)."
  read -rp "Your name: " full_name
  read -rp "Username: " username
  read -rsp "Password (8 characters or more, nothing shows while you type): " password
  echo
  FULL_NAME="$full_name" USER_NAME="$username" PASSWORD="$password" node -e '
    const { FULL_NAME, USER_NAME, PASSWORD } = process.env
    fetch(process.argv[1] + "/api/setup", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ fullName: FULL_NAME, username: USER_NAME, password: PASSWORD }),
    }).then(async (r) => console.log(r.ok ? "Account created." : (await r.json()).message))
  ' "$site"
done

echo
echo "Running. In the Ports tab, open the address of port 5000 and log in."
echo "To use your phone: right-click port 5000 > Port Visibility > Public."
echo "Press Ctrl+C here to stop."
wait "$app"
