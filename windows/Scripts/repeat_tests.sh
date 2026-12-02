#!/usr/bin/env bash
set -euo pipefail

count="${1:-50}"
if ! [[ "$count" =~ ^[1-9][0-9]*$ ]]; then
    echo "Usage: $0 [positive-integer-count]" >&2
    exit 2
fi

case "$0" in
    */*) script_dir="${0%/*}" ;;
    *) script_dir="." ;;
esac
cd "$script_dir/.."

dotnet build Svaram.Portable.slnx --nologo -v q

i=1
while [ "$i" -le "$count" ]; do
    dotnet test Svaram.Portable.slnx --no-build --nologo -v q
    i=$((i + 1))
done

echo "$count runs passed"
