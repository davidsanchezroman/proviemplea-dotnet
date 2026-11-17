#!/bin/bash
# Ejecuta las pruebas de la API en un contenedor .NET 8 (mismo runtime que producción).
# Uso desde la raíz del repo, en Git Bash:  bash tests/run-tests.sh
# Copia backend/ y tests/ dentro del contenedor para no mezclar bin/obj de Windows y Linux.
set -euo pipefail

raiz="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"

MSYS_NO_PATHCONV=1 docker run --rm \
  -v "${raiz}:/src:ro" \
  -v proviemplea-nuget:/root/.nuget/packages \
  mcr.microsoft.com/dotnet/sdk:8.0 \
  bash -c 'mkdir /work && cp -r /src/backend /src/tests /work/ && cd /work \
    && rm -rf backend/bin backend/obj tests/*/bin tests/*/obj \
    && dotnet test tests/ProviEmplea.Api.Tests --nologo -warnaserror'
