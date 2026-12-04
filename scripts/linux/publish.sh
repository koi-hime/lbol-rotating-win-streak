#!/usr/bin/env bash
set -euo pipefail

# Assemble the selected project's release, sync it to Workshop and ScriptEngine, then restore production mode.
# Pass --name NAME when selecting a project other than the single project in the root.
project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)"
source "$project_dir/scripts/linux/project-context.sh"
resolve_project_context "$project_dir" "$@"
if ((${#PROJECT_POSITIONAL_ARGS[@]})); then
    printf 'Usage: %s [--name PROJECT_NAME]\n' "$0" >&2
    exit 2
fi

release_dir="$project_dir/BepinexRelease"
# Read the same SteamInstall property imported by the C# project.
steamapps_dir="$(dotnet msbuild "$PROJECT_FILE" -getProperty:SteamInstall -nologo)"
if [[ -z "$steamapps_dir" ]]; then
    printf 'SteamInstall is empty in %s/Directory.Build.props.user\n' "$project_dir" >&2
    exit 1
fi

workshop_content_dir="$steamapps_dir/workshop/content/1140150"
scriptengine_mod_name="$PROJECT_NAME"

# todo: PublishedFileId is still not set yet, since mod is not published on workshop yet.

# Require a valid Workshop item ID from modinfo.json before choosing the upload directory.
published_file_id="$(jq -er '.PublishedFileId | select(type == "number" and . > 0)' "$project_dir/modinfo.json")"
workshop_dir="$workshop_content_dir/$published_file_id"
scriptengine_scripts_dir="$workshop_content_dir/3483706823/BepInEx/scripts"
scriptengine_mod_dir="$scriptengine_scripts_dir/$scriptengine_mod_name"

if [[ ! -d "$workshop_dir" ]]; then
    printf 'Workshop destination does not exist: %s\n' "$workshop_dir" >&2
    exit 1
fi

bash "$project_dir/scripts/linux/prepare-release.sh" --name "$PROJECT_NAME"

# --delete makes the Workshop copy match the staged release exactly.
rsync -a --delete "$release_dir/" "$workshop_dir/"

# Replace this mod's ScriptEngine copy with the same clean release.
mkdir -p "$scriptengine_scripts_dir"
rm -rf -- "$scriptengine_mod_dir"
mkdir -p "$scriptengine_mod_dir"
cp -a "$release_dir/." "$scriptengine_mod_dir/"

bash "$project_dir/scripts/linux/set-scriptengine-mode.sh" prod --name "$PROJECT_NAME"

printf 'Synced clean release to %s and %s\n' "$workshop_dir" "$scriptengine_mod_dir"
