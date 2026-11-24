#!/bin/bash
# Carga datos de demostración usando la API real (registro, login, perfil y validación OMIL).
# Personas y empresas ficticias. Se puede ejecutar varias veces: lo que ya existe se omite.
#
# Requisitos: stack arriba (docker compose up -d) y ADMIN_EMAIL / ADMIN_PASSWORD en .env.
# Uso desde la raíz del repo:  bash demo/cargar-demo.sh
#
# Estado final pensado para la demo:
#   - 6 vecinos aprobados (visibles en la vitrina)
#   - María Contreras PENDIENTE (la OMIL la aprueba en vivo)
#   - Luis Herrera RECHAZADO con motivo
#   - Andes Servicios Demo SpA aprobada (rrhh@andesdemo.cl) y Clínica Los Aromos PENDIENTE (rrhh@losaromos.cl)
#   - Cuentas de la reunión con la OMIL (clave Reunion2026!): Ana Reunión, vecina aprobada
#     (ana.reunion@demo.cl), y Empresa Reunion Demo SpA aprobada (rrhh@reunion.cl)
# Contraseña de los demás usuarios demo: Demo2026!
set -uo pipefail

API="${API:-http://localhost:5000}"
CLAVE="Demo2026!"
RAIZ="$(cd "$(dirname "$0")/.." && pwd)"
TMP="$(mktemp -d)"; trap 'rm -rf "$TMP"' EXIT
# En Git Bash, curl (programa de Windows) no entiende rutas /tmp dentro de "-F campo=<archivo".
command -v cygpath > /dev/null && TMP="$(cygpath -m "$TMP")"

[ -f "$RAIZ/.env" ] && { set -a; . "$RAIZ/.env"; set +a; }
: "${ADMIN_EMAIL:?Definir ADMIN_EMAIL en .env}" "${ADMIN_PASSWORD:?Definir ADMIN_PASSWORD en .env}"

# Los textos con tildes se escriben a archivos UTF-8: en Windows, curl no recibe UTF-8 por argumentos.
json() { # método cuerpo ruta [token]
  local args=(-s -X "$1" "$API$3" -H "Content-Type: application/json" --data-binary @"$TMP/body.json" -w '\n%{http_code}')
  [ -n "${4:-}" ] && args+=(-H "Authorization: Bearer $4")
  printf '%s' "$2" > "$TMP/body.json"
  local r; r=$(curl "${args[@]}")
  # El login permite 10 intentos por minuto por IP (protección contra fuerza bruta): esperar y reintentar.
  if [ "$(tail -n1 <<< "$r")" = 429 ]; then
    echo "    (límite de inicios de sesión alcanzado; esperando 60 s...)" >&2
    sleep 61; r=$(curl "${args[@]}")
  fi
  printf '%s' "$r"; }
cuerpo() { sed '$d' <<< "$1"; }
codigo() { tail -n1 <<< "$1"; }
campo()  { sed -n "s/.*\"$2\":\"\{0,1\}\([^\",}]*\).*/\1/p" <<< "$1" | head -n1; }

# Dígito verificador del RUN (módulo 11).
dv() { local b=$1 s=0 f=2 i r; for ((i=${#b}-1; i>=0; i--)); do s=$((s + ${b:i:1} * f)); f=$((f == 7 ? 2 : f + 1)); done
       r=$((11 - s % 11)); case $r in 11) echo 0;; 10) echo K;; *) echo $r;; esac; }

login() { local r; r=$(json POST "{\"email\":\"$1\",\"password\":\"$CLAVE\"}" /api/auth/login); [ "$(codigo "$r")" = 200 ] && cuerpo "$r"; }

# Comprobante de ejemplo legible y rotulado como ficticio (la OMIL lo abre desde la ficha del vecino).
cp "$RAIZ/demo/comprobante-demo.pdf" "$TMP/comprobante.pdf"

