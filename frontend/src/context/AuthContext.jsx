// =============================================
// PROVIEMPLEA - CONTEXTO DE AUTENTICACIÓN
// archivo: src/context/AuthContext.jsx
// descripción: Maneja el estado global de la
// sesión del usuario. Cualquier componente
// puede acceder al usuario actual, su rol y
// las funciones de login/logout sin necesidad
// de pasar props manualmente entre componentes.
// El token dura 60 min y no se renueva: 5 min antes se avisa
// (sesionPorVencer, la Navbar lo muestra) y al vencer se cierra la
// sesión y se vuelve a /login?sesion=expirada.
// El nombre de quien inició sesión (identidad) se pide a /auth/sesion y vive
// solo en memoria: localStorage no guarda PII (E2E-09).
// =============================================

import { createContext, useContext, useState, useEffect } from 'react';
import { authService } from '../services/api';
import { ROLES } from '../constants/api';

const AuthContext = createContext();
const AVISO_MS = 5 * 60 * 1000;

export const useAuth = () => {
    const context = useContext(AuthContext);
    if (!context) throw new Error('useAuth debe usarse dentro de AuthProvider');
    return context;
};

export const AuthProvider = ({ children }) => {
    const [usuario, setUsuario] = useState(() => {
        try {
            const guardado = localStorage.getItem('usuario');
            return guardado ? JSON.parse(guardado) : null;
        } catch { return null; }
    });

    const [cargando, setCargando] = useState(true);
    const [sesionPorVencer, setSesionPorVencer] = useState(false);
    const [identidad, setIdentidad] = useState(null);

    const idUsuario = usuario?.id_usuario;
    useEffect(() => {
        if (!idUsuario) return undefined;
        let vigente = true;
        // Si falla, la barra muestra solo el rol, como antes.
        authService.sesion()
            .then(({ data }) => { if (vigente) setIdentidad(data); })
            .catch(() => { if (vigente) setIdentidad(null); });
        return () => { vigente = false; setIdentidad(null); };
    }, [idUsuario]);

    useEffect(() => {
        const token = localStorage.getItem('token');
        const usuarioGuardado = localStorage.getItem('usuario');
        if (token && usuarioGuardado) {
            try { setUsuario(JSON.parse(usuarioGuardado)); }
            catch {
                localStorage.removeItem('token');
                localStorage.removeItem('usuario');
            }
        }
        setCargando(false);
    }, []);

    const login = async (correo, password) => {
        const response = await authService.login({ correo, password });
        const sesion = response.data;
        const usuario = {
            id_usuario: sesion.usuarioId,
            id_rol: sesion.tipoUsuario,
            tipoUsuario: sesion.tipoUsuario,
            estadoValidacion: sesion.estadoValidacion,
            expiraEnUtc: sesion.expiraEnUtc,
            debeCambiarClave: sesion.debeCambiarClave,
        };
        const token = sesion.token;
        localStorage.setItem('token', token);
        localStorage.setItem('usuario', JSON.stringify(usuario));
        setUsuario(usuario);
        return usuario;
    };

    // T-07: la persona reemplazó la clave temporal; el mismo token sirve para el resto de la plataforma.
    const claveCambiada = () => {
        const actual = { ...usuario, debeCambiarClave: false };
        localStorage.setItem('usuario', JSON.stringify(actual));
        setUsuario(actual);
    };

    const logout = () => {
        localStorage.removeItem('token');
        localStorage.removeItem('usuario');
        setUsuario(null);
    };

    // Aviso y cierre al vencer el token. Las sesiones guardadas antes de este cambio no traen
    // expiraEnUtc: para ellas sigue valiendo el 401 del interceptor de api.js.
    // ponytail: usa el reloj del navegador (si va adelantado, cierra antes) y el cierre recarga la
    // página, descartando formularios abiertos; el aviso previo lo mitiga. Si molesta, medir el
    // desfase con la cabecera Date del login o renovar el token.
    const expiraEnUtc = usuario?.expiraEnUtc;
    useEffect(() => {
        if (!expiraEnUtc) return undefined;
        // La API envía la fecha UTC sin zona: se marca como UTC para que el navegador no la lea como local.
        const restante = Date.parse(/Z|[+-]\d\d:\d\d$/.test(expiraEnUtc) ? expiraEnUtc : `${expiraEnUtc}Z`) - Date.now();
        const aviso = setTimeout(() => setSesionPorVencer(true), Math.max(0, restante - AVISO_MS));
        const cierre = setTimeout(() => {
            localStorage.removeItem('token');
            localStorage.removeItem('usuario');
            window.location.assign('/login?sesion=expirada');
        }, Math.max(0, restante));
        return () => {
            clearTimeout(aviso);
            clearTimeout(cierre);
            setSesionPorVencer(false);
        };
    }, [expiraEnUtc]);

    const esTalento = () => usuario?.id_rol === ROLES.TALENTO;
    const esEmpresa = () => usuario?.id_rol === ROLES.EMPRESA;
    const esAdmin = () => usuario?.id_rol === ROLES.ADMIN;

    const getDashboardRuta = () => {
        if (esAdmin()) return '/admin/dashboard';
        if (esEmpresa()) return '/empresa/dashboard';
        if (esTalento()) return '/talento/dashboard';
        return '/login';
    };

    return (
        <AuthContext.Provider value={{
            usuario, identidad, cargando, login, logout, claveCambiada, sesionPorVencer,
            esTalento, esEmpresa, esAdmin,
            getDashboardRuta,
            estaAutenticado: !!usuario,
        }}>
            {children}
        </AuthContext.Provider>
    );
};

export default AuthContext;