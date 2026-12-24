// Utilidades compartidas por las pruebas E2E.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const aqui = path.dirname(fileURLToPath(import.meta.url));

export const API = process.env.API_URL || 'http://localhost:5000/api';
export const FRONT = process.env.FRONT_URL || 'http://localhost:3000';
export const DIR_SESIONES = path.join(aqui, '.sesiones');

// Usuarios de demo/cargar-demo.sh (contraseña común Demo2026!).
export const DEMO_PASSWORD = 'Demo2026!';
export const EMPRESA_APROBADA = 'rrhh@andesdemo.cl';
export const VECINO_APROBADO = 'camila.fuentes@demo.cl';

// Credenciales del admin OMIL: se leen del .env de la raíz (no se versionan).
export function credencialesAdmin() {
  const env = {};
  const archivo = path.join(aqui, '..', '.env');
  if (fs.existsSync(archivo)) {
    for (const linea of fs.readFileSync(archivo, 'utf8').split(/\r?\n/)) {
      const m = linea.match(/^\s*([A-Z_]+)\s*=\s*(.*)\s*$/);
      if (m) env[m[1]] = m[2].replace(/^["']|["']$/g, '');
    }
  }
  const email = process.env.ADMIN_EMAIL || env.ADMIN_EMAIL;
  const password = process.env.ADMIN_PASSWORD || env.ADMIN_PASSWORD;
  if (!email || !password) throw new Error('Faltan ADMIN_EMAIL/ADMIN_PASSWORD en .env');
  return { email, password };
}

export const sesion = (rol) => path.join(DIR_SESIONES, `${rol}.json`);

// Token guardado por global-setup para un rol: evita logins extra (límite de 10 por minuto).
export const tokenDe = (rol) => JSON.parse(fs.readFileSync(sesion(rol), 'utf8'))
  .origins[0].localStorage.find((x) => x.name === 'token').value;

// Login contra la API. Reintenta una vez si choca con el límite (429).
export async function loginApi(email, password) {
  for (let intento = 0; intento < 2; intento++) {
    const r = await fetch(`${API}/auth/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email, password }),
    });
    if (r.status === 429 && intento === 0) {
      await new Promise((ok) => setTimeout(ok, 61_000));
      continue;
    }
    if (!r.ok) throw new Error(`Login de ${email} falló: HTTP ${r.status}`);
    return r.json();
  }
}

// Mismo formato que guarda AuthContext.jsx en localStorage.
export function estadoAlmacenado(sesionApi) {
  const usuario = {
    id_usuario: sesionApi.usuarioId,
    id_rol: sesionApi.tipoUsuario,
    tipoUsuario: sesionApi.tipoUsuario,
    estadoValidacion: sesionApi.estadoValidacion,
    expiraEnUtc: sesionApi.expiraEnUtc,
  };
  return {
    cookies: [],
    origins: [{
      origin: FRONT,
      localStorage: [
        { name: 'token', value: sesionApi.token },
        { name: 'usuario', value: JSON.stringify(usuario) },
      ],
    }],
  };
}

// RUN chileno válido (módulo 11) a partir de un cuerpo numérico.
export function runValido(cuerpo) {
  let suma = 0;
  let factor = 2;
  for (const d of String(cuerpo).split('').reverse()) {
    suma += Number(d) * factor;
    factor = factor === 7 ? 2 : factor + 1;
  }
  const resto = 11 - (suma % 11);
  const dv = resto === 11 ? '0' : resto === 10 ? 'K' : String(resto);
  return `${cuerpo}-${dv}`;
}

// PDF mínimo válido (cabecera %PDF) para el comprobante de residencia.
export const PDF_MINIMO = Buffer.from(
  '%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n2 0 obj<</Type/Pages/Kids[]/Count 0>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF\n',
);

// Patrones de PII (equivalentes a backend/Validation/DetectorPii.cs).
export const PATRONES_PII = {
  correo: /[\w.+-]+@[\w-]+\.[\w.]+/,
  telefono: /\+?56\s?9\s?\d{4}\s?\d{4}/,
  run: /\b\d{1,2}\.?\d{3}\.?\d{3}-[\dkK]\b/,
};

// Registra un vecino de prueba (@e2e.invalid) por la API, con el consentimiento que exige V13.
export async function registrarVecinoE2E(prefijo = '3') {
  const comunas = await fetch(`${API}/comunas`).then((r) => r.json());
  const providencia = comunas.find((c) => /providencia/i.test(c.nombre));
  const sufijo = Date.now().toString().slice(-7);
  const email = `vecino.${sufijo}@e2e.invalid`;
  const password = 'ClaveE2E2026!';
  const form = new FormData();
  form.append('Run', runValido(`${prefijo}${sufijo}`));
  form.append('NombreCompleto', 'Vecino Prueba E2E');
  form.append('Email', email);
  form.append('Password', password);
  form.append('ComunaId', String(providencia.id));
  form.append('AceptaTratamientoDatos', 'true');
  form.append('Comprobante', new Blob([PDF_MINIMO], { type: 'application/pdf' }), 'comprobante.pdf');
  const r = await fetch(`${API}/vecinos/registro`, { method: 'POST', body: form });
  if (r.status !== 201) throw new Error(`Registro de vecino E2E falló: HTTP ${r.status} ${await r.text()}`);
  return { ...(await r.json()), email, password, sufijo };
}

// Llamada autenticada a la API que devuelve { status, body }.
export async function api(token, metodo, ruta, cuerpo) {
  const r = await fetch(`${API}${ruta}`, {
    method: metodo,
    headers: { Authorization: `Bearer ${token}`, ...(cuerpo ? { 'Content-Type': 'application/json' } : {}) },
    body: cuerpo ? JSON.stringify(cuerpo) : undefined,
  });
  const texto = await r.text();
  let body = null;
  try { body = texto ? JSON.parse(texto) : null; } catch { body = texto; }
  return { status: r.status, body };
}
