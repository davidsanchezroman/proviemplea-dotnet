// =============================================
// PROVIEMPLEA - DASHBOARD EMPRESA
// archivo: src/pages/empresa/DashboardEmpresa.jsx
// descripción: Panel principal de la empresa.
// Muestra KPIs, solicitudes recientes y
// accesos rápidos a la vitrina de talentos.
// =============================================

import { useState, useEffect } from 'react';
import { Link } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { empresaService } from '../../services/api';
import { ESTADOS_INTERMEDIACION } from '../../constants/api';
import { mapearErrorApi } from '../../utils/intermediacion';
import { useAuth } from '../../context/AuthContext';
import {
    Eye, Users, Briefcase, Clock, ArrowRight,
    CheckCircle, Building2, Search, TrendingUp, AlertCircle, UserRound
} from 'lucide-react';
import { formatearFechaRelativa } from '../../utils/formatters';

const DashboardEmpresa = () => {
    const { usuario } = useAuth();
    const [solicitudes, setSolicitudes] = useState([]);
    const [perfilEmpresa, setPerfilEmpresa] = useState(null);
    const [usuarioEmpresa, setUsuarioEmpresa] = useState(null);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState('');
    const [errorPerfil, setErrorPerfil] = useState('');
    const [cargandoPerfil, setCargandoPerfil] = useState(true);

    useEffect(() => {
        const cargar = async () => {
            try {
                const res = await empresaService.getTodasIntermediaciones();
                setSolicitudes(res.data.resultados || []);
            } catch (err) {
                setError(mapearErrorApi(err, 'No fue posible cargar el resumen de intermediaciones.'));
            } finally {
                setLoading(false);
            }
        };
        cargar();
    }, []);

    useEffect(() => {
        let activo = true;
        Promise.all([empresaService.getPerfil(), empresaService.getUsuarios()])
            .then(([perfilRespuesta, usuariosRespuesta]) => {
                if (!activo) return;
                setPerfilEmpresa(perfilRespuesta.data);
                setUsuarioEmpresa((usuariosRespuesta.data || [])
                    .find(miembro => miembro.usuarioId === usuario?.id_usuario) || null);
            })
            .catch(err => {
                if (activo) setErrorPerfil(mapearErrorApi(err, 'No fue posible cargar los datos de la empresa y del usuario.'));
            })
            .finally(() => {
                if (activo) setCargandoPerfil(false);
            });
        return () => { activo = false; };
    }, [usuario?.id_usuario]);

    const kpis = [
        { label: 'Solicitudes enviadas', valor: solicitudes.length, icon: Briefcase, color: '#4198B4' },
        { label: 'En gestión OMIL', valor: solicitudes.filter(s => s.estado === 'EnGestion').length, icon: Clock, color: '#6366f1' },
        { label: 'Colocados', valor: solicitudes.filter(s => s.estado === 'Colocado').length, icon: CheckCircle, color: '#22C55E' },
        { label: 'Talentos vistos', valor: 0, icon: Eye, color: '#F59E0B' },
    ];

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="flex-1 space-y-6">

                        {/* Header */}
                        <div className="flex items-center justify-between">
                            <div>
                                <h1 className="text-2xl font-black" style={{ color: '#0F243E' }}>
                                    Bienvenido/a{perfilEmpresa?.razonSocial ? `, ${perfilEmpresa.razonSocial}` : ' 👋'}
                                </h1>
                                <p className="mt-1 flex items-center gap-1.5 text-sm text-slate-500">
                                    <UserRound className="h-4 w-4" />
                                    {cargandoPerfil
                                        ? 'Cargando usuario…'
                                        : usuarioEmpresa
                                            ? `${usuarioEmpresa.nombreCompleto} · ${usuarioEmpresa.email}`
                                            : 'Sesión de usuario empresa'}
                                </p>
                                {errorPerfil && (
                                    <p role="alert" className="mt-2 text-xs text-amber-800">{errorPerfil}</p>
                                )}
                            </div>
                            <Link to="/empresa/vitrina"
                                className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl
                  text-white text-sm font-semibold transition-opacity hover:opacity-90"
                                style={{ backgroundColor: '#4198B4' }}>
                                <Search className="w-4 h-4" />
                                Buscar talentos
                            </Link>
                        </div>

                        {/* KPIs */}
                        <div className="grid grid-cols-2 lg:grid-cols-4 gap-4">
                            {kpis.map((kpi, idx) => (
                                <div key={idx} className="bg-white rounded-2xl border border-slate-100
                  shadow-sm p-5 space-y-3">
                                    <div className="flex items-center justify-between">
                                        <p className="text-xs font-medium text-slate-500">{kpi.label}</p>
                                        <div className="w-9 h-9 rounded-xl flex items-center justify-center"
                                            style={{ backgroundColor: `${kpi.color}15` }}>
                                            <kpi.icon className="w-4 h-4" style={{ color: kpi.color }} />
                                        </div>
                                        {error && (
                                            <div role="alert" className="flex items-start gap-2 rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">
                                                <AlertCircle className="h-5 w-5 shrink-0" />{error}
                                            </div>
                                        )}
                                    </div>
                                    <p className="text-3xl font-black" style={{ color: '#0F243E' }}>
                                        {loading ? '—' : kpi.valor}
                                    </p>
                                </div>
                            ))}
                        </div>

                        {/* Accesos rápidos */}
                        <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
                            {[
                                { titulo: 'Vitrina de Talentos', desc: 'Busca candidatos por habilidades', icon: Eye, to: '/empresa/vitrina', color: '#4198B4' },
                                { titulo: 'Seguimiento', desc: 'Estado de tus candidatos', icon: TrendingUp, to: '/empresa/seguimiento', color: '#6366f1' },
                                { titulo: 'Mi Empresa', desc: 'Gestiona el perfil empresarial', icon: Building2, to: '/empresa/perfil', color: '#22C55E' },
                            ].map((item, idx) => (
                                <Link key={idx} to={item.to}
                                    className="bg-white rounded-2xl border border-slate-100 shadow-sm p-5
                    hover:shadow-md transition-all hover:-translate-y-0.5 flex items-start gap-4">
                                    <div className="w-10 h-10 rounded-xl flex items-center justify-center shrink-0"
                                        style={{ backgroundColor: `${item.color}15` }}>
                                        <item.icon className="w-5 h-5" style={{ color: item.color }} />
                                    </div>
                                    <div>
                                        <p className="font-bold text-sm" style={{ color: '#0F243E' }}>{item.titulo}</p>
                                        <p className="text-xs text-slate-500 mt-0.5">{item.desc}</p>
                                    </div>
                                </Link>
                            ))}
                        </div>

                        {/* Solicitudes recientes */}
                        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
                            <div className="flex items-center justify-between mb-4">
                                <h2 className="font-bold text-sm" style={{ color: '#0F243E' }}>
                                    Solicitudes recientes
                                </h2>
                                <Link to="/empresa/historial"
                                    className="text-xs font-semibold hover:underline flex items-center gap-1"
                                    style={{ color: '#4198B4' }}>
                                    Ver todas <ArrowRight className="w-3 h-3" />
                                </Link>
                            </div>

                            {loading ? (
                                <div className="space-y-3">
                                    {[1, 2, 3].map(i => (
                                        <div key={i} className="h-12 bg-slate-50 rounded-xl animate-pulse" />
                                    ))}
                                </div>
                            ) : solicitudes.length === 0 ? (
                                <div className="text-center py-10">
                                    <Users className="w-10 h-10 text-slate-200 mx-auto mb-3" />
                                    <p className="text-sm text-slate-400">
                                        No hay solicitudes aún. Explora la vitrina de talentos.
                                    </p>
                                    <Link to="/empresa/vitrina"
                                        className="inline-flex items-center gap-1.5 mt-3 text-xs font-bold
                      hover:underline" style={{ color: '#4198B4' }}>
                                        Ir a la vitrina <ArrowRight className="w-3 h-3" />
                                    </Link>
                                </div>
                            ) : (
                                <div className="space-y-3">
                                    {solicitudes.slice(0, 5).map((sol, idx) => {
                                        const estado = ESTADOS_INTERMEDIACION[sol.estado];
                                        return (
                                            <div key={idx} className="flex items-center justify-between
                        p-3 bg-slate-50 rounded-xl">
                                                <div className="flex items-center gap-3">
                                                    <div className="w-8 h-8 rounded-lg flex items-center
                            justify-center text-white font-bold text-xs shrink-0"
                                                        style={{ backgroundColor: '#0F243E' }}>
                                                        T
                                                    </div>
                                                    <div>
                                                        <p className="text-xs font-bold text-slate-700">
                                                            {sol.codigoTalento}
                                                        </p>
                                                        <p className="text-xs text-slate-400">
                                                            {sol.cargoReferencia || 'Sin cargo de referencia'}
                                                            {' · '}{formatearFechaRelativa(sol.fechaCreacion)}
                                                        </p>
                                                    </div>
                                                </div>
                                                {estado && (
                                                    <span className={`text-xs font-bold px-2.5 py-1
                            rounded-full ${estado.color}`}>
                                                        {estado.label}
                                                    </span>
                                                )}
                                            </div>
                                        );
                                    })}
                                </div>
                            )}
                        </div>

                    </main>
                </div>
            </div>
        </div>
    );
};

export default DashboardEmpresa;
