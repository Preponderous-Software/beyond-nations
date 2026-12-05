#!/usr/bin/env bash
# Re-vendors pet-core's C# client at the tag given (default: the one in PIN) and rewrites PIN and SHA256SUMS.
# Usage: src/BeyondNations.Core/vendor/pet-core/update.sh [tag]
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
tag="${1:-$(sed -n 's/^tag //p' "$here/PIN")}"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
git clone -q --depth 1 --branch "$tag" https://github.com/Preponderous-Software/pet-core "$work/pet-core"
commit="$(git -C "$work/pet-core" rev-parse HEAD)"
rm -f "$here"/*.cs
cp "$work/pet-core/clients/csharp/PetCore/"*.cs "$here/"
cp "$work/pet-core/LICENSE" "$here/LICENSE"
(cd "$here" && sha256sum *.cs LICENSE > SHA256SUMS)
printf 'https://github.com/Preponderous-Software/pet-core\ntag %s\ncommit %s\npath clients/csharp/PetCore\n' "$tag" "$commit" > "$here/PIN"
echo "pet-core $tag ($commit) vendored"
