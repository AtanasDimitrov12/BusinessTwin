#!/usr/bin/env bash
# Code coverage of the engine and API tests, as an HTML report (api/coverage-report/index.html) and a summary.
# Usage: ./coverage.sh   (from api/; add BT_TEST_POSTGRES=... to measure against PostgreSQL)
set -euo pipefail
cd "$(dirname "$0")"
rm -rf TestResults/coverage coverage-report
dotnet tool restore >/dev/null
dotnet test --collect:"XPlat Code Coverage" --results-directory TestResults/coverage
# Migrations and compiler-generated code (OpenAPI source generator) are not our code: left out of the figures.
dotnet reportgenerator -reports:"TestResults/coverage/**/coverage.cobertura.xml" -targetdir:coverage-report \
  -reporttypes:"Html;TextSummary;MarkdownSummaryGithub" \
  -classfilters:"-BusinessTwin.Api.Data.Migrations.*;-Microsoft.*;-System.*"
sed -n '/Line coverage/,/Method coverage/p' coverage-report/Summary.txt
echo "Report: $(pwd)/coverage-report/index.html"
