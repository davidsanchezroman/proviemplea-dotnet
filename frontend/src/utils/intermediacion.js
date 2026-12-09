export const ESTADOS_SUGERIDOS = {
    NuevaSolicitud: ['EnGestion', 'CerradoSinColocacion'],
    EnGestion: ['DerivadoEmpresa', 'CerradoSinColocacion'],
    DerivadoEmpresa: ['Colocado', 'CerradoSinColocacion'],
    Colocado: [],
    CerradoSinColocacion: [],
};

export const esEstadoFinalIntermediacion = (estado) =>
    estado === 'Colocado' || estado === 'CerradoSinColocacion';

export const mapearErrorApi = (error, alternativa) => {
    const data = error.response?.data;
    const errores = data?.errors && Object.values(data.errors).flat();
    return data?.detail || errores?.[0] || data?.title || alternativa;
};

// Indicadores del panel del vecino a partir de sus solicitudes (GET /api/vecinos/me/intermediaciones).
// No hay un dato fiable de "veces visto": la vitrina audita cada listado (BL-47).
// ponytail: distingue empresas por razón social (el DTO del vecino no trae su id).
export const resumenSolicitudesVecino = (solicitudes = []) => ({
    empresasInteresadas: new Set(solicitudes.map((s) => s.razonSocialEmpresa)).size,
    procesosActivos: solicitudes.filter((s) => s.procesoActivo).length,
    derivadas: solicitudes.filter((s) => s.estado === 'DerivadoEmpresa').length,
    total: solicitudes.length,
});
