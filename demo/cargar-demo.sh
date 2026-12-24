#!/bin/bash
# Carga datos de demostración usando la API real (registro, login, perfil y validación OMIL).
# Personas y empresas ficticias. Se puede ejecutar varias veces: lo que ya existe se omite.
#
# Requisitos: stack arriba (docker compose up -d) y ADMIN_EMAIL / ADMIN_PASSWORD en .env.
# Uso desde la raíz del repo:  bash demo/cargar-demo.sh
#
# Estado final pensado para la demo:
#   - 6 vecinos aprobados (visibles en la vitrina), con resumen, estudio, experiencia y curso de ejemplo
#   - Cada usuario demo otorga su consentimiento de datos personales por la API (V13 no presume
#     consentimientos: sin él, el perfil no aparece en la vitrina y la empresa no puede buscar).
#     Pedro Soto otorga además el consentimiento opcional de inclusión laboral (Ley 21.015).
#     Cada vecino autoriza también compartir su contacto con empresas: sin eso la OMIL no puede
#     derivar su caso (regla de la OMIL del 17/12).
#   - María Contreras PENDIENTE (la OMIL la aprueba en vivo)
#   - Luis Herrera RECHAZADO con motivo
#   - Andes Servicios Demo SpA aprobada (rrhh@andesdemo.cl) y Clínica Los Aromos PENDIENTE (rrhh@losaromos.cl)
#   - Cuentas de la reunión con la OMIL (clave Reunion2026!): Ana Reunión, vecina aprobada
#     (ana.reunion@demo.cl), y Empresa Reunion Demo SpA aprobada (rrhh@reunion.cl)
#   - Un caso de intermediación "En gestión": Empresa Reunion Demo SpA solicita a Ana Reunión y la
#     OMIL lo autoriza, para mostrar "Ver CV ciego" (empresa) y "Mis solicitudes" (vecina)
# Contraseña de los demás usuarios demo: Demo2026!
# En Azure: API=https://<api> ENV_FILE=infra/secretos.env bash demo/cargar-demo.sh
set -uo pipefail

API="${API:-http://localhost:5000}"
RAIZ="$(cd "$(dirname "$0")/.." && pwd)"
TMP="$(mktemp -d)"; trap 'rm -rf "$TMP"' EXIT
# En Git Bash, curl (programa de Windows) no entiende rutas /tmp dentro de "-F campo=<archivo".
command -v cygpath > /dev/null && TMP="$(cygpath -m "$TMP")"

ENV_FILE="${ENV_FILE:-$RAIZ/.env}"
[ -f "$ENV_FILE" ] && { set -a; . "$ENV_FILE"; set +a; }
# Las claves por defecto son públicas (están en el repositorio): solo para uso local.
# En un sitio accesible desde internet, definir DEMO_CLAVE y DEMO_CLAVE_REUNION en ENV_FILE.
CLAVE_DEMO="${DEMO_CLAVE:-Demo2026!}"; CLAVE_REUNION="${DEMO_CLAVE_REUNION:-Reunion2026!}"; CLAVE="$CLAVE_DEMO"
case "$API" in http://localhost*) ;; *) [ -n "${DEMO_CLAVE:-}" ] && [ -n "${DEMO_CLAVE_REUNION:-}" ] || { echo "Definir DEMO_CLAVE y DEMO_CLAVE_REUNION para cargar en $API."; exit 1; };; esac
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

# consentir <token> <datos-personales|inclusion-laboral|contacto-empresas>: lo registra solo si no está vigente (idempotente).
consentir() {
  local tipo=DatosPersonales r; [ "$2" = inclusion-laboral ] && tipo=InclusionLaboral
  [ "$2" = contacto-empresas ] && tipo=ContactoEmpresas
  grep -q "\"tipo\":\"$tipo\",\"aceptado\":true" <<< "$(curl -s -H "Authorization: Bearer $1" "$API/api/consentimientos/me")" && return
  r=$(json PUT '{"acepta":true}' "/api/consentimientos/me/$2" "$1"); echo "    consentimiento $tipo: HTTP $(codigo "$r")"
}

