import axios from 'axios';
import { API_BASE_URL } from '../constants/api';

const api = axios.create({
    baseURL: API_BASE_URL,
    headers: { 'Content-Type': 'application/json' },
    timeout: 90000, // en Azure la API y la base se suspenden sin uso: la primera respuesta puede tardar ~1 min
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
        // Un 401 del login o del reenvío de comprobante (que se identifican con correo y
        // contraseña) es "credenciales incorrectas", no una sesión expirada: se deja pasar
        // para que la página muestre el error en vez de recargar /login.
        const ruta = error.config?.url?.replace(/\/+$/, '') ?? '';
        const conCredenciales = ruta.endsWith('/auth/login') || ruta.endsWith('/vecinos/comprobante');
        if (error.response?.status === 401 && !conCredenciales) {
            localStorage.removeItem('token');
            localStorage.removeItem('usuario');
            window.location.href = '/login';
        }
        return Promise.reject(error);
    }
);

// Texto de un error de la API para mostrar: validaciones (`errors`), luego `detail`, luego el
// texto por defecto. Nunca `title`: en los 400 de validación es genérico y en inglés (BL-133).
export const mensajeError = (err, porDefecto) => {
    const data = err?.response?.data;
    const errores = Object.values(data?.errors ?? {}).flat();
    return errores.length ? errores.join(' ') : data?.detail || porDefecto;
};

export const authService = {
    login: (datos) => api.post('/auth/login', {
        email: datos.correo ?? datos.email,
        password: datos.password,
    }),
    // Nombre y rol para la barra superior; no se guarda en localStorage.
    sesion: () => api.get('/auth/sesion'),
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
    // Vecino rechazado: comprobante nuevo con correo y contraseña (no tiene sesión).
    subirComprobante: (datos) => {
        const formData = new FormData();
        Object.entries(datos).forEach(([key, value]) => formData.append(key, value));
        return api.post('/vecinos/comprobante', formData, {
            headers: { 'Content-Type': 'multipart/form-data' },
        });
    },
};

export const catalogoService = {
    getRubros: () => api.get('/rubros'),
    getComunass: () => api.get('/comunas'),
    getComunas: () => api.get('/comunas'),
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
    actualizarConsentimientoContacto: (acepta) =>
        api.put('/consentimientos/me/contacto-empresas', { acepta }),
    getDatosTitular: () => api.get('/usuarios/me'),
    actualizarDatosTitular: (datos) => api.put('/usuarios/me', datos),
    exportarDatosTitular: () => api.get('/usuarios/me/exportacion'),
    solicitarAnonimizacion: () => api.post('/usuarios/me/anonimizacion'),
    cambiarContrasena: (datos) => api.put('/usuarios/me/contrasena', datos),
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
    // Solo admite volver a publicar (true): la contratación la registra la OMIL.
    cambiarDisponibilidad: (disponible) => api.patch('/vecinos/me/perfil/disponibilidad', { disponible }),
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
    // indexes: null → competencias=a&competencias=b, el formato que entiende ASP.NET Core.
    getTalentos: (filtros) => api.get('/talentos', { params: filtros, paramsSerializer: { indexes: null } }),
    getTalento: (codigoTalento) => api.get(`/talentos/${encodeURIComponent(codigoTalento)}`),
    // Catálogo completo de competencias publicadas (no depende de la página de resultados).
    getCompetencias: () => api.get('/talentos/competencias'),
};

