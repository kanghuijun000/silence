#!/usr/bin/env bash
set -u

BASE_URL="https://tevy.dev/models/"
FAILED=0

download_asset() {
  local name="$1"
  local relative="$2"
  local destination="$3"
  mkdir -p "$(dirname "$destination")"

  # A cache hit is reusable only when both the minimum size and GLB
  # magic header are valid. Size-only checks can preserve truncated or
  # non-GLB files indefinitely across CI runs.
  if [ -s "$destination" ] &&
     [ "$(wc -c < "$destination")" -ge 100000 ] &&
     [ "$(head -c 4 "$destination")" = "glTF" ]; then
    echo "[SILENCE] Reusing verified $name"
    return
  fi
  rm -f "$destination"

  echo "[SILENCE] Downloading $name"
  if curl --fail --location --silent --show-error \
      --retry 3 --retry-delay 2 --connect-timeout 20 --max-time 300 \
      "$BASE_URL$relative" -o "$destination"; then
    local bytes
    bytes="$(wc -c < "$destination")"
    local magic
    magic="$(head -c 4 "$destination")"
    if [ "$bytes" -lt 100000 ] || [ "$magic" != "glTF" ]; then
      echo "::warning::$name did not pass GLB header/size validation"
      rm -f "$destination"
      FAILED=$((FAILED + 1))
    else
      echo "[SILENCE] Ready: $name ($bytes bytes)"
    fi
  else
    echo "::warning::Could not download $name; procedural fallback will be used."
    rm -f "$destination"
    FAILED=$((FAILED + 1))
  fi
}

download_asset "Hospital ward" "hospital-ward/v2/lod0.glb" "Assets/Resources/Silence/Environment/HospitalWard.glb"
download_asset "Operating theatre" "operating-theatre/v2/lod0.glb" "Assets/Resources/Silence/Environment/OperatingTheatre.glb"
download_asset "Factory hall" "factory-hall/v1/lod0.glb" "Assets/Resources/Silence/Environment/FactoryHall.glb"
download_asset "Server room" "server-room/v1/lod0.glb" "Assets/Resources/Silence/Environment/ServerRoom.glb"
download_asset "Sewer tunnel" "brick-sewer-tunnel-straight/v1/lod1.glb" "Assets/Resources/Silence/Environment/SewerStraight.glb"
download_asset "Hospital gurney" "abandoned-hospital-gurney/v1/lod0.glb" "Assets/Resources/Silence/Props/HospitalBed.glb"
download_asset "Wheelchair" "abandoned-folding-wheelchair/v1/lod0.glb" "Assets/Resources/Silence/Props/Wheelchair.glb"
download_asset "IV stand" "abandoned-iv-stand/v1/lod0.glb" "Assets/Resources/Silence/Props/IVStand.glb"
download_asset "Instrument trolley" "abandoned-instrument-trolley/v1/lod0.glb" "Assets/Resources/Silence/Props/InstrumentTrolley.glb"
download_asset "Privacy screen" "torn-hospital-privacy-screen/v1/lod0.glb" "Assets/Resources/Silence/Props/PrivacyScreen.glb"
download_asset "CNC machine" "cnc-machine-set/v1/lod0.glb" "Assets/Resources/Silence/Props/CNCMachine.glb"
download_asset "Robot arm" "robot-arm/v1/lod0.glb" "Assets/Resources/Silence/Props/RobotArm.glb"
download_asset "Steam pipe" "steam-pipe-run/v1/lod1.glb" "Assets/Resources/Silence/Props/SteamPipeRun.glb"

if [ "$FAILED" -gt 0 ]; then
  echo "::warning::$FAILED CC0 models were unavailable. SILENCE retains procedural fallbacks."
else
  echo "[SILENCE] All CC0 environment models are present."
fi

exit 0
