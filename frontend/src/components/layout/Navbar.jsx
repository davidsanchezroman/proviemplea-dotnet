// =============================================
// PROVIEMPLEA - NAVBAR INTERNO
// archivo: src/components/layout/Navbar.jsx
// descripción: Barra superior limpia para el
// portal interno. Notificaciones y mensajes
// dinámicos según el rol del usuario.
// =============================================

import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useAuth } from '../../context/AuthContext';
import { useNotificaciones } from '../../context/NotificacionesContext';
import { formatearFechaRelativa } from '../../utils/formatters';
import { Bell, MessageSquare, LogOut, ChevronDown, KeyRound, Shield, Settings, Building2, Clock, Menu, X } from 'lucide-react';
import { PanelNavegacion } from './Sidebar';
import AccesibilidadWidget from '../ui/AccesibilidadWidget';

const coloresTipo = {
    warning: { bg: 'bg-yellow-100', text: 'text-yellow-600', dot: 'bg-yellow-400' },
    info: { bg: 'bg-blue-100', text: 'text-blue-600', dot: 'bg-blue-400' },
    success: { bg: 'bg-green-100', text: 'text-green-600', dot: 'bg-green-400' },
    primary: { bg: 'bg-sky-100', text: 'text-sky-600', dot: 'bg-sky-400' },
    error: { bg: 'bg-red-100', text: 'text-red-600', dot: 'bg-red-400' },
};