ADMIN=$(json POST "{\"email\":\"$ADMIN_EMAIL\",\"password\":\"$ADMIN_PASSWORD\"}" /api/auth/login)
[ "$(codigo "$ADMIN")" = 200 ] || { echo "No se pudo iniciar sesión como admin OMIL ($ADMIN_EMAIL)."; exit 1; }
TOKEN_ADMIN=$(campo "$(cuerpo "$ADMIN")" token)
PROVIDENCIA=$(curl -s "$API/api/comunas" | sed -n 's/^\[{"id":\([0-9]*\).*/\1/p')

# vecino <cuerpoRun> <nombre> <email> <estadoFinal> <motivo> <perfilJSON>
vecino() {
  local run="${1:0:${#1}-6}.${1: -6:3}.${1: -3}-$(dv "$1")" nombre=$2 email=$3 estado=$4 motivo=$5 perfil=$6 r id token
  printf '%s' "$nombre" > "$TMP/nombre.txt"
  r=$(curl -s -X POST "$API/api/vecinos/registro" -w '\n%{http_code}' \
      -F "Run=$run" -F "NombreCompleto=<$TMP/nombre.txt" -F "Email=$email" -F "Password=$CLAVE" \
      -F "ComunaId=$PROVIDENCIA" -F "Comprobante=@$TMP/comprobante.pdf;type=application/pdf")
  case "$(codigo "$r")" in 201) echo "  + registrado: $nombre";; 409) echo "  = ya existía: $nombre";; *) echo "  ! error registrando $nombre: $(cuerpo "$r")"; return;; esac

  local sesion; sesion=$(login "$email") || { echo "    (no puede iniciar sesión; probablemente ya fue rechazado)"; return; }
  id=$(campo "$sesion" usuarioId); token=$(campo "$sesion" token)
  r=$(json PUT "$perfil" /api/vecinos/me/perfil "$token"); echo "    perfil: HTTP $(codigo "$r")"

  if [ "$estado" != Pendiente ] && [ "$(campo "$sesion" estadoValidacion)" != "$estado" ]; then
    local decision="{\"estado\":\"$estado\"${motivo:+,\"motivo\":\"$motivo\"}}"
    r=$(json PATCH "$decision" "/api/admin/vecinos/$id/estado" "$TOKEN_ADMIN"); echo "    OMIL -> $estado: HTTP $(codigo "$r")"
  fi
}

perfil() { # carrera nivel años renta ley21015 competencias(JSON) idiomas(JSON)
  printf '{"carreraOcupacion":"%s","nivelEducacional":"%s","anosExperiencia":%s,"pretensionRenta":%s,"discapacidadLey21015":%s,"competencias":%s,"idiomas":%s}' "$@"; }

echo "== Vecinos"
vecino 13245678 "Camila Fuentes"   camila.fuentes@demo.cl   Aprobada "" "$(perfil 'Analista de datos' Universitaria 3 1100000 false '["SQL","Power BI","Python","Excel avanzado"]' '["Inglés intermedio"]')"
vecino 14567890 "Jorge Muñoz"      jorge.munoz@demo.cl      Aprobada "" "$(perfil 'Técnico en electricidad' Técnica 12 900000 false '["Instalaciones eléctricas","Mantención industrial","Lectura de planos"]' '[]')"
vecino 17890123 "Valentina Rojas"  valentina.rojas@demo.cl  Aprobada "" "$(perfil 'Diseñadora gráfica' Universitaria 5 1300000 false '["Adobe Illustrator","Figma","Branding"]' '["Inglés avanzado","Portugués básico"]')"
vecino 18234567 "Pedro Soto"       pedro.soto@demo.cl       Aprobada "" "$(perfil 'Asistente administrativo' Media 8 650000 true '["Excel","Atención de público","Facturación"]' '[]')"
vecino 19876543 "Francisca Díaz"   francisca.diaz@demo.cl   Aprobada "" "$(perfil 'Enfermera' Universitaria 6 1600000 false '["Atención clínica","Urgencias","Registro clínico"]' '["Inglés básico"]')"
vecino 20123456 "Matías González"  matias.gonzalez@demo.cl  Aprobada "" "$(perfil 'Desarrollador web' Técnica 2 950000 false '["JavaScript","React","C#"]' '["Inglés intermedio"]')"
vecino 21345678 "María Contreras"  maria.contreras@demo.cl  Pendiente "" "$(perfil 'Ejecutiva comercial' Media 4 700000 false '["Ventas","Atención al cliente","Caja"]' '["Inglés básico"]')"
vecino 22456789 "Luis Herrera"     luis.herrera@demo.cl     Rechazada "El comprobante corresponde a un domicilio fuera de Providencia." "$(perfil 'Bodeguero' Media 10 600000 false '["Logística","Grúa horquilla"]' '[]')"
# Reunión con la OMIL: la clave se pasa solo a esta llamada (login() también la usa).
CLAVE="Reunion2026!" vecino 23567891 "Ana Reunión" ana.reunion@demo.cl Aprobada "" "$(perfil 'Analista de integración' Universitaria 4 1200000 false '["Integración de sistemas","APIs REST","SQL","Postman"]' '["Inglés intermedio"]')"

