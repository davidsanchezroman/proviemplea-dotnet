import axios from 'axios';
import { API_BASE_URL } from '../constants/api';

const api = axios.create({
    baseURL: API_BASE_URL,
    headers: { 'Content-Type': 'application/json' },
    timeout: 10000,
});

api.interceptors.request.use(
    (config) => {
        const token = localStorage.getItem('token');
        if (token) {
            config.headers.Authorization = `Bearer ${token}`;
        }
        return config;
    },
    (error) => Promise.reject(error)
);

api.interceptors.response.use(
    (response) => response,
    (error) => {
        const esLogin = error.config?.url?.replace(/\/+$/, '').endsWith('/auth/login');
        if (error.response?.status === 401 && !esLogin) {
            localStorage.removeItem('token');
            localStorage.removeItem('usuario');
            window.location.href = '/login';
        }
        return Promise.reject(error);
    }
);

export const authService = {
    login: (datos) => api.post('/auth/login', {
        email: datos.correo ?? datos.email,
        password: datos.password,
    }),
    registrarTalento: (datos) => {
        const formData = new FormData();
        Object.entries(datos).forEach(([key, value]) => {
            if (value !== undefined && value !== null) formData.append(key, value);
        });
        return api.post('/vecinos/registro', formData, {
            headers: { 'Content-Type': 'multipart/form-data' },
        });
    },
    registrarEmpresa: (datos) => api.post('/empresas/registro', datos),
};

export const catalogoService = {
    getRubros: () => api.get('/rubros'),
    getComunass: () => api.get('/comunas'),
    getComunas: () => api.get('/comunas'),
    getCompetencias: () => Promise.resolve({ data: [] }),
    getIdiomas: () => Promise.resolve({ data: [] }),
    getRangosRenta: () => Promise.resolve({ data: [] }),
    getEstadosSeguimiento: () => Promise.resolve({ data: [] }),
};

export const privacidadService = {
    getDeclaraciones: () => api.get('/privacidad/consentimientos'),
    getConsentimientos: () => api.get('/consentimientos/me'),
    getHistorialConsentimientos: () => api.get('/consentimientos/me/historial'),
    actualizarConsentimientoGeneral: (acepta) =>
        api.put('/consentimientos/me/datos-personales', { acepta }),
    actualizarConsentimientoInclusion: (acepta) =>
        api.put('/consentimientos/me/inclusion-laboral', { acepta }),
    getDatosTitular: () => api.get('/usuarios/me'),
    actualizarDatosTitular: (datos) => api.put('/usuarios/me', datos),
    exportarDatosTitular: () => api.get('/usuarios/me/exportacion'),
    solicitarAnonimizacion: () => api.post('/usuarios/me/anonimizacion'),
};

export const talentoService = {
    getPerfil: () => api.get('/vecinos/me/perfil'),
    updatePerfil: (datos) => api.put('/vecinos/me/perfil', datos),
    getEstudios: () => api.get('/vecinos/me/perfil/estudios'),
    addEducacion: (datos) => api.post('/vecinos/me/perfil/estudios', datos),
    updateEducacion: (id, datos) => api.put(`/vecinos/me/perfil/estudios/${id}`, datos),
    deleteEducacion: (id) => api.delete(`/vecinos/me/perfil/estudios/${id}`),
    getExperiencias: () => api.get('/vecinos/me/perfil/experiencias'),
    addLaboral: (datos) => api.post('/vecinos/me/perfil/experiencias', datos),
    updateLaboral: (id, datos) => api.put(`/vecinos/me/perfil/experiencias/${id}`, datos),
    deleteLaboral: (id) => api.delete(`/vecinos/me/perfil/experiencias/${id}`),
    getCursos: () => api.get('/vecinos/me/perfil/cursos'),
    addCurso: (datos) => api.post('/vecinos/me/perfil/cursos', datos),
    updateCurso: (id, datos) => api.put(`/vecinos/me/perfil/cursos/${id}`, datos),
    deleteCurso: (id) => api.delete(`/vecinos/me/perfil/cursos/${id}`),
    getMisSolicitudes: ({ pagina = 1, tamanoPagina = 50 } = {}) =>
        api.get('/vecinos/me/intermediaciones', { params: { pagina, tamanoPagina } }),
    getTodasMisSolicitudes: async () => {
        const primera = await api.get('/vecinos/me/intermediaciones', {
            params: { pagina: 1, tamanoPagina: 50 },
        });
        const paginasRestantes = Array.from(
            { length: Math.max(0, (primera.data.totalPaginas || 1) - 1) },
            (_, indice) => api.get('/vecinos/me/intermediaciones', {
                params: { pagina: indice + 2, tamanoPagina: 50 },
            })
        );
        const restantes = await Promise.all(paginasRestantes);
        return {
            data: {
                ...primera.data,
                resultados: [
                    ...(primera.data.resultados || []),
                    ...restantes.flatMap(respuesta => respuesta.data.resultados || []),
                ],
            },
        };
    },
    getDetalleIntermediacion: (id) => api.get(`/vecinos/me/intermediaciones/${id}`),
    getEstadisticas: () => Promise.resolve({ data: [] }),
};

