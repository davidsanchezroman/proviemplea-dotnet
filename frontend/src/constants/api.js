// =============================================
// PROVIEMPLEA - CONSTANTES GLOBALES
// archivo: src/constants/api.js
// descripción: Define la URL base del backend,
// roles del sistema, estados de solicitud y
// catálogos estáticos usados en formularios.
// Centralizar aquí evita magic strings dispersos
// en el código y facilita el mantenimiento.
// =============================================

// URL base del backend de Greudy
export const API_BASE_URL = import.meta.env.VITE_API_URL || 'http://localhost:5000/api';

// ── Roles del sistema ──
// Deben coincidir con los id_rol de la tabla usuarios
export const ROLES = {
    ADMIN: 'AdminOMIL',
    TALENTO: 'Vecino',
    EMPRESA: 'Empresa',
};

// ── Estados de solicitud de contacto ──
// Representan el ciclo de vida de una solicitud empresa → talento
export const ESTADOS_SOLICITUD = {
    1: { label: 'Solicitado', color: 'bg-blue-100 text-blue-800' },
    2: { label: 'Contactado', color: 'bg-yellow-100 text-yellow-800' },
    3: { label: 'Entrevista', color: 'bg-purple-100 text-purple-800' },
    4: { label: 'Seleccionado', color: 'bg-green-100 text-green-800' },
    5: { label: 'No seleccionado', color: 'bg-red-100 text-red-800' },
    6: { label: 'Cerrado', color: 'bg-slate-100 text-slate-600' },
};

export const ESTADOS_INTERMEDIACION = {
    NuevaSolicitud: { label: 'Nueva solicitud', color: 'bg-blue-100 text-blue-800' },
    EnGestion: { label: 'En gestión OMIL', color: 'bg-amber-100 text-amber-800' },
    DerivadoEmpresa: { label: 'Derivada a empresa', color: 'bg-purple-100 text-purple-800' },
    Colocado: { label: 'Colocada', color: 'bg-green-100 text-green-800' },
    CerradoSinColocacion: { label: 'Cerrada sin colocación', color: 'bg-slate-100 text-slate-700' },
};

// Cierre registrado por la empresa; se muestra a la OMIL en vez de "Cerrada sin colocación" (T-08).
export const DESCARTE_EMPRESA = { label: 'No seleccionado por la empresa', color: 'bg-red-100 text-red-800' };

// Avance que registra la empresa en un caso derivado (T-04). "No seleccionado" cierra el caso.
export const ETAPAS_EMPRESA = {
    Contactado: 'Contactado',
    Entrevista: 'En entrevista',
    Seleccionado: 'Seleccionado (espera confirmación OMIL)',
};

// Modalidades de contratación del perfil de empresa (las valida la API).
export const MODALIDADES_CONTRATACION = ['Contrato directo', 'EST', 'Outsourcing'];
export const TIPOS_EMPRESA = ['Micro', 'Pequeña', 'Mediana', 'Grande', 'Sin fines de lucro', 'Pública'];

// ── Jornadas laborales ──
export const JORNADAS = [
    { value: 'completa', label: 'Jornada completa' },
    { value: 'parcial', label: 'Media jornada' },
    { value: 'por_horas', label: 'Por turnos' },
    { value: 'cualquiera', label: 'Sin preferencia' },
];

// ── Modalidades de trabajo ──
export const MODALIDADES = [
    { value: 'presencial', label: 'Presencial' },
    { value: 'remoto', label: 'Teletrabajo' },
    { value: 'hibrido', label: 'Híbrido' },
    { value: 'cualquiera', label: 'Sin preferencia' },
];

// ── Niveles educacionales ──
export const NIVELES_EDUCACION = [
    'Educación Básica',
    'Educación Media',
    'Técnico Superior',
    'Universitaria Incompleta',
    'Universitaria Completa',
    'Postgrado',
    'Magíster',
    'Doctorado',
];

// ── Niveles de idioma ──
export const NIVELES_IDIOMA = [
    'Básico',
    'Intermedio',
    'Avanzado',
    'Nativo',
];

// ── Tipos de documento ──
export const TIPOS_DOCUMENTO = [
    { value: 'comprobante_residencia', label: 'Certificado de residencia' },
    { value: 'cv', label: 'Currículum Vitae' },
    { value: 'certificado_estudios', label: 'Certificado de estudios' },
    { value: 'otros', label: 'Otro documento' },
];

