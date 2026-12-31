#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ARGS=()

usage() {
  cat <<'EOF'
Автосборка Download Helper из исходников (обёртка над build.ps1).

Использование:
  ./build.sh [--skip-tests] [--skip-installer] [--dotnet PATH] [--iscc PATH] [--node PATH]

Требуется PowerShell 7 (pwsh) или Windows PowerShell (в Git Bash/WSL).
Для установщика EXE нужен Windows и Inno Setup 6/7; без Inno Setup
собирается portable ZIP. На Linux/macOS без PowerShell скрипт не запустится.
EOF
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    -h|--help)
      usage
      exit 0
      ;;
    --skip-tests)
      ARGS+=("-SkipTests")
      shift
      ;;
    --skip-installer)
      ARGS+=("-SkipInstaller")
      shift
      ;;
    --dotnet)
      [[ $# -ge 2 ]] || { echo "Не указан путь после --dotnet" >&2; exit 2; }
      ARGS+=("-DotNetPath" "$2")
      shift 2
      ;;
    --dotnet=*)
      ARGS+=("-DotNetPath" "${1#--dotnet=}")
      shift
      ;;
    --iscc)
      [[ $# -ge 2 ]] || { echo "Не указан путь после --iscc" >&2; exit 2; }
      ARGS+=("-IsccPath" "$2")
      shift 2
      ;;
    --iscc=*)
      ARGS+=("-IsccPath" "${1#--iscc=}")
      shift
      ;;
    --node)
      [[ $# -ge 2 ]] || { echo "Не указан путь после --node" >&2; exit 2; }
      ARGS+=("-NodePath" "$2")
      shift 2
      ;;
    --node=*)
      ARGS+=("-NodePath" "${1#--node=}")
      shift
      ;;
    *)
      echo "Неизвестный аргумент: $1 (см. --help)" >&2
      exit 2
      ;;
  esac
done

PS="${PWSH:-}"
if [[ -z "$PS" ]]; then
  if command -v pwsh >/dev/null 2>&1; then
    PS="$(command -v pwsh)"
  elif command -v powershell.exe >/dev/null 2>&1; then
    PS="$(command -v powershell.exe)"
  elif [[ -x /mnt/c/Windows/System32/WindowsPowerShell/v1.0/powershell.exe ]]; then
    PS="/mnt/c/Windows/System32/WindowsPowerShell/v1.0/powershell.exe"
  fi
fi

if [[ -z "$PS" ]]; then
  echo "Не найден PowerShell. Установите PowerShell 7 (pwsh): https://aka.ms/powershell" >&2
  exit 127
fi

SCRIPT="$ROOT/build.ps1"
if [[ "$PS" == *.exe ]] && command -v cygpath >/dev/null 2>&1; then
  SCRIPT="$(cygpath -w "$SCRIPT")"
elif [[ "$PS" == *.exe ]] && command -v wslpath >/dev/null 2>&1; then
  SCRIPT="$(wslpath -w "$SCRIPT")"
fi

exec "$PS" -NoProfile -ExecutionPolicy Bypass -File "$SCRIPT" "${ARGS[@]}"
