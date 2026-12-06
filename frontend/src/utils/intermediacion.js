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
    return data?.detail || data?.title || errores?.[0] || alternativa;
};
