#!/usr/bin/env bash
set -euo pipefail

# Publish the selected project and assemble the files needed for deployment or Workshop upload.
# The output plugin filename comes from the project's AssemblyName property.
project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)"
source "$project_dir/scripts/linux/project-context.sh"
resolve_project_context "$project_dir" "$@"
if ((${#PROJECT_POSITIONAL_ARGS[@]})); then
    printf 'Usage: %s [--name PROJECT_NAME]\n' "$0" >&2
    exit 2
fi

release_dir="$project_dir/BepinexRelease"

bash "$project_dir/scripts/linux/update-metadata-timestamp.sh"
# Recreate the staging directory so removed source files cannot linger in the release.
rm -rf -- "$release_dir"

dotnet publish "$PROJECT_FILE" \
    --configuration Release \
    "/property:SolutionDir=$project_dir/" \
    /property:GenerateFullPaths=true \
    '/consoleloggerparameters:NoSummary;ForceNoAlign'

assembly_name="$(dotnet msbuild "$PROJECT_FILE" -getProperty:AssemblyName -nologo)"
target_framework="$(dotnet msbuild "$PROJECT_FILE" -getProperty:TargetFramework -nologo)"
if [[ -z "$assembly_name" || -z "$target_framework" ]]; then
    printf 'Could not resolve assembly name or target framework for %s\n' "$PROJECT_FILE" >&2
    exit 1
fi
publish_dir="$project_dir/bin/Release/$target_framework/publish"

# Collect the published assembly, metadata, icon, readme, and bundled resources.
mkdir -p "$release_dir"
install -D "$publish_dir/$assembly_name.dll" "$release_dir/$assembly_name.dll"
install -D "$project_dir/modinfo.json" "$release_dir/modinfo.json"
install -D "$project_dir/manifest.json" "$release_dir/manifest.json"
install -D "$project_dir/icon.png" "$release_dir/icon.png"
install -D "$project_dir/README.md" "$release_dir/README.md"
install -D "$project_dir/README-SteamWorkshop.bb" "$release_dir/README-SteamWorkshop.bb"
# install -D "$project_dir/Resources/LICENSE.md" "$release_dir/LICENSE.md"
