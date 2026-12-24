#!/bin/bash
# Ejecuta las pruebas de la API en un contenedor .NET 8 (mismo runtime que producción).
# Uso desde la raíz del repo, en Git Bash:
#   bash tests/run-tests.sh               # solo pruebas
#   bash tests/run-tests.sh --cobertura   # pruebas + reporte de cobertura en tests/cobertura/
# Copia backend/ y tests/ dentro del contenedor para no mezclar bin/obj de Windows y Linux.
set -euo pipefail

raiz="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"

cobertura=0
if [ "${1:-}" = "--cobertura" ]; then
  cobertura=1
fi

preparar='mkdir /work && cp -r /src/backend /work/ && mkdir /work/tests \
  && cp -r /src/tests/ProviEmplea.Api.Tests /work/tests/ && cd /work \
  && rm -rf backend/bin backend/obj tests/*/bin tests/*/obj'

if [ "$cobertura" -eq 0 ]; then
  MSYS_NO_PATHCONV=1 docker run --rm \
    -v "${raiz}:/src:ro" \
    -v proviemplea-nuget:/root/.nuget/packages \
    mcr.microsoft.com/dotnet/sdk:8.0 \
    bash -c "${preparar} && dotnet test tests/ProviEmplea.Api.Tests --nologo -warnaserror"
  exit 0
fi

# Cobertura: coverlet (colector) + ReportGenerator. El reporte queda en tests/cobertura/
# (ignorado por git): index.html, Summary.txt y SummaryGithub.md.
salida="$(cd "$(dirname "$0")" && pwd -W 2>/dev/null || pwd)/cobertura"
rm -rf "$(dirname "$0")/cobertura"
mkdir -p "$(dirname "$0")/cobertura"

MSYS_NO_PATHCONV=1 docker run --rm \
  -v "${raiz}:/src:ro" \
  -v "${salida}:/out" \
  -v proviemplea-nuget:/root/.nuget/packages \
  -v proviemplea-dotnet-tools:/root/.dotnet/tools \
  mcr.microsoft.com/dotnet/sdk:8.0 \
  bash -c "${preparar} \
    && dotnet test tests/ProviEmplea.Api.Tests --nologo -warnaserror \
         --collect:'XPlat Code Coverage' --results-directory /work/resultados \
         --settings tests/ProviEmplea.Api.Tests/coverlet.runsettings \
    && (test -x /root/.dotnet/tools/reportgenerator \
        || dotnet tool install --tool-path /root/.dotnet/tools dotnet-reportgenerator-globaltool --version 5.3.11) \
    && /root/.dotnet/tools/reportgenerator \
         -reports:'/work/resultados/*/coverage.cobertura.xml' \
         -targetdir:/out \
         -reporttypes:'Html;TextSummary;MarkdownSummaryGithub' \
         -sourcedirs:/work/backend \
    && cat /out/Summary.txt"

echo
echo "Reporte HTML: tests/cobertura/index.html"
