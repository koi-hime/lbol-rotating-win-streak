#!/usr/bin/env bash

# Resolve the project used by the portable scripts.
# By default, the project root must contain exactly one .csproj; a same-name
# .slnx/.sln is used for builds when present. Pass --name NAME to select a
# different root-level project. Remaining arguments are returned separately
# in PROJECT_POSITIONAL_ARGS for script-specific options such as deploy mode.
resolve_project_context() {
    local project_dir="$1"
    shift

    local requested_name=""
    PROJECT_POSITIONAL_ARGS=()
    while (($#)); do
        case "$1" in
            --name)
                if (($# < 2)) || [[ -z "$2" ]]; then
                    printf 'Missing value for --name\n' >&2
                    return 2
                fi
                if [[ -n "$requested_name" ]]; then
                    printf 'Specify --name only once\n' >&2
                    return 2
                fi
                requested_name="$2"
                shift 2
                ;;
            --name=*)
                if [[ -n "$requested_name" || -z "${1#*=}" ]]; then
                    printf 'Specify one non-empty --name value\n' >&2
                    return 2
                fi
                requested_name="${1#*=}"
                shift
                ;;
            *)
                PROJECT_POSITIONAL_ARGS+=("$1")
                shift
                ;;
        esac
    done

    if [[ -n "$requested_name" ]]; then
        if [[ "$requested_name" == */* || "$requested_name" == "." || "$requested_name" == ".." ]]; then
            printf 'Project name must be a file name without a path: %s\n' "$requested_name" >&2
            return 2
        fi
        PROJECT_NAME="$requested_name"
    else
        local -a project_files=()
        mapfile -t project_files < <(find "$project_dir" -maxdepth 1 -type f -name '*.csproj' -print | sort)
        if ((${#project_files[@]} != 1)); then
            printf 'Expected one project file in %s; specify one with --name NAME\n' "$project_dir" >&2
            return 2
        fi
        PROJECT_NAME="$(basename -- "${project_files[0]}" .csproj)"
    fi

    PROJECT_FILE="$project_dir/$PROJECT_NAME.csproj"
    if [[ ! -f "$PROJECT_FILE" ]]; then
        printf 'Project file not found: %s\n' "$PROJECT_FILE" >&2
        return 2
    fi

    if [[ -f "$project_dir/$PROJECT_NAME.slnx" ]]; then
        SOLUTION_FILE="$project_dir/$PROJECT_NAME.slnx"
    elif [[ -f "$project_dir/$PROJECT_NAME.sln" ]]; then
        SOLUTION_FILE="$project_dir/$PROJECT_NAME.sln"
    else
        SOLUTION_FILE=""
    fi

    BUILD_TARGET="${SOLUTION_FILE:-$PROJECT_FILE}"
}
