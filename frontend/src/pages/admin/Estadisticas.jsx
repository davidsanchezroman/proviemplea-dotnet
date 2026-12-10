// =============================================
// PROVIEMPLEA - ESTADÍSTICAS ADMIN
// archivo: src/pages/admin/Estadisticas.jsx
// descripción: Métricas de empleabilidad de la OMIL
// (GET /api/admin/estadisticas, RF_08).
// =============================================

import { useState, useEffect } from 'react';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { adminService } from '../../services/api';
import { ESTADOS_INTERMEDIACION } from '../../constants/api';
import {
    Users, Building2, Briefcase, CheckCircle,
    TrendingUp, BarChart3, PieChart, Clock, Eye, Timer
} from 'lucide-react';

const COLORES_ESTADO = {
    NuevaSolicitud: '#3B82F6',
    EnGestion: '#F59E0B',
    DerivadoEmpresa: '#8B5CF6',
    Colocado: '#22C55E',
    CerradoSinColocacion: '#94a3b8',
};

const porcentaje = (parte, total) => (total ? Math.round((parte / total) * 100) : 0);

const Estadisticas = () => {
    const [stats, setStats] = useState(null);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState('');
    const [desde, setDesde] = useState('');
    const [hasta, setHasta] = useState('');

    // Recarga al cambiar el rango (T-09). Con desde > hasta no se consulta: la API respondería 400.
    const rangoInvalido = Boolean(desde && hasta && desde > hasta);
    useEffect(() => {
        if (rangoInvalido) return undefined;
        let vigente = true;
        const cargar = async () => {
            setLoading(true);
            setError('');
            try {
                const res = await adminService.getEstadisticas({ desde, hasta });
                if (vigente) setStats(res.data);
            } catch {
                if (vigente) setError('No se pudieron cargar las estadísticas. Intenta nuevamente.');
            } finally {
                if (vigente) setLoading(false);
            }
        };
        cargar();
        return () => { vigente = false; };
    }, [desde, hasta, rangoInvalido]);

    const total = stats?.solicitudesTotales ?? 0;
    const tasa = stats?.tasaContratacion;
    const dias = stats?.diasPromedioSolicitudAContratacion;
    const kpis = [
        { label: 'Vecinos aprobados', valor: stats?.vecinosAprobados ?? 0, icon: Users, color: '#4198B4', desc: 'Cuentas validadas por la OMIL' },
        { label: 'Talentos en vitrina', valor: stats?.talentosEnVitrina ?? 0, icon: Eye, color: '#0EA5E9', desc: 'Visibles para las empresas' },
        { label: 'Empresas aprobadas', valor: stats?.empresasAprobadas ?? 0, icon: Building2, color: '#6366f1', desc: 'Empresas validadas' },
        { label: 'Pendientes validación', valor: stats?.pendientesValidacion ?? 0, icon: Clock, color: '#EF4444', desc: 'Vecinos y empresas en revisión' },
        { label: 'Solicitudes totales', valor: total, icon: Briefcase, color: '#22C55E', desc: 'Procesos de intermediación' },
        { label: 'Colocados', valor: stats?.contratados ?? 0, icon: CheckCircle, color: '#F59E0B', desc: 'Solicitudes en estado Colocada' },
        { label: 'Tasa de colocación', valor: tasa == null ? 'Sin datos' : `${Math.round(tasa * 1000) / 10}%`, icon: TrendingUp, color: '#0F243E', desc: 'Colocados sobre procesos finalizados' },
        { label: 'Días a la colocación', valor: dias == null ? 'Sin datos' : dias, icon: Timer, color: '#4198B4', desc: 'Promedio desde la solicitud' },
        { label: 'Días a la primera gestión', valor: stats?.diasPromedioPrimeraGestion ?? 'Sin datos', icon: Clock, color: '#8B5CF6', desc: 'Promedio hasta la primera acción OMIL' },
    ];
    const rankings = [
        { titulo: 'Carreras u ocupaciones más solicitadas', filas: stats?.carrerasMasSolicitadas ?? [] },
        { titulo: 'Competencias más solicitadas', filas: stats?.competenciasMasSolicitadas ?? [] },
    ];
    const contratadosLey = stats?.contratadosLey21015;

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="flex-1 max-lg:min-w-0 max-lg:pb-20 space-y-6">

                        <div>
                            <h1 className="text-2xl font-black" style={{ color: '#0F243E' }}>
                                Estadísticas del sistema
                            </h1>
                            <p className="text-slate-500 text-sm mt-1">
                                Métricas de empleabilidad de ProviEmplea.
                            </p>
                        </div>

                        <section aria-label="Rango de fechas" className="flex flex-wrap items-end gap-3 rounded-2xl border border-slate-100 bg-white p-4 shadow-sm">
                            <label className="text-xs font-semibold text-slate-600">
                                Desde
                                <input type="date" value={desde} max={hasta || undefined} onChange={e => setDesde(e.target.value)}
                                    className="mt-1 block rounded-lg border border-slate-200 px-2 py-1.5 text-sm" />
                            </label>
                            <label className="text-xs font-semibold text-slate-600">
                                Hasta
                                <input type="date" value={hasta} min={desde || undefined} onChange={e => setHasta(e.target.value)}
                                    className="mt-1 block rounded-lg border border-slate-200 px-2 py-1.5 text-sm" />
                            </label>
                            {(desde || hasta) && (
                                <button type="button" onClick={() => { setDesde(''); setHasta(''); }}
                                    className="rounded-lg px-3 py-2 text-xs font-bold text-[#287A96] hover:bg-[#E8F4F7]">
                                    Ver todo el período
                                </button>
                            )}
                            <p className="w-full text-xs text-slate-400">
                                El rango acota las solicitudes por su fecha de creación; vecinos, empresas y vitrina muestran el total actual.
                            </p>
                        </section>

                        {(error || rangoInvalido) && (
                            <div role="alert" className="rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">
                                {rangoInvalido ? 'La fecha inicial no puede ser posterior a la final.' : error}
                            </div>
                        )}

                        {/* KPIs */}
                        <div className="grid grid-cols-2 lg:grid-cols-4 gap-4">
                            {kpis.map((kpi) => (
                                <div key={kpi.label} className="bg-white rounded-2xl border border-slate-100
                  shadow-sm p-5">
                                    <div className="flex items-center justify-between mb-3">
                                        <p className="text-xs font-medium text-slate-500">{kpi.label}</p>
                                        <div className="w-9 h-9 rounded-xl flex items-center justify-center"
                                            style={{ backgroundColor: `${kpi.color}15` }}>
                                            <kpi.icon className="w-4 h-4" style={{ color: kpi.color }} />
                                        </div>
                                    </div>
                                    <p className="text-3xl font-black" style={{ color: '#0F243E' }}>
                                        {loading || error ? '—' : kpi.valor}
                                    </p>
                                    <p className="text-xs text-slate-400 mt-1">{kpi.desc}</p>
                                </div>
                            ))}
                        </div>

                        {/* Distribución por estado */}
                        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
                            <h2 className="font-bold text-sm mb-4 flex items-center gap-2"
                                style={{ color: '#0F243E' }}>
                                <BarChart3 className="w-4 h-4" style={{ color: '#4198B4' }} />
                                Distribución de solicitudes por estado
                            </h2>
                            <ul className="space-y-3">
                                {Object.entries(ESTADOS_INTERMEDIACION).map(([estado, { label }]) => {
                                    const cantidad = stats?.solicitudesPorEstado?.[estado] ?? 0;
                                    const pct = porcentaje(cantidad, total);
                                    return (
                                        <li key={estado} data-estado={estado}>
                                            <div className="flex items-center justify-between mb-1">
                                                <p className="text-xs font-semibold text-slate-600">{label}</p>
                                                <p className="text-xs text-slate-400">{cantidad} ({pct}%)</p>
                                            </div>
                                            <div aria-hidden="true" className="w-full h-2 bg-slate-100 rounded-full overflow-hidden">
                                                <div className="h-full rounded-full transition-all duration-700"
                                                    style={{ width: `${pct}%`, backgroundColor: COLORES_ESTADO[estado] }} />
                                            </div>
                                        </li>
                                    );
                                })}
                            </ul>
                        </div>

                        {/* Rankings (T-09) */}
                        <div className="grid gap-4 lg:grid-cols-2">
                            {rankings.map(({ titulo, filas }) => (
                                <section key={titulo} aria-label={titulo} className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
                                    <h2 className="font-bold text-sm mb-4" style={{ color: '#0F243E' }}>{titulo}</h2>
                                    {filas.length === 0 ? (
                                        <p className="text-xs text-slate-500">{loading ? 'Cargando…' : 'Sin solicitudes en el período.'}</p>
                                    ) : (
                                        <ol className="space-y-2">
                                            {filas.map((f, i) => (
                                                <li key={`${i}-${f.nombre}`} className="flex justify-between text-sm text-slate-700">
                                                    <span>{i + 1}. {f.nombre}</span>
                                                    <span className="font-bold">{f.cantidad}</span>
                                                </li>
                                            ))}
                                        </ol>
                                    )}
                                </section>
                            ))}
                        </div>

                        {/* Ley 21.015 */}
                        <div className="bg-purple-50 rounded-2xl border border-purple-100 p-6">
                            <h2 className="font-bold text-sm mb-4 flex items-center gap-2 text-purple-800">
                                <PieChart className="w-4 h-4" />
                                Inclusión Laboral — Ley 21.015
                            </h2>
                            <div className="bg-white rounded-xl p-4 border border-purple-100 max-w-xs">
                                <p className="text-2xl font-black text-purple-700">
                                    {loading || error ? '—' : contratadosLey ?? '1 a 4'}
                                </p>
                                <p className="text-xs text-purple-600 mt-1">Colocados con Ley 21.015</p>
                            </div>
                            <p className="text-xs text-purple-700 mt-3">
                                Siempre considera todo el período (no se acota por fechas). Solo cuenta a quienes autorizaron el uso de este dato. Las cifras de 1 a 4 se
                                muestran como rango para no permitir identificar a las personas.
                            </p>
                        </div>

                    </main>
                </div>
            </div>
        </div>
    );
};

export default Estadisticas;
