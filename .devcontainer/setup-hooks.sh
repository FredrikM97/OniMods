#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
hook="$root/.githooks/pre-commit"
mkdir -p "$root/.githooks"

if [[ -e "$hook" || -L "$hook" ]]; then
  if [[ ! -x "$hook" ]]; then
    echo "Existing pre-commit hook is not executable: $hook" >&2
    exit 1
  fi
  echo "Keeping existing pre-commit hook: $hook"
else
  cat > "$hook" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
cd "$root"

mapfile -d '' staged_paths < <(git diff --cached --name-only -z --diff-filter=ACMR)
staged_cs_files=()
for path in "${staged_paths[@]}"; do
  if [[ "$path" == *.cs ]]; then
    if ! git diff --quiet -- "$path"; then
      echo "Cannot format '$path': it has unstaged changes. Stage or stash them first." >&2
      exit 1
    fi
    staged_cs_files+=("$path")
  fi
done

if ((${#staged_cs_files[@]} == 0)); then
  exit 0
fi

dotnet format "$root/ONIMods.sln" --include "${staged_cs_files[@]}" --no-restore
git add -- "${staged_cs_files[@]}"
EOF
  chmod +x "$hook"
fi

git -C "$root" config --local core.hooksPath .githooks