# antecedente <token> <estudios|experiencias|cursos> <JSON>: lo agrega solo si el vecino aún no tiene ninguno.
antecedente() {
  [ "$(curl -s -H "Authorization: Bearer $1" "$API/api/vecinos/me/perfil/$2")" = "[]" ] || return
  local r; r=$(json POST "$3" "/api/vecinos/me/perfil/$2" "$1"); echo "    $2: HTTP $(codigo "$r")"
}

login() { local r; r=$(json POST "{\"email\":\"$1\",\"password\":\"$CLAVE\"}" /api/auth/login); [ "$(codigo "$r")" = 200 ] && cuerpo "$r"; }

# Comprobante de ejemplo legible y rotulado como ficticio (la OMIL lo abre desde la ficha del vecino).
cp "$RAIZ/demo/comprobante-demo.pdf" "$TMP/comprobante.pdf"

ADMIN=$(json POST "{\"email\":\"$ADMIN_EMAIL\",\"password\":\"$ADMIN_PASSWORD\"}" /api/auth/login)
[ "$(codigo "$ADMIN")" = 200 ] || { echo "No se pudo iniciar sesión como admin OMIL ($ADMIN_EMAIL)."; exit 1; }
TOKEN_ADMIN=$(campo "$(cuerpo "$ADMIN")" token)
PROVIDENCIA=$(curl -s "$API/api/comunas" | sed -n 's/^\[{"id":\([0-9]*\).*/\1/p')

# vecino <cuerpoRun> <nombre> <email> <estadoFinal> <motivo> <perfilJSON> [estudioJSON] [experienciaJSON] [cursoJSON]
vecino() {
  local run="${1:0:${#1}-6}.${1: -6:3}.${1: -3}-$(dv "$1")" nombre=$2 email=$3 estado=$4 motivo=$5 perfil=$6 r id token
  local estudio=${7:-} experiencia=${8:-} curso=${9:-}
  printf '%s' "$nombre" > "$TMP/nombre.txt"
  r=$(curl -s -X POST "$API/api/vecinos/registro" -w '\n%{http_code}' \
      -F "Run=$run" -F "NombreCompleto=<$TMP/nombre.txt" -F "Email=$email" -F "Password=$CLAVE" \
      -F "ComunaId=$PROVIDENCIA" -F "AceptaTratamientoDatos=true" \
      -F "Comprobante=@$TMP/comprobante.pdf;type=application/pdf")
  case "$(codigo "$r")" in 201) echo "  + registrado: $nombre";; 409) echo "  = ya existía: $nombre";; *) echo "  ! error registrando $nombre: $(cuerpo "$r")"; return;; esac

  local sesion; sesion=$(login "$email") || { echo "    (no puede iniciar sesión; probablemente ya fue rechazado)"; return; }
  id=$(campo "$sesion" usuarioId); token=$(campo "$sesion" token)
  consentir "$token" datos-personales
  consentir "$token" contacto-empresas
  # La marca Ley 21.015 exige antes el consentimiento separado de inclusión laboral.
  grep -q '"discapacidadLey21015":true' <<< "$perfil" && consentir "$token" inclusion-laboral
  r=$(json PUT "$perfil" /api/vecinos/me/perfil "$token"); echo "    perfil: HTTP $(codigo "$r")"
  [ -n "$estudio" ] && antecedente "$token" estudios "$estudio"
  [ -n "$experiencia" ] && antecedente "$token" experiencias "$experiencia"
  [ -n "$curso" ] && antecedente "$token" cursos "$curso"

  if [ "$estado" != Pendiente ] && [ "$(campo "$sesion" estadoValidacion)" != "$estado" ]; then
    local decision="{\"estado\":\"$estado\"${motivo:+,\"motivo\":\"$motivo\"}}"
    r=$(json PATCH "$decision" "/api/admin/vecinos/$id/estado" "$TOKEN_ADMIN"); echo "    OMIL -> $estado: HTTP $(codigo "$r")"
  fi
}