export const notificacionesTalentoService = {
    listar: ({ pagina = 1, tamanoPagina = 20 } = {}) =>
        api.get('/vecinos/me/notificaciones', { params: { pagina, tamanoPagina } }),
    listarTodas: async () => {
        const primera = await api.get('/vecinos/me/notificaciones', {
            params: { pagina: 1, tamanoPagina: 50 },
        });
        const paginasRestantes = Array.from(
            { length: Math.max(0, (primera.data.notificaciones?.totalPaginas || 1) - 1) },
            (_, indice) => api.get('/vecinos/me/notificaciones', {
                params: { pagina: indice + 2, tamanoPagina: 50 },
            })
        );
        const restantes = await Promise.all(paginasRestantes);
        return {
            data: {
                ...primera.data,
                notificaciones: {
                    ...primera.data.notificaciones,
                    resultados: [
                        ...(primera.data.notificaciones?.resultados || []),
                        ...restantes.flatMap(respuesta => respuesta.data.notificaciones?.resultados || []),
                    ],
                },
            },
        };
    },
    marcarLeida: (id) => api.patch(`/vecinos/me/notificaciones/${id}/leida`),
};

export const vitrinaService = {
    getTalentos: (filtros = {}) => {
        const parametros = new URLSearchParams();
        Object.entries(filtros).forEach(([clave, valor]) => {
            if (valor === undefined || valor === null || valor === '') return;
            if (Array.isArray(valor)) {
                valor.forEach(item => parametros.append(clave, item));
            } else {
                parametros.append(clave, String(valor));
            }
        });
        return api.get('/talentos', { params: parametros });
    },
    getTalento: async (codigoTalento) => {
        const res = await api.get('/talentos', {
            params: { pagina: 1, tamanoPagina: 50 },
        });
        const talento = (res.data.resultados || [])
            .find(item => item.codigoTalento === codigoTalento);
        if (!talento) {
            throw new Error('Talento no encontrado en la vitrina.');
        }
        return { data: talento };
    },
};

export const archivoService = {
    getMisArchivos: () => Promise.resolve({ data: [] }),
    subirArchivo: (formData) => api.post('/comprobantes', formData, {
        headers: { 'Content-Type': 'multipart/form-data' },
    }),
    eliminarArchivo: (id) => Promise.resolve({ data: null }),
};

export const perfeccionamientoService = {
    getMisCursos: () => talentoService.getCursos(),
    addCurso: (datos) => talentoService.addCurso(datos),
    updateCurso: (id, datos) => talentoService.updateCurso(id, datos),
    deleteCurso: (id) => talentoService.deleteCurso(id),
};

