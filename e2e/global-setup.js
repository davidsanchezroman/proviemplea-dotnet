// Antes de las pruebas: verifica el stack y guarda una sesión por rol
// (un solo login por rol, para no chocar con el límite de 10 logins/min).
import fs from 'node:fs';
import {
  API, FRONT, DIR_SESIONES, DEMO_PASSWORD, EMPRESA_APROBADA, VECINO_APROBADO,
  credencialesAdmin, estadoAlmacenado, loginApi, sesion,
} from './soporte.js';

export default async function globalSetup() {
  const salud = await fetch(`${API}/health`).then((r) => r.json()).catch(() => null);
  if (salud?.status !== 'Healthy') {
    throw new Error(`La API no está disponible en ${API} (docker compose up -d)`);
  }
  const front = await fetch(FRONT).catch(() => null);
  if (!front?.ok) throw new Error(`El frontend no responde en ${FRONT}`);

  fs.mkdirSync(DIR_SESIONES, { recursive: true });
  const admin = credencialesAdmin();
  const usuarios = {
    empresa: [EMPRESA_APROBADA, DEMO_PASSWORD],
    vecino: [VECINO_APROBADO, DEMO_PASSWORD],
    admin: [admin.email, admin.password],
  };
  for (const [rol, [email, password]] of Object.entries(usuarios)) {
    const datos = await loginApi(email, password);
    fs.writeFileSync(sesion(rol), JSON.stringify(estadoAlmacenado(datos)));
  }
}
