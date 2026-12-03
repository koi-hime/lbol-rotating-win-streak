#!/usr/bin/env bash
set -euo pipefail

# Deploy a clean release either to ScriptEngine for debugging or to the game mod folder.
project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)"
release_dir="$project_dir/BepinexRelease"
# Read the same SteamInstall property imported by the C# project.
steamapps_dir="$(dotnet msbuild "$project_dir/RotatingWinStreak.csproj" -getProperty:SteamInstall -nologo)"
if [[ -z "$steamapps_dir" ]]; then
    printf 'SteamInstall is empty in %s/Directory.Build.props.user\n' "$project_dir" >&2
    exit 1
fi

workshop_mod_dir="$steamapps_dir/workshop/content/1140150/3483706823"
scripts_dir="$workshop_mod_dir/BepInEx/scripts"
mod_dir="$steamapps_dir/common/LBoL/Mods"
mod_name="RotatingWinStreak"

case "${1:-}" in
    scriptengine)
        destination="$scripts_dir/$mod_name"
        plugin_mode="debug"
        ;;
    modfolder)
        destination="$mod_dir/$mod_name"
        plugin_mode="prod"
        ;;
    *)
        printf 'Usage: %s {scriptengine|modfolder}\n' "$0" >&2
        exit 2
        ;;
esac

# Switch to debug plugins before a ScriptEngine deployment; production mode restores
# the disabled game mod folder before the release is copied into Mods.
if [[ "$plugin_mode" == "debug" ]]; then
    bash "$project_dir/scripts/linux/set-scriptengine-plugin-mode.sh" "$plugin_mode"
fi
bash "$project_dir/scripts/linux/prepare-release.sh"

if [[ "$plugin_mode" == "prod" ]]; then
    bash "$project_dir/scripts/linux/set-scriptengine-plugin-mode.sh" "$plugin_mode"
fi

# Replace the ScriptEngine scripts tree, then install this mod's release contents.
rm -rf -- "$scripts_dir"
# rm -rf -- "$destination"
mkdir -p "$destination"
cp -a "$release_dir/." "$destination/"

printf 'Deployed clean Rotating Win Streak release to %s\n' "$destination"
