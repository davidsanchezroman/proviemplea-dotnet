// =============================================
// PROVIEMPLEA - SOLICITUDES ADMIN
// archivo: src/pages/admin/SolicitudesAdmin.jsx
// descripción: Revisión OMIL de solicitudes de
// entrega del CV ciego a empresas.
// =============================================

import { useState, useEffect } from 'react';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { adminService } from '../../services/api';
import { formatearFechaRelativa } from '../../utils/formatters';
import { CheckCircle, Inbox, Loader2 } from 'lucide-react';

const SolicitudesAdmin = () => {
    const [solicitudes, setSolicitudes] = useState([]);
    const [loading, setLoading] = useState(true);
    const [actualizando, setActualizando] = useState(null);
    const [error, setError] = useState('');
    const [mensaje, setMensaje] = useState('');

    useEffect(() => { cargar(); }, []);

    const cargar = async () => {
        setLoading(true);
        setError('');
        try {
            const res = await adminService.getSolicitudesTalentoPendientes();
            setSolicitudes(res.data?.resultados || []);
        } catch (err) {
            setError(err.response?.data?.detail || err.response?.data?.title || 'No fue posible cargar las solicitudes pendientes.');
        } finally {
            setLoading(false);
        }
    };

    const handleAutorizar = async (solicitud) => {
        setError('');
        setMensaje('');
        setActualizando(solicitud.id);
        try {
            const respuesta = await adminService.autorizarSolicitudTalento(solicitud.id);
            setSolicitudes(prev => prev.filter(item => item.id !== solicitud.id));
            setMensaje(`Se autorizó la entrega del CV ciego de ${respuesta.data?.codigoTalento || solicitud.codigoTalento} a la empresa solicitante.`);
        } catch (err) {
            setError(err.response?.data?.detail || err.response?.data?.title || 'No fue posible autorizar la solicitud.');
        } finally {
            setActualizando(null);
        }
    };

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="flex-1 space-y-6">

                        <div>
                            <h1 className="text-2xl font-black" style={{ color: '#0F243E' }}>
                                Solicitudes pendientes OMIL
                            </h1>
                            <p className="text-slate-500 text-sm mt-1">
                                Revisa cada solicitud y autoriza la entrega del CV ciego. La OMIL mantiene la intermediación y no libera datos de contacto.
                            </p>
                        </div>

                        {error && <div role="alert" className="rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">{error}</div>}
                        {mensaje && <div role="status" className="rounded-xl border border-green-200 bg-green-50 p-4 text-sm text-green-800">{mensaje}</div>}

                        {/* Lista */}
                        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm overflow-hidden">
                            {loading ? (
                                <div className="p-8 space-y-3">
                                    {[1, 2, 3].map(i => (
                                        <div key={i} className="h-16 bg-slate-50 rounded-xl animate-pulse" />
                                    ))}
                                </div>
                            ) : solicitudes.length === 0 ? (
                                <div className="p-16 text-center">
                                    <Inbox className="w-12 h-12 text-slate-200 mx-auto mb-4" />
                                    <p className="text-slate-400 text-sm">No hay solicitudes.</p>
                                </div>
                            ) : (
                                <table className="w-full">
                                    <thead>
                                        <tr className="border-b border-slate-100">
                                            {['Empresa', 'Talento', 'Estado', 'Solicitada', 'Acción'].map(col => (
                                                <th key={col} className="text-left px-5 py-3.5 text-xs font-black
                          uppercase tracking-wider text-slate-400">
                                                    {col}
                                                </th>
                                            ))}
                                        </tr>
                                    </thead>
                                    <tbody className="divide-y divide-slate-50">
                                        {solicitudes.map((sol) => {
                                            return (
                                                <tr key={sol.id} className="hover:bg-slate-50 transition-colors">
                                                    <td className="px-5 py-4">
                                                        <p className="text-sm font-bold text-slate-700">
                                                                {sol.razonSocial}
                                                        </p>
                                                    </td>
                                                    <td className="px-5 py-4">
                                                        <p className="text-sm text-slate-600 font-mono">
                                                                {sol.codigoTalento}
                                                        </p>
                                                    </td>
                                                    <td className="px-5 py-4">
                                                        <span className="rounded-full bg-amber-100 px-2.5 py-1 text-xs font-bold text-amber-800">
                                                            {sol.estado}
                                                        </span>
                                                    </td>
                                                    <td className="px-5 py-4">
                                                        <p className="text-xs text-slate-400">
                                                            {formatearFechaRelativa(sol.fechaSolicitudUtc)}
                                                        </p>
                                                    </td>
                                                    <td className="px-5 py-4">
                                                        <button
                                                            type="button"
                                                            onClick={() => handleAutorizar(sol)}
                                                            disabled={actualizando === sol.id}
                                                            className="inline-flex items-center gap-2 rounded-lg bg-[#0F243E] px-3 py-2 text-xs font-bold text-white disabled:opacity-50"
                                                        >
                                                            {actualizando === sol.id
                                                                ? <Loader2 className="h-4 w-4 animate-spin" />
                                                                : <CheckCircle className="h-4 w-4" />}
                                                            Autorizar CV ciego
                                                        </button>
                                                    </td>
                                                </tr>
                                            );
                                        })}
                                    </tbody>
                                </table>
                            )}
                        </div>
                    </main>
                </div>
            </div>
        </div>
    );
};

export default SolicitudesAdmin;
