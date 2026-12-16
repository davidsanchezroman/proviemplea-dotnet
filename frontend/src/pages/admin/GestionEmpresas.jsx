// =============================================
// PROVIEMPLEA - GESTIÓN EMPRESAS ADMIN
// archivo: src/pages/admin/GestionEmpresas.jsx
// descripción: Lista de todas las empresas
// registradas en el sistema. Solo OMIL.
// =============================================

import { useState, useEffect } from 'react';
import { Link } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { adminService } from '../../services/api';
import { formatearFechaRelativa } from '../../utils/formatters';
import { Building2, Plus, Search, Eye, ChevronRight } from 'lucide-react';
import { tablaMovil, cabeceraMovil, cuerpoMovil, filaMovil, celdaMovil, rotuloMovil } from '../../constants/tablaMovil';

const GestionEmpresas = () => {
    const [empresas, setEmpresas] = useState([]);
    const [loading, setLoading] = useState(true);
    const [errorCarga, setErrorCarga] = useState('');
    const [busqueda, setBusqueda] = useState('');
    const [filtroEstado, setFiltroEstado] = useState('Todos');
    const [pagina, setPagina] = useState(1);
    const [totalPaginas, setTotalPaginas] = useState(1);
    const [totalResultados, setTotalResultados] = useState(0);

    const cargar = async (estado, paginaSolicitada = 1) => {
        setLoading(true);
        setErrorCarga('');
        try {
            const res = await adminService.getEmpresas({ estado, pagina: paginaSolicitada, tamanoPagina: 50 });
            setEmpresas(res.data.resultados || []);
            setPagina(res.data.pagina || 1);
            setTotalPaginas(res.data.totalPaginas || 1);
            setTotalResultados(res.data.totalResultados || 0);
        } catch (err) {
            setErrorCarga(err.response?.data?.detail || 'No fue posible cargar las empresas.');
        } finally {
            setLoading(false);
        }
    };

    useEffect(() => { cargar('Todos'); }, []);

    const empresasFiltradas = empresas.filter(e =>
        e.emailAdministrador?.toLowerCase().includes(busqueda.toLowerCase()) ||
        e.razonSocial?.toLowerCase().includes(busqueda.toLowerCase()) ||
        e.rutEmpresa?.toLowerCase().includes(busqueda.toLowerCase())
    );

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="flex-1 max-lg:min-w-0 max-lg:pb-20 space-y-6">

                        <div className="flex flex-wrap items-center justify-between gap-3">
                            <div>
                                <h1 className="text-2xl font-black" style={{ color: '#0F243E' }}>
                                    Gestión de Empresas
                                </h1>
                                <p className="text-slate-500 text-sm mt-1">
                                    Empresas registradas en ProviEmplea.
                                </p>
                            </div>
                            <Link to="/admin/empresas/nueva" className="inline-flex items-center gap-2 rounded-xl bg-[#287A96] px-4 py-2.5 text-sm font-bold text-white">
                                <Plus className="h-4 w-4" aria-hidden="true" /> Crear nueva empresa
                            </Link>
                        </div>

                        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-5">
                            <div className="flex flex-col sm:flex-row gap-3">
                                <div className="relative flex-1">
                                    <Search className="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-slate-400" />
                                    <input type="text" value={busqueda}
                                        onChange={e => setBusqueda(e.target.value)}
                                        placeholder="Buscar empresa..."
                                        className="w-full pl-10 pr-4 py-2.5 text-sm border border-slate-200 rounded-xl outline-none focus:border-[#4198B4]" />
                                </div>
                                <select
                                    value={filtroEstado}
                                    onChange={e => { setFiltroEstado(e.target.value); cargar(e.target.value); }}
                                    className="px-3 py-2.5 text-sm border border-slate-200 rounded-xl outline-none text-slate-600"
                                >
                                    <option value="Todos">Todos los estados</option>
                                    <option value="Pendiente">Pendientes</option>
                                    <option value="Aprobada">Aprobadas</option>
                                    <option value="Rechazada">Rechazadas</option>
                                </select>
                            </div>
                        </div>

                        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm overflow-hidden">
                            {loading ? (
                                <div className="p-8 space-y-3">
                                    {[1, 2, 3].map(i => (
                                        <div key={i} className="h-14 bg-slate-50 rounded-xl animate-pulse" />
                                    ))}
                                </div>
                            ) : errorCarga ? (
                                <div className="p-16 text-center space-y-3">
                                    <p className="text-red-600 text-sm">{errorCarga}</p>
                                    <button
                                        onClick={() => cargar(filtroEstado, pagina)}
                                        className="text-sm font-bold text-[#4198B4] hover:underline">
                                        Reintentar
                                    </button>
                                </div>
                            ) : empresasFiltradas.length === 0 ? (
                                <div className="p-16 text-center">
                                    <Building2 className="w-12 h-12 text-slate-200 mx-auto mb-4" />
                                    <p className="text-slate-400 text-sm">No hay empresas registradas.</p>
                                </div>
                            ) : (
                                <table className={`w-full ${tablaMovil}`} role="table">
                                    <thead className={cabeceraMovil}>
                                        <tr className="border-b border-slate-100">
                                            {['Empresa', 'RUT', 'Correo', 'Registro', 'Acción'].map(col => (
                                                <th key={col} className="text-left px-5 py-3.5 text-xs font-black
                          uppercase tracking-wider text-slate-400">
                                                    {col}
                                                </th>
                                            ))}
                                        </tr>
                                    </thead>
                                    <tbody className={`divide-y divide-slate-50 ${cuerpoMovil}`} role="rowgroup">
                                        {empresasFiltradas.map((empresa) => (
                                            <tr key={empresa.id} role="row" className={`hover:bg-slate-50 transition-colors ${filaMovil}`}>
                                                <td role="cell" className={`px-5 py-4 ${celdaMovil}`}>
                                                    <div className="flex items-center gap-3">
                                                        <div className="w-9 h-9 rounded-xl flex items-center
                              justify-center text-white font-bold text-sm shrink-0"
                                                            style={{ backgroundColor: '#0F243E' }}>
                                                            {(empresa.razonSocial || 'E').charAt(0)}
                                                        </div>
                                                        <p className="text-sm font-bold text-slate-700">
                                                            {empresa.razonSocial || '—'}
                                                        </p>
                                                    </div>
                                                </td>
                                                <td role="cell" data-label="RUT" className={`px-5 py-4 ${celdaMovil} ${rotuloMovil}`}>
                                                    <p className="text-xs text-slate-500">{empresa.rutEmpresa || '—'}</p>
                                                </td>
                                                <td role="cell" data-label="Correo" className={`px-5 py-4 ${celdaMovil} ${rotuloMovil}`}>
                                                    <p className="text-xs text-slate-500 max-lg:break-all">{empresa.emailAdministrador}</p>
                                                </td>
                                                <td role="cell" data-label="Registro" className={`px-5 py-4 ${celdaMovil} ${rotuloMovil}`}>
                                                    <p className="text-xs text-slate-400">
                                                        {formatearFechaRelativa(empresa.fechaRegistroUtc)}
                                                    </p>
                                                </td>
                                                <td role="cell" className={`px-5 py-4 ${celdaMovil} max-lg:pt-2`}>
                                                    <Link to={`/admin/empresas/${empresa.id}`}
                                                        className="flex items-center gap-1 text-xs font-bold
                              px-2.5 py-1.5 rounded-lg bg-slate-100 text-slate-600
                              hover:bg-slate-200 transition-colors w-fit">
                                                        <Eye className="w-3.5 h-3.5" />
                                                        Ver
                                                    </Link>
                                                </td>
                                            </tr>
                                        ))}
                                    </tbody>
                                </table>
                            )}
                        </div>
                        {!loading && !errorCarga && totalResultados > 50 && (
                            <div className="flex items-center justify-between text-sm text-slate-500">
                                <span>{totalResultados} empresas · Página {pagina} de {totalPaginas}</span>
                                <div className="flex items-center gap-2">
                                    <button
                                        onClick={() => cargar(filtroEstado, pagina - 1)}
                                        disabled={pagina <= 1}
                                        className="rounded-lg border border-slate-200 px-3 py-2 disabled:opacity-40">
                                        Anterior
                                    </button>
                                    <button
                                        onClick={() => cargar(filtroEstado, pagina + 1)}
                                        disabled={pagina >= totalPaginas}
                                        className="flex items-center gap-1 rounded-lg border border-slate-200 px-3 py-2 disabled:opacity-40">
                                        Siguiente <ChevronRight className="w-4 h-4" />
                                    </button>
                                </div>
                            </div>
                        )}
                    </main>
                </div>
            </div>
        </div>
    );
};

export default GestionEmpresas;
