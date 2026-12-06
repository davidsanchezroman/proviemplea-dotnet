import { createContext, useCallback, useContext, useEffect, useRef, useState } from 'react';
import { ROLES } from '../constants/api';
import { useAuth } from './AuthContext';
import { notificacionesTalentoService } from '../services/api';

const NotificacionesContext = createContext(null);

// El contexto expone su hook de consumo junto al Provider.
// eslint-disable-next-line react-refresh/only-export-components
export const useNotificaciones = () => {
    const context = useContext(NotificacionesContext);
    if (!context) throw new Error('useNotificaciones debe usarse dentro de NotificacionesProvider');
    return context;
};

export const NotificacionesProvider = ({ children }) => {
    const { usuario } = useAuth();
    const esTalento = usuario?.id_rol === ROLES.TALENTO;
    const usuarioId = usuario?.id_usuario ?? null;
    const [datos, setDatos] = useState({ usuarioId: null, notificaciones: [], noLeidas: 0 });
    const [errorDatos, setErrorDatos] = useState({ usuarioId: null, mensaje: '' });
    const solicitudActual = useRef(0);
    const usuarioActual = useRef(usuarioId);

    const refrescar = useCallback(async () => {
        const solicitud = ++solicitudActual.current;
        if (!esTalento) return;

        try {
            const respuesta = await notificacionesTalentoService.listar({ pagina: 1, tamanoPagina: 5 });
            if (solicitud !== solicitudActual.current || usuarioId !== usuarioActual.current) return;
            setDatos({
                usuarioId,
                notificaciones: respuesta.data.notificaciones?.resultados || [],
                noLeidas: respuesta.data.totalNoLeidas || 0,
            });
            setErrorDatos({ usuarioId, mensaje: '' });
        } catch (err) {
            if (solicitud === solicitudActual.current && usuarioId === usuarioActual.current) {
                setErrorDatos({
                    usuarioId,
                    mensaje: err.response?.data?.detail || 'No se pudieron cargar las notificaciones.',
                });
            }
        }
    }, [esTalento, usuarioId]);

    useEffect(() => {
        usuarioActual.current = usuarioId;
        if (!esTalento) return undefined;

        const solicitud = ++solicitudActual.current;
        notificacionesTalentoService.listar({ pagina: 1, tamanoPagina: 5 })
            .then(respuesta => {
                if (solicitud !== solicitudActual.current || usuarioId !== usuarioActual.current) return;
                setDatos({
                    usuarioId,
                    notificaciones: respuesta.data.notificaciones?.resultados || [],
                    noLeidas: respuesta.data.totalNoLeidas || 0,
                });
                setErrorDatos({ usuarioId, mensaje: '' });
            })
            .catch(err => {
                if (solicitud === solicitudActual.current && usuarioId === usuarioActual.current) {
                    setErrorDatos({
                        usuarioId,
                        mensaje: err.response?.data?.detail || 'No se pudieron cargar las notificaciones.',
                    });
                }
            });

        return () => {
            if (solicitud === solicitudActual.current) solicitudActual.current += 1;
        };
    }, [esTalento, usuarioId]);

    const marcarLeida = useCallback(async (id) => {
        await notificacionesTalentoService.marcarLeida(id);
        await refrescar();
    }, [refrescar]);
    const datosActuales = esTalento && datos.usuarioId === usuarioId ? datos : null;
    const errorActual = esTalento && errorDatos.usuarioId === usuarioId ? errorDatos.mensaje : '';
    const cargando = esTalento && !datosActuales && !errorActual;

    return (
        <NotificacionesContext.Provider value={{
            notificaciones: datosActuales?.notificaciones || [],
            noLeidas: datosActuales?.noLeidas || 0,
            error: errorActual,
            cargando,
            refrescar,
            marcarLeida,
        }}>
            {children}
        </NotificacionesContext.Provider>
    );
};