perfil() { # carrera nivel años renta ley21015 competencias(JSON) idiomas(JSON {nombre,nivel}) [resumen]
  printf '{"carreraOcupacion":"%s","nivelEducacional":"%s","anosExperiencia":%s,"pretensionRenta":%s,"discapacidadLey21015":%s,"competencias":%s,"idiomas":%s,"resumenLaboral":"%s"}'     "$1" "$2" "$3" "$4" "$5" "$6" "$7" "${8:-}"; }

curso() { # nombre año
  printf '{"nombre":"%s","anioObtencion":%s}' "$@"; }

estudio() { # titulo nivel institucion inicio termino
  printf '{"titulo":"%s","nivelEducacional":"%s","institucion":"%s","fechaInicio":"%s","fechaTermino":"%s","enCurso":false}' "$@"; }

experiencia() { # cargo empresa descripcion inicio [termino] (sin término = trabajo actual)
  if [ -n "${5:-}" ]; then
    printf '{"cargo":"%s","empresa":"%s","descripcion":"%s","fechaInicio":"%s","fechaTermino":"%s","actualmenteTrabajando":false}' "$@"
  else
    printf '{"cargo":"%s","empresa":"%s","descripcion":"%s","fechaInicio":"%s","fechaTermino":null,"actualmenteTrabajando":true}' "$1" "$2" "$3" "$4"
  fi; }

echo "== Vecinos"
vecino 13245678 "Camila Fuentes"   camila.fuentes@demo.cl   Aprobada "" "$(perfil 'Analista de datos' Universitaria 3 1100000 false '["SQL","Power BI","Python","Excel avanzado"]' '[{"nombre":"Inglés","nivel":"Intermedio"}]' 'Analista con foco en reportes comerciales y visualización de datos.')" \
  "$(estudio 'Ingeniería en Estadística' Universitaria 'Universidad Demo' 2015-03-01 2020-12-15)" \
  "$(experiencia 'Analista de datos' 'Retail Demo Ltda.' 'Reportes de ventas en Power BI.' 2021-03-01)" \
  "$(curso 'Power BI para análisis de negocio' 2022)"
vecino 14567890 "Jorge Muñoz"      jorge.munoz@demo.cl      Aprobada "" "$(perfil 'Técnico en electricidad' Técnica 12 900000 false '["Instalaciones eléctricas","Mantención industrial","Lectura de planos"]' '[]' 'Técnico con experiencia en mantención eléctrica industrial.')" \
  "$(estudio 'Técnico en electricidad industrial' Técnica 'Instituto Demo' 2008-03-01 2010-12-15)" \
  "$(experiencia 'Técnico eléctrico' 'Mantenciones Demo SpA' 'Mantención de tableros industriales.' 2011-01-03 2024-06-30)" \
  "$(curso 'Seguridad en instalaciones eléctricas' 2019)"
vecino 17890123 "Valentina Rojas"  valentina.rojas@demo.cl  Aprobada "" "$(perfil 'Diseñadora gráfica' Universitaria 5 1300000 false '["Adobe Illustrator","Figma","Branding"]' '[{"nombre":"Inglés","nivel":"Avanzado"},{"nombre":"Portugués","nivel":"Básico"}]' 'Diseñadora orientada a identidad de marca y piezas digitales.')" \
  "$(estudio 'Diseño gráfico' Universitaria 'Universidad Demo' 2013-03-01 2017-12-15)" \
  "$(experiencia 'Diseñadora' 'Agencia Demo' 'Identidad visual para clientes.' 2019-04-01)" \
  "$(curso 'Diseño de interfaces en Figma' 2021)"