echo "== Empresas"
empresa() { # rutCuerpo razon email nombreAdmin runCuerpo tipo estado
  local rut="${1:0:2}.${1:2:3}.${1:5:3}-$(dv "$1")" run="${5:0:${#5}-6}.${5: -6:3}.${5: -3}-$(dv "$5")" r rubro
  rubro=$(curl -s "$API/api/rubros" | sed -n 's/^\[{"id":\([0-9]*\).*/\1/p')
  r=$(json POST "{\"run\":\"$run\",\"nombreCompleto\":\"$4\",\"email\":\"$3\",\"password\":\"$CLAVE\",\"rutEmpresa\":\"$rut\",\"razonSocial\":\"$2\",\"sectorIndustrialId\":$rubro,\"comunaId\":$PROVIDENCIA,\"tipoEmpresa\":\"$6\"}" /api/empresas/registro)
  case "$(codigo "$r")" in 201) echo "  + registrada: $2";; 409) echo "  = ya existía: $2";; *) echo "  ! error registrando $2: $(cuerpo "$r")"; return;; esac
  if [ "$7" = Aprobada ]; then
    local sesion token id; sesion=$(login "$3") || { echo "    (no puede iniciar sesión con $3)"; return; }
    token=$(campo "$sesion" token); id=$(campo "$(curl -s -H "Authorization: Bearer $token" "$API/api/empresas/me")" id)
    r=$(json PATCH '{"estado":"Aprobada"}' "/api/admin/empresas/$id/estado" "$TOKEN_ADMIN"); echo "    OMIL -> Aprobada: HTTP $(codigo "$r")"
  fi
}
empresa 77123456 "Andes Servicios Demo SpA"    rrhh@andesdemo.cl  "Ana Representante" 15987654 Mediana  Aprobada
empresa 76987654 "Clínica Los Aromos SpA"      rrhh@losaromos.cl  "Carlos Vidal"      16543210 Grande   Pendiente
CLAVE="Reunion2026!" empresa 78345612 "Empresa Reunion Demo SpA" rrhh@reunion.cl "Paula Reunión" 17345612 Pequeña Aprobada

echo "== Resumen"
r=$(curl -s -H "Authorization: Bearer $TOKEN_ADMIN" "$API/api/admin/vecinos?estado=Pendiente"); echo "  vecinos pendientes: $(campo "$r" totalResultados)"
r=$(curl -s -H "Authorization: Bearer $TOKEN_ADMIN" "$API/api/admin/empresas?estado=Pendiente"); echo "  empresas pendientes: $(campo "$r" totalResultados)"
echo "  Contraseña de usuarios demo: $CLAVE (cuentas de la reunión: Reunion2026!)"
