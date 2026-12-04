// =============================================
// PROVIEMPLEA - SEGUIMIENTO CANDIDATOS
// archivo: src/pages/empresa/SeguimientoCandidatos.jsx
// descripción: Solicitudes de talento de la empresa
// con su etapa (GET /empresas/me/solicitudes-talento).
// El CV ciego completo solo se abre en "Autorizada".
// =============================================

import { useState, useEffect } from 'react';
import { useNavigate } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { empresaService } from '../../services/api';
import { formatearFechaRelativa } from '../../utils/formatters';
import { Eye, Inbox } from 'lucide-react';

// Etapas de la API (V16) y cómo se muestran.
const ESTADOS = {
    'Pendiente OMIL': 'bg-blue-100 text-blue-800',
    Autorizada: 'bg-green-100 text-green-800',
    Entrevista: 'bg-purple-100 text-purple-800',
    Contratado: 'bg-emerald-100 text-emerald-800',
    'No seleccionado': 'bg-red-100 text-red-800',
    Cerrada: 'bg-slate-100 text-slate-600',
};

const SeguimientoCandidatos = () => {
    const [solicitudes, setSolicitudes] = useState([]);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState('');
    const [filtro, setFiltro] = useState('');
    const navigate = useNavigate();

    useEffect(() => {
        // ponytail: primera página de 50; paginar cuando una empresa supere ese volumen.
        empresaService.getSolicitudes({ tamanoPagina: 50 })
            .then(res => setSolicitudes(res.data?.resultados || []))
            .catch(err => setError(err.response?.data?.detail || 'No fue posible cargar tus solicitudes.'))
            .finally(() => setLoading(false));
    }, []);

    const solicitudesFiltradas = solicitudes.filter(s => !filtro || s.estado === filtro);

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="flex-1 space-y-6">

                        <div>
                            <h1 className="text-2xl font-black" style={{ color: '#0F243E' }}>
                                Seguimiento de candidatos
                            </h1>
                            <p className="text-slate-500 text-sm mt-1">
                                Tus solicitudes a la OMIL Municipal. El CV ciego completo se habilita cuando la OMIL autoriza la solicitud.
                            </p>
                        </div>

                        <div className="grid grid-cols-3 lg:grid-cols-6 gap-3">
                            {Object.entries(ESTADOS).map(([estado, color]) => (
                                <button key={estado} onClick={() => setFiltro(filtro === estado ? '' : estado)}
                                    aria-pressed={filtro === estado}
                                    className={`bg-white rounded-xl border shadow-sm p-3 text-center ${filtro === estado ? 'border-[#4198B4]' : 'border-slate-100'}`}>
                                    <p className="text-2xl font-black" style={{ color: '#0F243E' }}>
                                        {solicitudes.filter(s => s.estado === estado).length}
                                    </p>
                                    <span className={`text-[10px] font-semibold px-2 py-0.5 rounded-full ${color}`}>
                                        {estado}
                                    </span>
                                </button>
                            ))}
                        </div>

                        {error && (
                            <div role="alert" className="rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">
                                {error}
                            </div>
                        )}

                        {loading ? (
                            <div className="bg-white rounded-2xl border border-slate-100 p-5 animate-pulse">
                                <div className="h-4 bg-slate-100 rounded w-1/3 mb-2" />
                                <div className="h-3 bg-slate-100 rounded w-1/2" />
                            </div>
                        ) : solicitudesFiltradas.length === 0 ? (
                            <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-16 text-center">
                                <Inbox className="w-12 h-12 text-slate-200 mx-auto mb-4" />
                                <h3 className="font-bold text-slate-700 mb-2">Sin solicitudes</h3>
                                <p className="text-sm text-slate-500">
                                    No hay solicitudes{filtro ? ` en "${filtro}"` : ''}. Explora la vitrina de talentos.
                                </p>
                            </div>
                        ) : (
                            <ul className="space-y-3">
                                {solicitudesFiltradas.map(sol => (
                                    <li key={sol.id} data-testid="solicitud-empresa"
                                        className="bg-white rounded-2xl border border-slate-100 shadow-sm p-5 flex items-center gap-4">
                                        <div className="flex-1 min-w-0">
                                            <p className="font-bold text-slate-800 text-sm">
                                                {sol.codigoTalento} · Solicitud #{sol.id}
                                            </p>
                                            <p className="text-xs text-slate-500 mt-0.5">
                                                Solicitud: {formatearFechaRelativa(sol.fechaSolicitudUtc)} · Último cambio: {formatearFechaRelativa(sol.fechaUltimoCambioUtc)}
                                            </p>
                                        </div>
                                        <span className={`text-xs font-bold px-2.5 py-1 rounded-full shrink-0 ${ESTADOS[sol.estado] || ''}`}>
                                            {sol.estado}
                                        </span>
                                        {sol.estado === 'Autorizada' && (
                                            <button onClick={() => navigate(`/empresa/solicitudes/${sol.id}/cv-ciego`)}
                                                className="inline-flex items-center gap-1.5 rounded-xl px-3 py-2 text-xs font-bold text-white"
                                                style={{ backgroundColor: '#4198B4' }}>
                                                <Eye className="w-3.5 h-3.5" /> Ver CV ciego
                                            </button>
                                        )}
                                    </li>
                                ))}
                            </ul>
                        )}
                    </main>
                </div>
            </div>
        </div>
    );
};

export default SeguimientoCandidatos;