export const empresaService = {
    getPerfil: () => api.get('/empresas/me'),
    updatePerfil: (datos) => api.put('/empresas/me', datos),
    getUsuarios: () => api.get('/empresas/me/usuarios'),
    addUsuario: (datos) => api.post('/empresas/me/usuarios', datos),
    deleteUsuario: (id) => api.delete(`/empresas/me/usuarios/${id}`),
    crearIntermediacion: (solicitudes) =>
        api.post('/empresa/intermediaciones', { solicitudes }),
    getIntermediaciones: ({ pagina = 1, tamanoPagina = 50 } = {}) =>
        api.get('/empresa/intermediaciones', { params: { pagina, tamanoPagina } }),
    getTodasIntermediaciones: async () => {
        const primera = await api.get('/empresa/intermediaciones', {
            params: { pagina: 1, tamanoPagina: 50 },
        });
        const paginasRestantes = Array.from(
            { length: Math.max(0, (primera.data.totalPaginas || 1) - 1) },
            (_, indice) => api.get('/empresa/intermediaciones', {
                params: { pagina: indice + 2, tamanoPagina: 50 },
            })
        );
        const restantes = await Promise.all(paginasRestantes);
        return {
            data: {
                ...primera.data,
                resultados: [
                    ...(primera.data.resultados || []),
                    ...restantes.flatMap(respuesta => respuesta.data.resultados || []),
                ],
            },
        };
    },
};

export const intermediacionOmilService = {
    listar: (filtros = {}) => api.get('/omil/intermediaciones', { params: filtros }),
    detalle: (id) => api.get(`/omil/intermediaciones/${id}`),
    cambiarEstado: (id, datos) => api.patch(`/omil/intermediaciones/${id}/estado`, datos),
    agregarBitacora: (id, datos) => api.post(`/omil/intermediaciones/${id}/bitacora`, datos),
};

export const solicitudService = {
    crear: () => Promise.reject(new Error('Las postulaciones todavía no están disponibles en la API.')),
    getDetalle: (id) => Promise.resolve({ data: null }),
    updateEstado: (id, datos) => Promise.resolve({ data: null }),
    updateNotas: (id, datos) => Promise.resolve({ data: null }),
};

export const adminService = {
    getUsuarios: ({ estado = 'Pendiente', pagina = 1, tamanoPagina = 20 } = {}) =>
        api.get('/admin/vecinos', { params: { estado, pagina, tamanoPagina } }),
    validarUsuario: (id, datos) => api.patch(`/admin/vecinos/${id}/estado`, {
        estado: datos.estado ?? datos.estado_validacion,
        motivo: datos.motivo,
    }),
    getTalentos: (filtros = {}) => api.get('/admin/vecinos', { params: filtros }),
    marcarContratado: (id, datos) => api.patch(`/admin/vecinos/${id}/estado`, datos),
    getEmpresas: ({ estado = 'Pendiente', pagina = 1, tamanoPagina = 20 } = {}) =>
        api.get('/admin/empresas', { params: { estado, pagina, tamanoPagina } }),
    getEmpresa: (id) => api.get(`/admin/empresas/${id}`),
    getVecino: (id) => api.get(`/admin/vecinos/${id}`),
    getComprobante: (id) => api.get(`/admin/comprobantes/${id}/archivo`, { responseType: 'blob' }),
    validarEmpresa: (id, datos) => api.patch(`/admin/empresas/${id}/estado`, datos),
    getSolicitudesAnonimizacion: () => api.get('/admin/anonimizaciones'),
    resolverAnonimizacion: (id, datos) => api.patch(`/admin/anonimizaciones/${id}`, datos),
    getEstadisticas: async () => {
        const [talentosAprobados, talentosPendientes, empresasAprobadas, empresasPendientes] =
            await Promise.all([
                api.get('/admin/vecinos', { params: { estado: 'Aprobada', pagina: 1, tamanoPagina: 1 } }),
                api.get('/admin/vecinos', { params: { estado: 'Pendiente', pagina: 1, tamanoPagina: 1 } }),
                api.get('/admin/empresas', { params: { estado: 'Aprobada', pagina: 1, tamanoPagina: 1 } }),
                api.get('/admin/empresas', { params: { estado: 'Pendiente', pagina: 1, tamanoPagina: 1 } }),
            ]);
        return {
            data: {
                total_talentos: talentosAprobados.data.totalResultados,
                total_empresas: empresasAprobadas.data.totalResultados,
                solicitudes_activas: 0,
                pendientes_validacion: talentosPendientes.data.totalResultados + empresasPendientes.data.totalResultados,
                contratados: 0,
                procesos_activos: 0,
            },
        };
    },
};

export default api;
