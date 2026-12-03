#!/usr/bin/env bash
set -euo pipefail

# Build the mod and assemble the files needed for a clean deployment or Workshop upload.
project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)"
release_dir="$project_dir/BepinexRelease"
publish_dir="$project_dir/bin/Release/netstandard2.1/publish"

bash "$project_dir/scripts/linux/update-last-update-time.sh"
# Recreate the staging directory so removed source files cannot linger in the release.
rm -rf -- "$release_dir"

dotnet publish "$project_dir/RotatingWinStreak.csproj" \
    --configuration Release \
    /property:GenerateFullPaths=true \
    '/consoleloggerparameters:NoSummary;ForceNoAlign'

# Collect the published assembly, metadata, icon, readme, and bundled resources.
mkdir -p "$release_dir"
install -D "$publish_dir/RotatingWinStreak.dll" "$release_dir/RotatingWinStreak.dll"
install -D "$project_dir/modinfo.json" "$release_dir/modinfo.json"
install -D "$project_dir/manifest.json" "$release_dir/manifest.json"
install -D "$project_dir/icon.png" "$release_dir/icon.png"
install -D "$project_dir/README.md" "$release_dir/README.md"
# install -D "$project_dir/Resources/LICENSE.md" "$release_dir/LICENSE.md"
