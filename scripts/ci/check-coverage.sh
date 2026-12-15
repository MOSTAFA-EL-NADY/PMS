#!/usr/bin/env bash
# Fails when line coverage in ReportGenerator's JsonSummary is below COVERAGE_MIN (percent).
set -euo pipefail

SUMMARY="${1:-coverage-report/Summary.json}"
MIN="${COVERAGE_MIN:-0}"

line="$(jq -r '.summary.linecoverage // 0' "$SUMMARY")"
branch="$(jq -r '.summary.branchcoverage // 0' "$SUMMARY")"

echo "Line coverage:   ${line}%"
echo "Branch coverage: ${branch}%"
echo "Minimum (line):  ${MIN}%"

if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
  printf '### Coverage\n\n| Line | Branch | Minimum |\n|---|---|---|\n| %s%% | %s%% | %s%% |\n' \
    "$line" "$branch" "$MIN" >>"$GITHUB_STEP_SUMMARY"
fi

if awk -v l="$line" -v m="$MIN" 'BEGIN { exit !(l + 0 < m + 0) }'; then
  echo "::error::Line coverage ${line}% is below the minimum ${MIN}%"
  exit 1
fi
