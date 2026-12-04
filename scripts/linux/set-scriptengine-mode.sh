#!/usr/bin/env bash
set -euo pipefail

# Switch ScriptEngine's plugin folders and the selected mod folder together.
# --name NAME selects the mod project and determines its Mods/ folder name.
project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)"
source "$project_dir/scripts/linux/project-context.sh"
resolve_project_context "$project_dir" "$@"
if ((${#PROJECT_POSITIONAL_ARGS[@]} < 1 || ${#PROJECT_POSITIONAL_ARGS[@]} > 2)); then
    printf 'Usage: %s {debug|prod} [BepInEx-directory] [--name PROJECT_NAME]\n' "$0" >&2
    exit 2
fi

mode="${PROJECT_POSITIONAL_ARGS[0]}"
if [[ "$mode" != "debug" && "$mode" != "prod" ]]; then
    printf 'Usage: %s {debug|prod} [BepInEx-directory] [--name PROJECT_NAME]\n' "$0" >&2
    exit 2
fi

# Read the same SteamInstall property imported by the C# project.
steamapps_dir="$(dotnet msbuild "$PROJECT_FILE" -getProperty:SteamInstall -nologo)"
if [[ -z "$steamapps_dir" ]]; then
    printf 'SteamInstall is empty in %s/Directory.Build.props.user\n' "$project_dir" >&2
    exit 1
fi

game_dir="$steamapps_dir/common/LBoL"
workshop_mod_dir="$steamapps_dir/workshop/content/1140150/3483706823"
bepinex_dir="${PROJECT_POSITIONAL_ARGS[1]:-$workshop_mod_dir/BepInEx}"
plugins_dir="$bepinex_dir/plugins"
plugins_debug_dir="$bepinex_dir/plugins-debug"
plugins_prod_dir="$bepinex_dir/plugins-prod"
mod_dir="$game_dir/Mods/$PROJECT_NAME"
mod_disabled_dir="$game_dir/Mods-disabled/$PROJECT_NAME"

if [[ ! -d "$bepinex_dir" ]]; then
    printf 'BepInEx directory does not exist: %s\n' "$bepinex_dir" >&2
    exit 1
fi

path_exists() {
    [[ -e "$1" || -L "$1" ]]
}

# Move the installed game mod aside so it cannot load alongside the ScriptEngine copy.
# Refuse to move if a disabled copy already exists, rather than overwriting it.
disable_mod_folder() {
    if path_exists "$mod_dir"; then
        if path_exists "$mod_disabled_dir"; then
            printf 'Cannot disable mod: both %s and %s exist\n' "$mod_dir" "$mod_disabled_dir" >&2
            return 1
        fi

        mkdir -p -- "$(dirname -- "$mod_disabled_dir")"
        mv -- "$mod_dir" "$mod_disabled_dir"
        printf 'Disabled mod folder %s as %s\n' "$mod_dir" "$mod_disabled_dir"
    elif path_exists "$mod_disabled_dir"; then
        printf 'Mod folder is already disabled at %s\n' "$mod_disabled_dir"
    else
        printf 'Warning: mod folder not found at %s; nothing to disable\n' "$mod_dir" >&2
    fi
}

# Restore the disabled game mod for production use, without overwriting an active copy.
restore_mod_folder() {
    if path_exists "$mod_disabled_dir"; then
        if path_exists "$mod_dir"; then
            printf 'Cannot restore mod: both %s and %s exist\n' "$mod_dir" "$mod_disabled_dir" >&2
            return 1
        fi

        mkdir -p -- "$(dirname -- "$mod_dir")"
        mv -- "$mod_disabled_dir" "$mod_dir"
        printf 'Restored mod folder %s from %s\n' "$mod_dir" "$mod_disabled_dir"
    elif path_exists "$mod_dir"; then
        printf 'Mod folder is already active at %s\n' "$mod_dir"
    else
        printf 'Warning: mod folder not found at %s; nothing to restore\n' "$mod_disabled_dir" >&2
    fi
}

if [[ "$mode" == "debug" ]]; then
    debug_plugins_dir="$plugins_debug_dir"
    if [[ ! -d "$debug_plugins_dir" && -d "$plugins_dir" && -d "$plugins_prod_dir" ]]; then
        debug_plugins_dir="$plugins_dir"
    fi

    for plugin in DebugMode.dll ScriptEngine.dll; do
        if [[ ! -f "$debug_plugins_dir/$plugin" ]]; then
            printf 'Warning: %s is missing from %s; ScriptEngine and debug mode will not function and the mod will not run in `scripts`\n' \
                "$plugin" "$debug_plugins_dir" >&2
        fi
    done
fi

# Keep production and ScriptEngine plugin folders separate while switching modes.
case "$mode" in
    debug)
        if [[ -d "$plugins_dir" && -d "$plugins_prod_dir" ]] && ! path_exists "$plugins_debug_dir"; then
            disable_mod_folder
            printf 'Debug plugins are already active in %s\n' "$plugins_dir"
            exit 0
        fi

        if [[ -d "$plugins_dir" && -d "$plugins_debug_dir" ]] && ! path_exists "$plugins_prod_dir"; then
            disable_mod_folder
            mv -- "$plugins_dir" "$plugins_prod_dir"
            mv -- "$plugins_debug_dir" "$plugins_dir"
            printf 'Activated debug plugins in %s; saved production plugins as %s\n' "$plugins_dir" "$plugins_prod_dir"
            exit 0
        fi

        if ! path_exists "$plugins_dir" && [[ -d "$plugins_debug_dir" && -d "$plugins_prod_dir" ]]; then
            disable_mod_folder
            mv -- "$plugins_debug_dir" "$plugins_dir"
            printf 'Completed activation of debug plugins in %s\n' "$plugins_dir"
            exit 0
        fi
        ;;
    prod)
        if [[ -d "$plugins_dir" && -d "$plugins_debug_dir" ]] && ! path_exists "$plugins_prod_dir"; then
            restore_mod_folder
            printf 'Production plugins are already active in %s\n' "$plugins_dir"
            exit 0
        fi

        if [[ -d "$plugins_dir" && -d "$plugins_prod_dir" ]] && ! path_exists "$plugins_debug_dir"; then
            restore_mod_folder
            mv -- "$plugins_dir" "$plugins_debug_dir"
            mv -- "$plugins_prod_dir" "$plugins_dir"
            printf 'Restored production plugins in %s; saved debug plugins as %s\n' "$plugins_dir" "$plugins_debug_dir"
            exit 0
        fi

        if ! path_exists "$plugins_dir" && [[ -d "$plugins_debug_dir" && -d "$plugins_prod_dir" ]]; then
            restore_mod_folder
            mv -- "$plugins_prod_dir" "$plugins_dir"
            printf 'Completed restoration of production plugins in %s\n' "$plugins_dir"
            exit 0
        fi
        ;;
esac

printf 'Cannot set %s plugin mode: unexpected folder state under %s\n' "$mode" "$bepinex_dir" >&2
exit 1
