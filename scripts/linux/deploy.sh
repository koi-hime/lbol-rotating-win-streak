#!/usr/bin/env bash
set -euo pipefail

# Deploy the detected project's clean release to ScriptEngine or the game mod folder.
# The destination folder uses the project name; pass --name NAME to select another project.
project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)"
source "$project_dir/scripts/linux/project-context.sh"
resolve_project_context "$project_dir" "$@"
if ((${#PROJECT_POSITIONAL_ARGS[@]} < 1)); then
    printf 'Usage: %s {scriptengine|modfolder} [--with-dependencies] [--name PROJECT_NAME]\n' "$0" >&2
    exit 2
fi

deployment_target="${PROJECT_POSITIONAL_ARGS[0]}"
with_dependencies=false
for option in "${PROJECT_POSITIONAL_ARGS[@]:1}"; do
    case "$option" in
        --with-dependencies)
            if [[ "$with_dependencies" == true ]]; then
                printf 'Specify --with-dependencies only once\n' >&2
                exit 2
            fi
            with_dependencies=true
            ;;
        *)
            printf 'Unknown deployment option: %s\n' "$option" >&2
            printf 'Usage: %s {scriptengine|modfolder} [--with-dependencies] [--name PROJECT_NAME]\n' "$0" >&2
            exit 2
            ;;
    esac
done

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

case "$deployment_target" in
    scriptengine)
        destination="$scripts_dir/$mod_name"
        plugin_mode="debug"
        ;;
    modfolder)
        destination="$mod_dir/$mod_name"
        plugin_mode="prod"
        ;;
    *)
        printf 'Usage: %s {scriptengine|modfolder} [--with-dependencies] [--name PROJECT_NAME]\n' "$0" >&2
        exit 2
        ;;
esac

deploy_local_dependencies() {
    local workspace_root current_guid dependency_guid metadata candidate_dir candidate_guid
    local dependency_dir dependency_name dependency_script
    local chain="${KOIHIME_DEPLOY_CHAIN:-}"
    local -a matching_projects=()
    local -a project_files=()

    current_guid="$(jq -er '.GUID | strings' "$project_dir/modinfo.json")"
    if ! jq -e '(.Dependencies | type == "array") and all(.Dependencies[]; type == "string")' \
        "$project_dir/modinfo.json" >/dev/null; then
        printf 'Invalid Dependencies list in %s/modinfo.json\n' "$project_dir" >&2
        exit 1
    fi

    if [[ ":$chain:" == *":$current_guid:"* ]]; then
        printf 'Skipping already visited ScriptEngine dependency %s (%s)\n' "$PROJECT_NAME" "$current_guid"
        exit 0
    fi
    export KOIHIME_DEPLOY_CHAIN="${chain}${current_guid}:"

    workspace_root="$(dotnet msbuild "$PROJECT_FILE" -getProperty:LBOLModdingWorkspace -nologo)"
    if [[ -z "$workspace_root" ]]; then
        workspace_root="$(dirname -- "$project_dir")"
    fi
    if [[ ! -d "$workspace_root" ]]; then
        printf 'Modding workspace directory does not exist: %s\n' "$workspace_root" >&2
        exit 1
    fi

    while IFS= read -r dependency_guid; do
        matching_projects=()
        while IFS= read -r -d '' metadata; do
            candidate_dir="${metadata%/modinfo.json}"
            candidate_guid="$(jq -er '.GUID | strings' "$metadata" 2>/dev/null || true)"
            if [[ -n "$candidate_guid" ]] &&
                jq -e --arg dependency_guid "$dependency_guid" \
                    '(.GUID | ascii_downcase) == ($dependency_guid | ascii_downcase)' \
                    "$metadata" >/dev/null 2>&1; then
                matching_projects+=("$candidate_dir")
            fi
        done < <(find "$workspace_root" -mindepth 2 -maxdepth 2 -type f -name modinfo.json -print0)

        if ((${#matching_projects[@]} > 1)); then
            printf 'Multiple local projects provide dependency %s:\n' "$dependency_guid" >&2
            printf '  %s\n' "${matching_projects[@]}" >&2
            exit 1
        fi
        if ((${#matching_projects[@]} == 0)); then
            printf 'No local project found for dependency %s; this script will not deploy it.\n' "$dependency_guid"
            continue
        fi

        dependency_dir="${matching_projects[0]}"
        [[ "$dependency_dir" == "$project_dir" ]] && continue
        dependency_script="$dependency_dir/scripts/linux/deploy.sh"
        if [[ ! -f "$dependency_script" ]]; then
            printf 'Local dependency %s has no deploy script: %s\n' \
                "$dependency_guid" "$dependency_script" >&2
            exit 1
        fi

        mapfile -t project_files < <(find "$dependency_dir" -maxdepth 1 -type f -name '*.csproj' -print | sort)
        if ((${#project_files[@]} != 1)); then
            printf 'Expected one project file in local dependency %s\n' "$dependency_dir" >&2
            exit 1
        fi

        dependency_name="$(basename -- "${project_files[0]}" .csproj)"
        printf 'Deploying local dependency %s (%s) to %s\n' \
            "$dependency_name" "$dependency_guid" "$deployment_target"
        bash "$dependency_script" "$deployment_target" --name "$dependency_name" --with-dependencies
    done < <(jq -er '.Dependencies[]? | strings' "$project_dir/modinfo.json")
}

if [[ "$plugin_mode" == "debug" || "$with_dependencies" == true ]]; then
    deploy_local_dependencies
fi

# Switch to debug plugins before a ScriptEngine deployment; production mode restores
# the disabled game mod folder before the release is copied into Mods.
if [[ "$plugin_mode" == "debug" ]]; then
    bash "$project_dir/scripts/linux/set-scriptengine-mode.sh" "$plugin_mode" --name "$PROJECT_NAME"
fi
bash "$project_dir/scripts/linux/prepare-release.sh" --name "$PROJECT_NAME"

if [[ "$plugin_mode" == "prod" ]]; then
    bash "$project_dir/scripts/linux/set-scriptengine-mode.sh" "$plugin_mode" --name "$PROJECT_NAME"
fi

# Replace only this mod's ScriptEngine directory so deployed dependencies and other mods remain installed.
rm -rf -- "$destination"
mkdir -p "$destination"
cp -a "$release_dir/." "$destination/"

if [[ "$plugin_mode" == "debug" ]]; then
    assembly_name="$(dotnet msbuild "$PROJECT_FILE" -getProperty:AssemblyName -nologo)"
    target_framework="$(dotnet msbuild "$PROJECT_FILE" -getProperty:TargetFramework -nologo)"
    symbols_file="$project_dir/bin/Release/$target_framework/publish/$assembly_name.pdb"
    if [[ ! -f "$symbols_file" ]]; then
        printf 'ScriptEngine deployment requires the published symbols file: %s\n' "$symbols_file" >&2
        exit 1
    fi

    install -D "$symbols_file" "$destination/$assembly_name.pdb"
fi

printf 'Deployed clean %s release to %s\n' "$PROJECT_NAME" "$destination"
