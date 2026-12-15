#!/usr/bin/env bash
# Fails when any NuGet package (direct or transitive) has a known High or Critical advisory.
# Lower severities are printed but do not fail the job. Needs `dotnet restore` first and jq.
set -euo pipefail

SOLUTION="${1:-PMS.sln}"
FAIL_ON="${NUGET_FAIL_SEVERITIES:-High Critical}"

report="$(dotnet list "$SOLUTION" package --vulnerable --include-transitive --format json)"

rows="$(jq -r '
  [.projects[]? as $p
   | ($p.frameworks // [])[]
   | ((.topLevelPackages // []) + (.transitivePackages // []))[]
   | . as $pkg
   | ($pkg.vulnerabilities // [])[]
   | [($p.path | split("/") | last), $pkg.id, $pkg.resolvedVersion, .severity, .advisoryurl]
  ] | unique | .[] | @tsv' <<<"$report")"

if [[ -z "$rows" ]]; then
  echo "No known vulnerable NuGet packages."
  exit 0
fi

echo "Vulnerable NuGet packages:"
while IFS=$'\t' read -r proj pkg ver sev url; do
  printf '  %-30s %-40s %-10s %-9s %s\n' "$proj" "$pkg" "$ver" "$sev" "$url"
done <<<"$rows"

blocking=0
while IFS=$'\t' read -r _ _ _ severity _; do
  for s in $FAIL_ON; do
    [[ "$severity" == "$s" ]] && blocking=$((blocking + 1))
  done
done <<<"$rows"

if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
  {
    echo "### Vulnerable NuGet packages"
    echo
    echo "| Project | Package | Version | Severity | Advisory |"
    echo "|---|---|---|---|---|"
    while IFS=$'\t' read -r proj pkg ver sev url; do
      echo "| $proj | $pkg | $ver | $sev | $url |"
    done <<<"$rows"
  } >>"$GITHUB_STEP_SUMMARY"
fi

if (( blocking > 0 )); then
  echo "::error::$blocking vulnerable package reference(s) at severity: $FAIL_ON"
  exit 1
fi
echo "Only low/moderate findings; not failing the build."