vecino 18234567 "Pedro Soto"       pedro.soto@demo.cl       Aprobada "" "$(perfil 'Asistente administrativo' Media 8 650000 true '["Excel","Atención de público","Facturación"]' '[]' 'Asistente con experiencia en facturación y atención de público.')" \
  "$(estudio 'Enseñanza media técnico-profesional' Media 'Liceo Demo' 2008-03-01 2011-12-15)" \
  "$(experiencia 'Asistente administrativo' 'Servicios Demo Ltda.' 'Facturación y atención de público.' 2016-05-02)" \
  "$(curso 'Excel intermedio' 2020)"
vecino 19876543 "Francisca Díaz"   francisca.diaz@demo.cl   Aprobada "" "$(perfil 'Enfermera' Universitaria 6 1600000 false '["Atención clínica","Urgencias","Registro clínico"]' '[{"nombre":"Inglés","nivel":"Básico"}]' 'Enfermera con experiencia en servicios de urgencia.')" \
  "$(estudio 'Enfermería' Universitaria 'Universidad Demo' 2012-03-01 2017-12-15)" \
  "$(experiencia 'Enfermera de urgencias' 'Clínica Demo' 'Atención en servicio de urgencia.' 2018-03-01)" \
  "$(curso 'Reanimación cardiopulmonar avanzada' 2023)"
vecino 20123456 "Matías González"  matias.gonzalez@demo.cl  Aprobada "" "$(perfil 'Desarrollador web' Técnica 2 950000 false '["JavaScript","React","C#"]' '[{"nombre":"Inglés","nivel":"Intermedio"}]' 'Desarrollador web enfocado en aplicaciones React.')" \
  "$(estudio 'Analista programador' Técnica 'Instituto Demo' 2019-03-01 2021-12-15)" \
  "$(experiencia 'Desarrollador web' 'Software Demo SpA' 'Desarrollo de aplicaciones React.' 2022-03-01)" \
  "$(curso 'Desarrollo de APIs con .NET' 2023)"
vecino 21345678 "María Contreras"  maria.contreras@demo.cl  Pendiente "" "$(perfil 'Ejecutiva comercial' Media 4 700000 false '["Ventas","Atención al cliente","Caja"]' '[{"nombre":"Inglés","nivel":"Básico"}]')"
vecino 22456789 "Luis Herrera"     luis.herrera@demo.cl     Rechazada "El comprobante corresponde a un domicilio fuera de Providencia." "$(perfil 'Bodeguero' Media 10 600000 false '["Logística","Grúa horquilla"]' '[]')"
# Reunión con la OMIL: la clave se pasa solo a esta llamada (login() también la usa).
CLAVE="$CLAVE_REUNION" vecino 23567891 "Ana Reunión" ana.reunion@demo.cl Aprobada "" "$(perfil 'Analista de integración' Universitaria 4 1200000 false '["Integración de sistemas","APIs REST","SQL","Postman"]' '[{"nombre":"Inglés","nivel":"Intermedio"}]' 'Analista de integración de sistemas y APIs REST.')" \
  "$(estudio 'Ingeniería en Informática' Universitaria 'Universidad Demo' 2014-03-01 2019-12-15)" \
  "$(experiencia 'Analista de integración' 'Integraciones Demo SpA' 'Integración de APIs REST.' 2020-08-03)" \
  "$(curso 'Integración de servicios REST' 2021)"

