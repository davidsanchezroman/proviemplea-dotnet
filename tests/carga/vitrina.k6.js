// PB_19 / RNF_02: 50 empresas simultáneas buscando en la vitrina; el 95 % de las respuestas
// debe tardar menos de 1,2 s. Lo ejecuta run-carga.sh (k6 en Docker, dentro de la red del stack).
import http from 'k6/http';
import { check, sleep } from 'k6';

const API = __ENV.API;
const FILTROS = [
  '',
  'carrera=analista',
  'carrera=tecnico&nivelEducacional=T%C3%A9cnica',
  'nivelEducacional=Universitaria&anosExperienciaMinimo=3',
  'competencias=Excel',
  'idiomas=Ingl%C3%A9s',
  'anosExperienciaMinimo=5&pagina=3',
  'carrera=desarrollador&competencias=React',
];

export const options = {
  scenarios: {
    empresas: { executor: 'constant-vus', vus: 50, duration: __ENV.DURACION || '2m' },
  },
  thresholds: {
    http_req_duration: ['p(95)<1200'],
    http_req_failed: ['rate<0.01'],
  },
  summaryTrendStats: ['avg', 'med', 'p(90)', 'p(95)', 'p(99)', 'max'],
};

// Un solo inicio de sesión: el login permite 10 intentos por minuto por IP.
export function setup() {
  const r = http.post(`${API}/api/auth/login`,
    JSON.stringify({ email: __ENV.EMAIL, password: __ENV.CLAVE }),
    { headers: { 'Content-Type': 'application/json' } });
  if (r.status !== 200) throw new Error(`login ${r.status}: ${r.body}`);
  return { token: r.json('token') };
}

export default function ({ token }) {
  const headers = { Authorization: `Bearer ${token}` };
  const filtro = FILTROS[Math.floor(Math.random() * FILTROS.length)];
  const busqueda = http.get(`${API}/api/talentos?${filtro}`, { headers, tags: { ruta: 'vitrina' } });
  check(busqueda, { 'vitrina 200': (r) => r.status === 200 });

  // Una de cada cuatro búsquedas abre el detalle del primer resultado.
  const primero = busqueda.status === 200 ? busqueda.json('resultados.0.codigoTalento') : null;
  if (primero && Math.random() < 0.25) {
    const detalle = http.get(`${API}/api/talentos/${primero}`, { headers, tags: { ruta: 'detalle' } });
    check(detalle, { 'detalle 200': (r) => r.status === 200 });
  }
  sleep(1);
}
