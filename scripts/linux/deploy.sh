#!/usr/bin/env bash
set -euo pipefail

# Deploy the detected project's clean release to ScriptEngine or the game mod folder.
# The destination folder uses the project name; pass --name NAME to select another project.
project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)"
source "$project_dir/scripts/linux/project-context.sh"
resolve_project_context "$project_dir" "$@"
if ((${#PROJECT_POSITIONAL_ARGS[@]} != 1)); then
    printf 'Usage: %s {scriptengine|modfolder} [--name PROJECT_NAME]\n' "$0" >&2
    exit 2
fi

release_dir="$project_dir/BepinexRelease"
# Read the same SteamInstall property imported by the C# project.
steamapps_dir="$(dotnet msbuild "$PROJECT_FILE" -getProperty:SteamInstall -nologo)"
if [[ -z "$steamapps_dir" ]]; then
    printf 'SteamInstall is empty in %s/Directory.Build.props.user\n' "$project_dir" >&2
    exit 1
fi

workshop_mod_dir="$steamapps_dir/workshop/content/1140150/3483706823"
scripts_dir="$workshop_mod_dir/BepInEx/scripts"
mod_dir="$steamapps_dir/common/LBoL/Mods"
mod_name="$PROJECT_NAME"

case "${PROJECT_POSITIONAL_ARGS[0]}" in
    scriptengine)
        destination="$scripts_dir/$mod_name"
        plugin_mode="debug"
        ;;
    modfolder)
        destination="$mod_dir/$mod_name"
        plugin_mode="prod"
        ;;
    *)
        printf 'Usage: %s {scriptengine|modfolder} [--name PROJECT_NAME]\n' "$0" >&2
        exit 2
        ;;
esac

# Switch to debug plugins before a ScriptEngine deployment; production mode restores
# the disabled game mod folder before the release is copied into Mods.
if [[ "$plugin_mode" == "debug" ]]; then
    bash "$project_dir/scripts/linux/set-scriptengine-mode.sh" "$plugin_mode" --name "$PROJECT_NAME"
fi
bash "$project_dir/scripts/linux/prepare-release.sh" --name "$PROJECT_NAME"

if [[ "$plugin_mode" == "prod" ]]; then
    bash "$project_dir/scripts/linux/set-scriptengine-mode.sh" "$plugin_mode" --name "$PROJECT_NAME"
fi

# Replace the ScriptEngine scripts tree, then install this mod's release contents.
rm -rf -- "$scripts_dir"
# rm -rf -- "$destination"
mkdir -p "$destination"
cp -a "$release_dir/." "$destination/"

printf 'Deployed clean %s release to %s\n' "$PROJECT_NAME" "$destination"
