// =============================================
// PROVIEMPLEA - GESTIÓN TALENTOS ADMIN
// archivo: src/pages/admin/GestionTalentos.jsx
// descripción: Lista de todos los talentos
// del sistema con opciones de validación.
// Solo accesible para funcionarios OMIL.
// =============================================

import { useState, useEffect } from 'react';
import { Link } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { adminService } from '../../services/api';
import { formatearFechaRelativa } from '../../utils/formatters';
import {
    Users, UserPlus, Search, CheckCircle, XCircle,
    Clock, Eye, ChevronRight, Filter
} from 'lucide-react';
import { tablaMovil, cabeceraMovil, cuerpoMovil, filaMovil, celdaMovil, rotuloMovil } from '../../constants/tablaMovil';

const estadoColors = {
    'Pendiente': 'bg-yellow-100 text-yellow-800',
    'Aprobada': 'bg-green-100 text-green-800',
    'Rechazada': 'bg-red-100 text-red-800',
};

const GestionTalentos = () => {
    const [talentos, setTalentos] = useState([]);
    const [loading, setLoading] = useState(true);
    const [errorCarga, setErrorCarga] = useState('');
    const [busqueda, setBusqueda] = useState('');
    const [filtroEstado, setFiltroEstado] = useState('Todos');
    const [pagina, setPagina] = useState(1);
    const [totalPaginas, setTotalPaginas] = useState(1);
    const [totalResultados, setTotalResultados] = useState(0);
    const [validando, setValidando] = useState(null);

    useEffect(() => { cargar({ estado: 'Todos', pagina: 1, tamanoPagina: 50 }); }, []);

    const cargar = async (params = {}) => {
        setLoading(true);
        setErrorCarga('');
        try {
            const res = await adminService.getUsuarios(params);
            setTalentos(res.data.resultados || []);
            setPagina(res.data.pagina || 1);
            setTotalPaginas(res.data.totalPaginas || 1);
            setTotalResultados(res.data.totalResultados || 0);
        } catch (err) {
            setErrorCarga(err.response?.data?.detail || 'No fue posible cargar los talentos.');
        } finally {
            setLoading(false);
        }
    };

    const handleValidar = async (id, estado) => {
        setValidando(id);
        try {
            await adminService.validarUsuario(id, { estado });
            setTalentos(prev => prev.map(t =>
                t.id === id ? { ...t, estadoValidacion: estado } : t
            ));
        } catch (err) {
            alert(err.response?.data?.detail || err.response?.data?.title || 'Error al validar.');
        } finally {
            setValidando(null);
        }
    };

    const talentosFiltrados = talentos.filter(t => {
        const coincideBusqueda = `${t.nombreCompleto} ${t.run} ${t.email || ''}`.toLowerCase().includes(busqueda.toLowerCase());
        const coincideEstado = filtroEstado === 'Todos' || t.estadoValidacion === filtroEstado;
        return coincideBusqueda && coincideEstado;
    });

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
                                    Gestión de Talentos
                                </h1>
                                <p className="text-slate-500 text-sm mt-1">
                                    Valida y gestiona los perfiles de vecinos de Providencia.
                                </p>
                            </div>
                            <Link to="/admin/talentos/nuevo" className="inline-flex items-center gap-2 rounded-xl bg-[#287A96] px-4 py-2.5 text-sm font-bold text-white">
                                <UserPlus className="h-4 w-4" aria-hidden="true" /> Crear nuevo talento
                            </Link>
                        </div>

                        {/* Buscador y filtros */}
                        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-5 flex flex-wrap gap-3">
                            <div className="flex-1 relative min-w-48">
                                <Search className="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-slate-400" />
                                <input type="text" value={busqueda}
                                    onChange={e => setBusqueda(e.target.value)}
                                    placeholder="Buscar por nombre, RUN o correo..."
                                    className="w-full pl-10 pr-4 py-2.5 text-sm border border-slate-200
                    rounded-xl outline-none focus:border-[#4198B4]" />
                            </div>
                            <select value={filtroEstado}
                                onChange={e => {
                                    setFiltroEstado(e.target.value);
                                    cargar({ estado: e.target.value, pagina: 1, tamanoPagina: 50 });
                                }}
                                className="px-3 py-2.5 text-sm border border-slate-200 rounded-xl
                  outline-none text-slate-600 focus:border-[#4198B4]">
                                <option value="Todos">Todos los estados</option>
                                <option value="Pendiente">Pendiente</option>
                                <option value="Aprobada">Aprobada</option>
                                <option value="Rechazada">Rechazada</option>
                            </select>
                        </div>

                        {/* Tabla */}
                        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm overflow-hidden">
                            {loading ? (
                                <div className="p-8 space-y-3">
                                    {[1, 2, 3, 4, 5].map(i => (
                                        <div key={i} className="h-14 bg-slate-50 rounded-xl animate-pulse" />
                                    ))}
                                </div>
                            ) : errorCarga ? (
                                <div className="p-16 text-center space-y-3">
                                    <p className="text-red-600 text-sm">{errorCarga}</p>
                                    <button
                                        onClick={() => cargar({ estado: filtroEstado, pagina, tamanoPagina: 50 })}
                                        className="text-sm font-bold text-[#4198B4] hover:underline">
                                        Reintentar
                                    </button>
                                </div>
                            ) : talentosFiltrados.length === 0 ? (
                                <div className="p-16 text-center">
                                    <Users className="w-12 h-12 text-slate-200 mx-auto mb-4" />
                                    <p className="text-slate-400 text-sm">No hay talentos registrados.</p>
                                </div>
                            ) : (
                                <table className={`w-full ${tablaMovil}`} role="table">
                                    <thead className={cabeceraMovil}>
                                        <tr className="border-b border-slate-100">
                                            {['Usuario', 'Estado', 'Registro', 'Acciones'].map(col => (
                                                <th key={col} className="text-left px-5 py-3.5 text-xs font-black
                          uppercase tracking-wider text-slate-400">
                                                    {col}
                                                </th>
                                            ))}
                                        </tr>
                                    </thead>
                                    <tbody className={`divide-y divide-slate-50 ${cuerpoMovil}`} role="rowgroup">
                                        {talentosFiltrados.map((talento) => (
                                            <tr key={talento.id} role="row" className={`hover:bg-slate-50 transition-colors ${filaMovil}`}>
                                                <td role="cell" className={`px-5 py-4 ${celdaMovil}`}>
                                                    <div className="flex items-center gap-3">
                                                        <div className="w-9 h-9 rounded-xl flex items-center
                              justify-center text-white font-bold text-sm shrink-0"
                                                            style={{ backgroundColor: '#4198B4' }}>
                                                            {(talento.nombreCompleto || talento.email || '?').charAt(0).toUpperCase()}
                                                        </div>
                                                        <div className="max-lg:min-w-0">
                                                            <p className="text-sm font-bold text-slate-700">{talento.nombreCompleto}</p>
                                                            <p className="text-xs text-slate-400 max-lg:break-all">{talento.email || 'Sin correo'} · ID: {talento.id}</p>
                                                        </div>
                                                    </div>
                                                </td>
                                                <td role="cell" className={`px-5 py-4 ${celdaMovil}`}>
                                                    <span className={`text-xs font-bold px-2.5 py-1 rounded-full
                            ${estadoColors[talento.estadoValidacion] || 'bg-slate-100 text-slate-600'}`}>
                                                        {talento.estadoValidacion || 'Pendiente'}
                                                    </span>
                                                </td>
                                                <td role="cell" data-label="Registro" className={`px-5 py-4 ${celdaMovil} ${rotuloMovil}`}>
                                                    <p className="text-xs text-slate-500">
                                                        {formatearFechaRelativa(talento.fechaRegistro)}
                                                    </p>
                                                </td>
                                                <td role="cell" className={`px-5 py-4 ${celdaMovil}`}>
                                                    <div className="flex items-center gap-2 max-lg:flex-wrap max-lg:pt-2">
                                                        {talento.estadoValidacion === 'Pendiente' && (
                                                            <>
                                                                <button
                                                                    onClick={() => handleValidar(talento.id, 'Aprobada')}
                                                                    disabled={validando === talento.id}
                                                                    className="flex items-center gap-1 text-xs font-bold
                                    px-2.5 py-1.5 rounded-lg bg-green-100 text-green-700
                                    hover:bg-green-200 transition-colors disabled:opacity-50">
                                                                    <CheckCircle className="w-3.5 h-3.5" />
                                                                    Aprobar
                                                                </button>
                                                                {/* Rechazar exige un motivo (≥ 10 caracteres): se registra en la ficha del vecino. */}
                                                                <Link to={`/admin/talentos/${talento.id}`}
                                                                    title="El rechazo requiere un motivo; se registra en la ficha"
                                                                    className="flex items-center gap-1 text-xs font-bold
                                    px-2.5 py-1.5 rounded-lg bg-red-100 text-red-700
                                    hover:bg-red-200 transition-colors">
                                                                    <XCircle className="w-3.5 h-3.5" />
                                                                    Rechazar
                                                                </Link>
                                                            </>
                                                        )}
                                                        <Link to={`/admin/talentos/${talento.id}`}
                                                            className="flex items-center gap-1 text-xs font-bold
                                px-2.5 py-1.5 rounded-lg bg-slate-100 text-slate-600
                                hover:bg-slate-200 transition-colors">
                                                            <Eye className="w-3.5 h-3.5" />
                                                            Ver
                                                        </Link>
                                                    </div>
                                                </td>
                                            </tr>
                                        ))}
                                    </tbody>
                                </table>
                            )}
                        </div>
                        {!loading && !errorCarga && totalResultados > 50 && (
                            <div className="flex items-center justify-between text-sm text-slate-500">
                                <span>{totalResultados} talentos · Página {pagina} de {totalPaginas}</span>
                                <div className="flex items-center gap-2">
                                    <button
                                        onClick={() => cargar({ estado: filtroEstado, pagina: pagina - 1, tamanoPagina: 50 })}
                                        disabled={pagina <= 1}
                                        className="flex items-center gap-1 rounded-lg border border-slate-200 px-3 py-2 disabled:opacity-40">
                                        Anterior
                                    </button>
                                    <button
                                        onClick={() => cargar({ estado: filtroEstado, pagina: pagina + 1, tamanoPagina: 50 })}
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

export default GestionTalentos;