const Navbar = () => {
    const [notifAbierto, setNotifAbierto] = useState(false);
    const [submenuAbierto, setSubmenuAbierto] = useState(false);
    const [errorOperacion, setErrorOperacion] = useState('');
    // Menú lateral en móvil (< 1024 px): el Sidebar solo se ve en escritorio.
    const [menuAbierto, setMenuAbierto] = useState(false);
    const botonMenuRef = useRef(null);
    const panelMenuRef = useRef(null);
    const { logout, identidad, esTalento, esEmpresa, esAdmin, sesionPorVencer } = useAuth();
    const {
        notificaciones: avisosTalento,
        noLeidas: noLeidasTalento,
        marcarLeida: marcarAvisoLeido,
        error: errorCargaAvisos,
    } = useNotificaciones();
    const navigate = useNavigate();

    // Empresa y OMIL aún no tienen avisos en la API (BL-04): se muestra la bandeja vacía
    // en vez de datos de ejemplo.
    const [notificacionesLocales, setNotificacionesLocales] = useState([]);

    const notificaciones = esTalento()
        ? avisosTalento.map(aviso => ({
            id: aviso.id,
            leida: aviso.leida,
            tipo: aviso.tipo === 'NuevaSolicitud' ? 'success'
                : aviso.tipo === 'ActualizacionOMIL' ? 'info' : 'primary',
            titulo: aviso.titulo,
            desc: aviso.mensaje,
            tiempo: formatearFechaRelativa(aviso.fechaUtc),
            accion: {
                label: 'Ver proceso',
                to: `/talento/solicitudes?solicitud=${aviso.idSolicitud}`,
            },
            icon: aviso.tipo === 'NuevaSolicitud' ? Building2 : Clock,
        }))
        : notificacionesLocales;
    const noLeidas = esTalento()
        ? noLeidasTalento
        : notificacionesLocales.filter(n => !n.leida).length;

    const marcarTodasLeidas = () =>
        setNotificacionesLocales(prev => prev.map(n => ({ ...n, leida: true })));
    const marcarLeida = (id) =>
        setNotificacionesLocales(prev => prev.map(n => n.id === id ? { ...n, leida: true } : n));

    const abrirAviso = async (event, notificacion) => {
        setNotifAbierto(false);
        setErrorOperacion('');
        if (!esTalento() || notificacion.leida) return;
        event.preventDefault();
        try {
            await marcarAvisoLeido(notificacion.id);
            navigate(notificacion.accion.to);
        } catch (err) {
            setErrorOperacion(err.response?.data?.detail || 'No se pudo marcar el aviso como leído.');
        }
    };

    const handleLogout = () => { logout(); navigate('/login'); };

    const cerrarMenu = () => { setMenuAbierto(false); botonMenuRef.current?.focus(); };

    useEffect(() => {
        if (!menuAbierto) return undefined;
        const panel = panelMenuRef.current;
        panel?.querySelector('a')?.focus();
        // Mientras el menú está abierto, el fondo no se desplaza y Tab no sale del panel.
        const overflowPrevio = document.body.style.overflow;
        document.body.style.overflow = 'hidden';
        const alTeclear = (e) => {
            if (e.key === 'Escape') { setMenuAbierto(false); botonMenuRef.current?.focus(); return; }
            if (e.key !== 'Tab' || !panel) return;
            const enfocables = panel.querySelectorAll('a, button');
            const primero = enfocables[0];
            const ultimo = enfocables[enfocables.length - 1];
            if (e.shiftKey && document.activeElement === primero) { e.preventDefault(); ultimo.focus(); }
            else if (!e.shiftKey && document.activeElement === ultimo) { e.preventDefault(); primero.focus(); }
        };
        document.addEventListener('keydown', alTeclear);
        return () => {
            document.body.style.overflow = overflowPrevio;
            document.removeEventListener('keydown', alTeclear);
        };
    }, [menuAbierto]);

    const getRolLabel = () => {
        if (esTalento()) return 'Vecino/a de Providencia';
        if (esEmpresa()) return identidad?.razonSocial
            ? `${identidad.razonSocial} · ${identidad.rolEmpresa}`
            : 'Empresa';
        if (esAdmin()) return 'Funcionario OMIL';
        return '';
    };

    const nombre = identidad?.nombreCompleto;

    const getConfigRuta = () => {
        if (esEmpresa()) return '/empresa/perfil';
        if (esAdmin()) return '/admin/dashboard';
        return '/talento/perfil';
    };

    return (
        <nav style={{ backgroundColor: '#0F243E' }}
            className="sticky top-0 z-50 shadow-lg"
            role="navigation" aria-label="Barra principal">
            <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
                <div className="flex items-center justify-between h-16">

                    <div className="flex items-center gap-2">
                    <button ref={botonMenuRef} type="button"
                        onClick={() => { setMenuAbierto(true); setNotifAbierto(false); setSubmenuAbierto(false); }}
                        className="lg:hidden p-2 -ml-2 rounded-lg text-gray-300 hover:bg-white/10 hover:text-white"
                        aria-label="Abrir menú de navegación" aria-expanded={menuAbierto} aria-controls="menu-movil">
                        <Menu className="w-6 h-6" aria-hidden="true" />
                    </button>
                    <Link to="/">
                        <img src="/images/logo-proviemplea.png" alt="ProviEmplea"
                            className="h-10 w-auto max-sm:h-8 min-w-16 object-contain" style={{ mixBlendMode: 'screen' }} />
                    </Link>
                    </div>

                    <div className="flex items-center gap-1 sm:gap-2">

                        {/* Avisos del vecino (empresa y OMIL aún no tienen mensajería, BL-04) */}
                        {esTalento() && <Link to="/talento/mensajes"
                            className="relative p-2 rounded-lg text-gray-300 hover:bg-white/10
                hover:text-white transition-colors"
                            aria-label={esTalento() ? 'Avisos de intermediación' : 'Mensajes'}>
                            <MessageSquare className="w-5 h-5" />
                            {noLeidas > 0 && <span className="absolute -top-0.5 -right-0.5 w-4 h-4 rounded-full
                text-white text-[9px] font-black flex items-center justify-center"
                                style={{ backgroundColor: '#4198B4' }}>
                                {noLeidas > 99 ? '99+' : noLeidas}
                            </span>}
                        </Link>}

                        {/* Notificaciones */}
                        <div className="relative">
                            <button
                                onClick={() => { setNotifAbierto(!notifAbierto); setSubmenuAbierto(false); }}
                                className="relative p-2 rounded-lg text-gray-300 hover:bg-white/10
                  hover:text-white transition-colors"
                                aria-label={`Notificaciones — ${noLeidas} sin leer`}
                                aria-expanded={notifAbierto}>
                                <Bell className="w-5 h-5" />
                                {noLeidas > 0 && !esTalento() && (
                                    <span className="absolute -top-0.5 -right-0.5 w-4 h-4 rounded-full
                    bg-red-500 text-white text-[9px] font-black flex items-center justify-center">
                                        {noLeidas}
                                    </span>
                                )}
                            </button>

                            {notifAbierto && (
                                <div className="absolute right-0 mt-2 w-96 max-sm:fixed max-sm:inset-x-3 max-sm:top-16 max-sm:w-auto bg-white rounded-2xl
                  shadow-2xl border border-slate-100 z-50 overflow-hidden">
                                    <div className="flex items-center justify-between px-5 py-4 border-b border-slate-100">
                                        <div>
                                            <h3 className="font-bold text-sm" style={{ color: '#0F243E' }}>Notificaciones</h3>
                                            <p className="text-xs text-slate-500 mt-0.5">{noLeidas} sin leer</p>
                                        </div>
                                        {noLeidas > 0 && (
                                            <button onClick={marcarTodasLeidas}
                                                className="text-xs font-semibold hover:underline"
                                                style={{ color: '#4198B4' }}>
                                                Marcar todas como leídas
                                            </button>
                                        )}
                                    </div>

                                    {errorOperacion && (
                                        <p role="alert" className="border-b border-red-100 bg-red-50 px-5 py-2 text-xs text-red-700">
                                            {errorOperacion}
                                        </p>
                                    )}
                                    {esTalento() && errorCargaAvisos && (
                                        <p role="alert" className="border-b border-red-100 bg-red-50 px-5 py-2 text-xs text-red-700">
                                            {errorCargaAvisos}
                                        </p>
                                    )}
                                    <div className="max-h-96 overflow-y-auto divide-y divide-slate-50">
                                        {notificaciones.length === 0 ? (
                                            <p className="p-6 text-center text-sm text-slate-500">
                                                {esTalento() ? 'No tienes avisos de intermediación.' : 'No hay notificaciones.'}
                                            </p>
                                        ) : notificaciones.map((notif) => {
                                            const colores = coloresTipo[notif.tipo];
                                            const Icon = notif.icon;
                                            return (
                                                <div key={notif.id}
                                                    className={`p-4 transition-colors hover:bg-slate-50 ${!notif.leida ? 'bg-blue-50/40' : ''}`}>
                                                    <div className="flex gap-3">
                                                        <div className={`w-9 h-9 rounded-xl flex items-center justify-center shrink-0 ${colores.bg}`}>
                                                            <Icon className={`w-4 h-4 ${colores.text}`} />
                                                        </div>
                                                        <div className="flex-1 min-w-0">
                                                            <div className="flex items-start justify-between gap-2">
                                                                <p className="text-sm font-semibold text-slate-800 leading-tight">{notif.titulo}</p>
                                                                {!notif.leida && <div className={`w-2 h-2 rounded-full shrink-0 mt-1 ${colores.dot}`} />}
                                                            </div>
                                                            <p className="text-xs text-slate-500 mt-0.5 leading-relaxed">{notif.desc}</p>
                                                            <div className="flex items-center justify-between mt-2">
                                                                <span className="text-[10px] text-slate-400">{notif.tiempo}</span>
                                                                {notif.accion && (
                                                                    <Link to={notif.accion.to}
                                                                        onClick={event => {
                                                                            if (esTalento()) abrirAviso(event, notif);
                                                                            else { marcarLeida(notif.id); setNotifAbierto(false); }
                                                                        }}
                                                                        className="text-[10px] font-bold hover:underline"
                                                                        style={{ color: '#4198B4' }}>
                                                                        {notif.accion.label} →
                                                                    </Link>
                                                                )}
                                                            </div>
                                                        </div>
                                                    </div>
                                                </div>
                                            );
                                        })}
                                    </div>

                                    {esTalento() && <div className="px-5 py-3 border-t border-slate-100 text-center">
                                        <Link to="/talento/mensajes" onClick={() => setNotifAbierto(false)}
                                            className="text-xs font-semibold hover:underline"
                                            style={{ color: '#4198B4' }}>
                                            {esTalento() ? 'Ver todos los avisos' : 'Ver todas las notificaciones'}
                                        </Link>
                                    </div>}
                                </div>
                            )}
                        </div>

                        <div className="w-px h-6 bg-white/20 mx-1 max-sm:hidden" />

                        {/* Menú usuario */}
                        <div className="relative">
                            <button
                                onClick={() => { setSubmenuAbierto(!submenuAbierto); setNotifAbierto(false); }}
                                className="flex items-center gap-2.5 px-2 sm:px-3 py-2 rounded-lg
                  text-gray-300 hover:bg-white/10 transition-colors"
                                aria-expanded={submenuAbierto}
                                aria-label={nombre ? `Mi cuenta: ${nombre}, ${getRolLabel()}` : 'Mi cuenta'}>
                                <div className="w-8 h-8 rounded-full flex items-center justify-center
                  text-white font-bold text-sm"
                                    style={{ backgroundColor: '#4198B4' }}>
                                    {(nombre || getRolLabel()).charAt(0)}
                                </div>
                                <div className="text-left hidden sm:block">
                                    <p className="text-xs font-semibold text-white leading-none truncate max-w-[12rem]">
                                        {nombre || 'Mi cuenta'}
                                    </p>
                                    <p className="text-[10px] mt-0.5" style={{ color: '#4198B4' }}>
                                        {getRolLabel()}
                                    </p>
                                </div>
                                <ChevronDown className="w-3.5 h-3.5 text-gray-400 max-sm:hidden" />
                            </button>

                            {submenuAbierto && (
                                <div className="absolute right-0 mt-2 w-56 bg-white rounded-xl
                  shadow-lg border border-slate-100 py-1 z-50">
                                    <div className="px-4 py-3 border-b border-slate-100">
                                        {nombre && <p className="text-sm font-semibold text-slate-800 truncate">{nombre}</p>}
                                        <div className="flex items-center gap-1.5">
                                            <Shield className="w-3 h-3" style={{ color: '#4198B4' }} />
                                            <p className="text-xs" style={{ color: '#4198B4' }}>{getRolLabel()}</p>
                                        </div>
                                    </div>
                                    <Link to={getConfigRuta()}
                                        onClick={() => setSubmenuAbierto(false)}
                                        className="flex items-center gap-2 px-4 py-2.5 text-sm
                      text-slate-700 hover:bg-slate-50 transition-colors">
                                        <Settings className="w-4 h-4 text-slate-400" />
                                        Configuración
                                    </Link>
                                    <Link to="/cuenta/privacidad"
                                        onClick={() => setSubmenuAbierto(false)}
                                        className="flex items-center gap-2 px-4 py-2.5 text-sm
                      text-slate-700 hover:bg-slate-50 transition-colors">
                                        <Shield className="w-4 h-4 text-slate-400" />
                                        Privacidad y mis datos
                                    </Link>
                                    <Link to="/cuenta/privacidad#cambiar-contrasena"
                                        onClick={() => setSubmenuAbierto(false)}
                                        className="flex items-center gap-2 px-4 py-2.5 text-sm
                      text-slate-700 hover:bg-slate-50 transition-colors">
                                        <KeyRound className="w-4 h-4 text-slate-400" />
                                        Cambiar contraseña
                                    </Link>
                                    <div className="border-t border-slate-100 mt-1" />
                                    <button onClick={handleLogout}
                                        className="flex items-center gap-2 w-full px-4 py-2.5 text-sm
                      text-red-600 hover:bg-red-50 transition-colors">
                                        <LogOut className="w-4 h-4" />
                                        Cerrar sesión
                                    </button>
                                </div>
                            )}
                        </div>
                    </div>
                </div>
            </div>
            {menuAbierto && (
                <div className="lg:hidden fixed inset-0 z-[60]">
                    <div className="absolute inset-0 bg-slate-950/50" onClick={cerrarMenu} aria-hidden="true" />
                    <div id="menu-movil" ref={panelMenuRef} role="dialog" aria-modal="true" aria-label="Menú de navegación"
                        className="absolute inset-y-0 left-0 w-72 max-w-[85vw] overflow-y-auto overscroll-contain shadow-2xl"
                        style={{ backgroundColor: '#0F243E' }}>
                        <div className="flex justify-end p-2">
                            <button type="button" onClick={cerrarMenu}
                                className="p-2 rounded-lg text-gray-300 hover:bg-white/10 hover:text-white"
                                aria-label="Cerrar menú">
                                <X className="w-6 h-6" aria-hidden="true" />
                            </button>
                        </div>
                        <PanelNavegacion className="px-4 pb-6" onNavegar={() => setMenuAbierto(false)} />
                    </div>
                </div>
            )}
            {/* Widget Accesibilidad */}
            <AccesibilidadWidget />
            {sesionPorVencer && (
                <div role="alert" className="bg-amber-100 text-amber-900 text-sm text-center px-4 py-2">
                    Tu sesión vence en menos de 5 minutos. Guarda tus cambios: luego tendrás que volver a ingresar.
                </div>
            )}
        </nav>
    );
};

export default Navbar;