echo "== Empresas"
empresa() { # rutCuerpo razon email nombreAdmin runCuerpo tipo estado
  local rut="${1:0:2}.${1:2:3}.${1:5:3}-$(dv "$1")" run="${5:0:${#5}-6}.${5: -6:3}.${5: -3}-$(dv "$5")" r rubro
  rubro=$(curl -s "$API/api/rubros" | sed -n 's/^\[{"id":\([0-9]*\).*/\1/p')
  r=$(json POST "{\"run\":\"$run\",\"nombreCompleto\":\"$4\",\"email\":\"$3\",\"password\":\"$CLAVE\",\"rutEmpresa\":\"$rut\",\"razonSocial\":\"$2\",\"sectorIndustrialId\":$rubro,\"comunaId\":$PROVIDENCIA,\"tipoEmpresa\":\"$6\",\"aceptaTratamientoDatos\":true}" /api/empresas/registro)
  case "$(codigo "$r")" in 201) echo "  + registrada: $2";; 409) echo "  = ya existía: $2";; *) echo "  ! error registrando $2: $(cuerpo "$r")"; return;; esac
  if [ "$7" = Aprobada ]; then
    local sesion token id; sesion=$(login "$3") || { echo "    (no puede iniciar sesión con $3)"; return; }
    token=$(campo "$sesion" token); id=$(campo "$(curl -s -H "Authorization: Bearer $token" "$API/api/empresas/me")" id)
    consentir "$token" datos-personales   # sin consentimiento vigente la empresa no puede buscar en la vitrina
    r=$(json PATCH '{"estado":"Aprobada"}' "/api/admin/empresas/$id/estado" "$TOKEN_ADMIN"); echo "    OMIL -> Aprobada: HTTP $(codigo "$r")"
  fi
}
empresa 77123456 "Andes Servicios Demo SpA"    rrhh@andesdemo.cl  "Ana Representante" 15987654 Mediana  Aprobada
empresa 76987654 "Clínica Los Aromos SpA"      rrhh@losaromos.cl  "Carlos Vidal"      16543210 Grande   Pendiente
CLAVE="$CLAVE_REUNION" empresa 78345612 "Empresa Reunion Demo SpA" rrhh@reunion.cl "Paula Reunión" 17345612 Pequeña Aprobada

echo "== Intermediación"
# Empresa Reunion Demo SpA solicita a Ana Reunión y la OMIL lo deja En gestión (todo por la API,
# cada paso queda en la bitácora). Si ya hay un caso activo, la API responde 409 y se omite.
CLAVE="$CLAVE_REUNION"
if sesion_ana=$(login ana.reunion@demo.cl) && sesion_emp=$(login rrhh@reunion.cl); then
  codigo_ana=$(campo "$(curl -s -H "Authorization: Bearer $(campo "$sesion_ana" token)" "$API/api/vecinos/me/perfil")" codigoTalento)
  r=$(json POST "{\"solicitudes\":[{\"codigoTalento\":\"$codigo_ana\",\"cargoReferencia\":\"Analista de integración\",\"mensajeEmpresa\":\"Buscamos apoyo para integrar nuestros sistemas de ventas.\"}]}"       /api/empresa/intermediaciones "$(campo "$sesion_emp" token)")
  case "$(codigo "$r")" in
    201) id=$(campo "$(cuerpo "$r")" id); echo "  + solicitud #$id ($codigo_ana)"
         r=$(json PATCH '' "/api/admin/solicitudes-talento/$id/autorizar" "$TOKEN_ADMIN"); echo "    OMIL -> EnGestion: HTTP $(codigo "$r")";;
    409) echo "  = ya existía un caso activo para $codigo_ana";;
    *)   echo "  ! error creando la solicitud: $(cuerpo "$r")";;
  esac
else
  echo "  ! no se pudo iniciar sesión con las cuentas de la reunión"
fi
CLAVE="$CLAVE_DEMO"

echo "== Resumen"
r=$(curl -s -H "Authorization: Bearer $TOKEN_ADMIN" "$API/api/admin/vecinos?estado=Pendiente"); echo "  vecinos pendientes: $(campo "$r" totalResultados)"
r=$(curl -s -H "Authorization: Bearer $TOKEN_ADMIN" "$API/api/admin/empresas?estado=Pendiente"); echo "  empresas pendientes: $(campo "$r" totalResultados)"
case "$API" in http://localhost*) echo "  Contraseña de usuarios demo: $CLAVE_DEMO (cuentas de la reunión: $CLAVE_REUNION)";; *) echo "  Contraseñas demo: ver $ENV_FILE";; esac
