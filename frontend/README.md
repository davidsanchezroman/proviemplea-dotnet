# ProviEmplea: interfaz web

Aplicación de una sola página (React 19, Vite 8, Tailwind 3, React Router 7 y Axios) para los tres roles de ProviEmplea: vecino, empresa y funcionario de la OMIL. Consume la API .NET 8 descrita en el [README principal](../README.md) y en [`docs/api/openapi.json`](../docs/api/openapi.json).

La interfaz parte del portal del proyecto anterior (rama `frontend/nicol` de [GreudyInoa/proviemplea](https://github.com/GreudyInoa/proviemplea)). Aquí se adaptó a la identidad gráfica municipal y se conectó a la API nueva. El PDF que documentaba esa versión está en [`docs/antecedentes/`](../docs/antecedentes/). Se conserva como referencia del origen y ya no describe la interfaz actual.

## Documentación de la interfaz

| Tema | Dónde está |
|---|---|
| Instalación, conexión con la API, rutas por rol, estructura y producción | Este documento |
| Colores, tipografía, componentes, diseño móvil, accesibilidad y convenciones de código | [Guía de diseño](README-DISENO.md) |
| Pantallas y flujos de cada rol, con capturas | [Manual de usuario](../docs/documentacion/Manual_Usuario_ProviEmplea.pdf) |
| Controles de seguridad y riesgos abiertos | [`SECURITY.md`](../SECURITY.md) |
| Arquitectura | [Diagramas](../docs/diagramas/README.md) |
| Decisiones del proyecto y resultados de las pruebas | [Informe final](../docs/documentacion/Informe_Final_ProviEmplea.pdf) |

## Puesta en marcha

Lo habitual es levantar todo el sistema con Docker desde la raíz del repositorio (ver el README principal). La interfaz queda en <http://localhost:3000>.

Para trabajar solo en la interfaz, con la API ya corriendo en `localhost:5000`:

```bash
cd frontend
npm ci
npm run dev        # http://localhost:5173, con recarga en caliente
```

Necesita Node 22. Otros comandos:

| Comando | Qué hace |
|---|---|
| `npm run build` | Compila a `dist/` |
| `npm run preview` | Sirve el resultado de `build` |
| `npm test` | Pruebas con Vitest (`src/utils/*.test.js`, `src/components/privacy/*.test.jsx`) |
| `npx eslint .` | Análisis estático. Hoy informa 13 errores conocidos, así que termina con código 1; no impiden compilar |

Las pruebas de navegador de toda la aplicación (Playwright) están en `../e2e/`.

## Conexión con la API

La URL base sale de `VITE_API_URL` y, si no se define, de `src/constants/api.js` (`http://localhost:5000/api`). Vite la deja fija en el código al compilar, así que cambiarla exige volver a compilar. En Docker se pasa como argumento de construcción (`frontend/Dockerfile`).

`src/services/api.js` agrupa todas las llamadas:

- agrega el token JWT a cada petición;
- ante un 401 borra la sesión y vuelve a `/login`, salvo en el inicio de sesión y en el reenvío del comprobante, donde un 401 significa credenciales incorrectas;
- `mensajeError()` muestra el texto que devuelve la API (errores de validación o `detail`), en español.

La sesión vive en `src/context/AuthContext.jsx`. En `localStorage` quedan el token y un resumen de la sesión (id, rol, estado de validación y vencimiento), sin nombre ni correo. Cinco minutos antes de que venza el token aparece un aviso, y al vencer se vuelve a `/login?sesion=expirada`. No hay renovación automática del token.

El rol es el `tipoUsuario` que devuelve el inicio de sesión: `Vecino`, `Empresa` o `AdminOMIL` (`ROLES` en `src/constants/api.js`). `components/layout/PrivateRoute.jsx` protege cada ruta según el rol; la autorización real la hace la API.

## Rutas

Todas las páginas se cargan de forma diferida (`lazy`) desde `src/App.jsx`.

**Públicas:** `/` (portada), `/login`, `/registro/talento`, `/registro/empresa`, `/recuperar-password` (muestra los canales de la OMIL; no hay correo automático), `/comprobante` (un vecino rechazado sube un comprobante nuevo), `/acceso-denegado` y `/500`.

**Cualquier usuario con sesión:** `/cuenta/privacidad` (datos propios, consentimientos, exportación y anonimización) y `/cambiar-clave` (obligatoria tras un alta presencial con clave temporal).

| Vecino | Empresa | OMIL |
|---|---|---|
| `/talento/dashboard` | `/empresa/dashboard` | `/admin/dashboard` |
| `/talento/perfil` | `/empresa/perfil` | `/admin/talentos`, `/admin/talentos/:id`, `/admin/talentos/:id/perfil` |
| `/talento/completar-perfil` | `/empresa/equipo` (reclutadores) | `/admin/talentos/nuevo` (alta presencial) |
| `/talento/antecedentes` (estudios, experiencia, cursos) | `/empresa/vitrina` | `/admin/empresas`, `/admin/empresas/:id`, `/admin/empresas/nueva` |
| `/talento/cv-ciego` | `/empresa/talento/:id` (CV resumido) | `/admin/seguimiento` (intermediaciones, bitácora y mensajes) |
| `/talento/solicitudes` | `/empresa/seguimiento` (casos activos y mensajes con la OMIL) | `/admin/estadisticas` |
| `/talento/mensajes` (avisos de la plataforma) | `/empresa/historial` (todos los casos, también los cerrados) | `/admin/exportacion` (Excel sin datos personales) |
| `/talento/archivos` (comprobante de residencia) | `/empresa/solicitudes/:solicitudId/cv-ciego` | `/admin/anonimizaciones` |
| `/talento/ayuda` | | |

Rutas antiguas que solo redirigen: `/talento/historial` → `/talento/solicitudes`; `/empresa/mensajes` → `/empresa/dashboard`; `/admin/solicitudes` y `/admin/envio-talentos` → `/admin/seguimiento`; `/admin/mensajes` → `/admin/dashboard`.

## Estructura

```
src/
  App.jsx            rutas
  components/
    layout/          Navbar, Sidebar, PrivateRoute
    privacy/         avisos de consentimiento y política
    empresa/         vistas compartidas de intermediación
    ui/              componentes base y widget de accesibilidad
  pages/             auth, cuenta, talento, empresa, admin
  context/           AuthContext
  services/api.js    cliente Axios
  constants/         URL de la API, roles, contacto OMIL
  hooks/             useAuth, useFetch, usePoliticaPrivacidad
  utils/             formatos y reglas de intermediación (con pruebas)
```

## Accesibilidad

`components/ui/AccesibilidadWidget.jsx` aparece en la portada y en todas las páginas con barra superior: tamaño de texto, fuente para dislexia, enlaces destacados, lectura en voz alta (`speechSynthesis`) y cursor grande. Los formularios usan `aria-invalid`, `aria-describedby` y `role="alert"`, y en el celular las tablas se muestran como tarjetas (`constants/tablaMovil.js`).

La guía visual (colores, tipografía, componentes) está en [README-DISENO.md](README-DISENO.md).

## Producción

`Dockerfile` compila con Node 22 y sirve `dist/` con `nginxinc/nginx-unprivileged` (sin root, puerto 8080 dentro del contenedor). `nginx.conf` devuelve `index.html` para cualquier ruta de la aplicación, sirve `index.html` sin caché y agrega cabeceras de seguridad (CSP, HSTS, `nosniff`, `X-Frame-Options`). Si un navegador abrió una versión anterior, puede necesitar `Ctrl+Shift+R` una vez.