export const archivoService = {
    getMisArchivos: () => Promise.resolve({ data: [] }),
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
    getLogo: () => api.get('/empresas/me/logo', { responseType: 'blob' }),
    subirLogo: (archivo) => {
        const formData = new FormData();
        formData.append('logo', archivo);
        return api.put('/empresas/me/logo', formData, {
            headers: { 'Content-Type': 'multipart/form-data' },
        });
    },
    getUsuarios: () => api.get('/empresas/me/usuarios'),
    addUsuario: (datos) => api.post('/empresas/me/usuarios', datos),
    deleteUsuario: (id) => api.delete(`/empresas/me/usuarios/${id}`),
    cambiarRolUsuario: (id, rol) => api.patch(`/empresas/me/usuarios/${id}/rol`, { rol }),
    getCvCiego: (solicitudId) => api.get(`/empresas/me/solicitudes-talento/${solicitudId}/cv-ciego`),
    crearIntermediacion: (solicitudes) =>
        api.post('/empresa/intermediaciones', { solicitudes }),
    getIntermediaciones: ({ pagina = 1, tamanoPagina = 50 } = {}) =>
        api.get('/empresa/intermediaciones', { params: { pagina, tamanoPagina } }),
    cambiarEtapaIntermediacion: (id, etapa, motivoCierre) =>
        api.patch(`/empresa/intermediaciones/${id}/etapa`, { etapa, motivoCierre }),
    // Cada llamada queda registrada en la API: pedirlo solo cuando la persona pulsa "Ver contacto".
    getContactoIntermediacion: (id) => api.get(`/empresa/intermediaciones/${id}/contacto`),
    getNotasIntermediacion: (id) => api.get(`/empresa/intermediaciones/${id}/notas`),
    agregarNotaIntermediacion: (id, texto) => api.post(`/empresa/intermediaciones/${id}/notas`, { texto }),
    getMensajesIntermediacion: (id) => api.get(`/empresa/intermediaciones/${id}/mensajes`),
    enviarMensajeIntermediacion: (id, contenido) => api.post(`/empresa/intermediaciones/${id}/mensajes`, { contenido }),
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
    empresas: () => api.get('/omil/intermediaciones/empresas'),
    mensajes: (id) => api.get(`/omil/intermediaciones/${id}/mensajes`),
    enviarMensaje: (id, contenido) => api.post(`/omil/intermediaciones/${id}/mensajes`, { contenido }),
    detalle: (id) => api.get(`/omil/intermediaciones/${id}`),
    cambiarEstado: (id, datos) => api.patch(`/omil/intermediaciones/${id}/estado`, datos),
    compartirContacto: (id) => api.post(`/omil/intermediaciones/${id}/contacto`),
    agregarBitacora: (id, datos) => api.post(`/omil/intermediaciones/${id}/bitacora`, datos),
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
    // T-07: alta presencial. La respuesta trae la clave temporal, que no se vuelve a entregar.
    crearVecino: (datos) => {
        const formData = new FormData();
        Object.entries(datos).forEach(([key, value]) => {
            if (value !== undefined && value !== null && value !== '') formData.append(key, value);
        });
        return api.post('/admin/vecinos', formData, { headers: { 'Content-Type': 'multipart/form-data' } });
    },
    crearEmpresa: (datos) => api.post('/admin/empresas', datos),
    crearUsuarioEmpresa: (id, datos) => api.post(`/admin/empresas/${id}/usuarios`, datos),
    entregarAccesoEmpresa: (id, usuarioId) => api.post(`/admin/empresas/${id}/usuarios/${usuarioId}/acceso`),
    entregarAcceso: (id) => api.post(`/admin/vecinos/${id}/acceso`),
    registrarContactoEmpresas: (id, acepta, respaldo) =>
        api.put(`/admin/vecinos/${id}/contacto-empresas`, { acepta, respaldo }),
    // T-06: la OMIL corrige datos a pedido del titular (lista blanca en la API; RUN y correo exigen motivo).
    rectificarVecino: (id, datos) => api.put(`/admin/vecinos/${id}`, datos),
    // T-06: CV del vecino editado en atención presencial; mismos métodos que talentoService.
    perfilDeVecino: (vecinoId) => {
        const ruta = `/admin/vecinos/${vecinoId}/perfil`;
        return {
            getPerfil: () => api.get(ruta),
            updatePerfil: (datos) => api.put(ruta, datos),
            cambiarDisponibilidad: (disponible) => api.patch(`${ruta}/disponibilidad`, { disponible }),
            getEstudios: () => api.get(`${ruta}/estudios`),
            addEducacion: (datos) => api.post(`${ruta}/estudios`, datos),
            updateEducacion: (id, datos) => api.put(`${ruta}/estudios/${id}`, datos),
            deleteEducacion: (id) => api.delete(`${ruta}/estudios/${id}`),
            getExperiencias: () => api.get(`${ruta}/experiencias`),
            addLaboral: (datos) => api.post(`${ruta}/experiencias`, datos),
            updateLaboral: (id, datos) => api.put(`${ruta}/experiencias/${id}`, datos),
            deleteLaboral: (id) => api.delete(`${ruta}/experiencias/${id}`),
            getCursos: () => api.get(`${ruta}/cursos`),
            addCurso: (datos) => api.post(`${ruta}/cursos`, datos),
            updateCurso: (id, datos) => api.put(`${ruta}/cursos/${id}`, datos),
            deleteCurso: (id) => api.delete(`${ruta}/cursos/${id}`),
        };
    },
    rectificarEmpresa: (id, datos) => api.put(`/admin/empresas/${id}`, datos),
    getSolicitudesAnonimizacion: () => api.get('/admin/anonimizaciones'),
    resolverAnonimizacion: (id, datos) => api.patch(`/admin/anonimizaciones/${id}`, datos),
    // Reporte Excel de gestión (T-10): blob; la API audita cada descarga.
    descargarReporteExcel: ({ desde, hasta } = {}) => api.get('/admin/reportes/excel', {
        params: { desde: desde || undefined, hasta: hasta || undefined },
        responseType: 'blob',
    }),
    // Métricas reales de GET /admin/estadisticas (RF_08) más las cuentas por validar,
    // que esa ruta no incluye.
    getEstadisticas: async ({ desde, hasta } = {}) => {
        const [estadisticas, vecinosPendientes, empresasPendientes] = await Promise.all([
            api.get('/admin/estadisticas', { params: { desde: desde || undefined, hasta: hasta || undefined } }),
            api.get('/admin/vecinos', { params: { estado: 'Pendiente', pagina: 1, tamanoPagina: 1 } }),
            api.get('/admin/empresas', { params: { estado: 'Pendiente', pagina: 1, tamanoPagina: 1 } }),
        ]);
        return {
            data: {
                ...estadisticas.data,
                pendientesValidacion: vecinosPendientes.data.totalResultados + empresasPendientes.data.totalResultados,
            },
        };
    },
};

export default api;
