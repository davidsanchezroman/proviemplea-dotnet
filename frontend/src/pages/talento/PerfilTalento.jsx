// =============================================
// PROVIEMPLEA - PERFIL TALENTO
// archivo: src/pages/talento/PerfilTalento.jsx
// descripción: Vista del perfil laboral del vecino
// y el progreso de completitud.
// Datos: GET /api/vecinos/me/perfil (perfil laboral) y el
// estado de validación de la sesión. No muestra datos personales:
// la API no los expone en el contrato del perfil.
// =============================================

import { useState, useEffect } from 'react';
import { Link } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { talentoService } from '../../services/api';
import { useAuth } from '../../context/AuthContext';
import {
    User, GraduationCap, Briefcase, Zap, Globe,
    Edit, CheckCircle, Upload, Eye, AlertTriangle, Loader2
} from 'lucide-react';

const formatoCLP = (valor) => `$${Number(valor).toLocaleString('es-CL')}`;

const ESTADOS = {
    Aprobada: {
        texto: 'Cuenta validada por la OMIL',
        clase: 'bg-green-100 text-green-800 border-green-200',
        icono: CheckCircle,
        comprobante: 'Validado por la OMIL',
    },
    Pendiente: {
        texto: 'Pendiente de validación',
        clase: 'bg-yellow-100 text-yellow-800 border-yellow-200',
        icono: AlertTriangle,
        comprobante: 'En revisión por la OMIL',
    },
};

const Seccion = ({ icono: Icono, titulo, children }) => (
    <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
        <div className="flex items-center justify-between mb-4">
            <h3 className="font-bold text-sm flex items-center gap-2" style={{ color: '#0F243E' }}>
                <Icono className="w-4 h-4" style={{ color: '#4D9FC1' }} />
                {titulo}
            </h3>
            <Link to="/talento/completar-perfil" className="text-xs font-semibold hover:underline" style={{ color: '#4D9FC1' }}>
                Editar
            </Link>
        </div>
        {children}
    </div>
);

const Etiquetas = ({ items, vacio }) => (
    items?.length > 0 ? (
        <div className="flex flex-wrap gap-2">
            {items.map(item => (
                <span key={item} className="flex items-center gap-1.5 text-xs font-semibold px-3 py-1.5 rounded-xl border border-slate-200 text-[#0F243E]">
                    <CheckCircle className="w-3 h-3" style={{ color: '#4D9FC1' }} />
                    {item}
                </span>
            ))}
        </div>
    ) : <p className="text-sm text-slate-400">{vacio}</p>
);

const PerfilTalento = () => {
    const { usuario } = useAuth();
    const [perfil, setPerfil] = useState(null);
    const [loading, setLoading] = useState(true);

    useEffect(() => {
        const cargar = async () => {
            try {
                const res = await talentoService.getPerfil();
                setPerfil(res.data);
            } catch {
                // 404: el vecino todavía no crea su perfil.
                setPerfil(null);
            } finally {
                setLoading(false);
            }
        };
        cargar();
    }, []);

    // Completitud: los cinco datos que alimentan el CV ciego (la Ley 21.015 es opcional).
    const criterios = perfil ? [
        Boolean(perfil.carreraOcupacion),
        Boolean(perfil.nivelEducacional),
        perfil.pretensionRenta != null,
        perfil.competencias?.length > 0,
        perfil.idiomas?.length > 0,
    ] : [];
    const completitud = criterios.length ? Math.round(100 * criterios.filter(Boolean).length / criterios.length) : 0;
    const estado = ESTADOS[usuario?.estadoValidacion] ?? ESTADOS.Pendiente;
    const IconoEstado = estado.icono;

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
                                <h1 className="text-2xl font-black" style={{ color: '#0F243E' }}>Mi Perfil</h1>
                                <p className="text-slate-500 text-sm mt-1">Tu información laboral y el estado de tu cuenta.</p>
                            </div>
                            <div className="flex gap-3">
                                <Link to="/talento/cv-ciego"
                                    className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl text-sm font-semibold border-2 transition-all hover:bg-slate-50"
                                    style={{ borderColor: '#4D9FC1', color: '#4D9FC1' }}>
                                    <Eye className="w-4 h-4" />
                                    Ver CV Ciego
                                </Link>
                                <Link to="/talento/completar-perfil"
                                    className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl text-white text-sm font-semibold transition-opacity hover:opacity-90"
                                    style={{ backgroundColor: '#4D9FC1' }}>
                                    <Edit className="w-4 h-4" />
                                    Editar perfil
                                </Link>
                            </div>
                        </div>

                        {/* Cuenta + completitud */}
                        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
                            <div className="flex items-start gap-5">
                                <div className="w-16 h-16 rounded-2xl flex items-center justify-center text-white shrink-0"
                                    style={{ backgroundColor: '#4D9FC1' }}>
                                    <User className="w-8 h-8" />
                                </div>
                                <div className="flex-1">
                                    <h2 className="text-lg font-black" style={{ color: '#0F243E' }}>
                                        {perfil?.carreraOcupacion || 'Vecino/a de Providencia'}
                                    </h2>
                                    <p className="text-sm text-slate-500">
                                        {perfil ? `Código de talento ${perfil.codigoTalento}` : 'Aún sin perfil laboral'}
                                    </p>
                                    <span className={`inline-flex items-center gap-1.5 mt-2 text-xs font-bold px-2.5 py-1 rounded-full border ${estado.clase}`}>
                                        <IconoEstado className="w-3 h-3" />
                                        {estado.texto}
                                    </span>

                                    <div className="mt-4">
                                        <div className="flex items-center justify-between mb-1.5">
                                            <p className="text-xs font-semibold text-slate-600">Completitud del perfil</p>
                                            <p className="text-xs font-black" style={{ color: '#4D9FC1' }}>{completitud}%</p>
                                        </div>
                                        <div className="w-full h-2 bg-slate-100 rounded-full overflow-hidden">
                                            <div className="h-full rounded-full transition-all duration-500"
                                                style={{
                                                    width: `${completitud}%`,
                                                    backgroundColor: completitud >= 80 ? '#22C55E' : completitud >= 50 ? '#4D9FC1' : '#F59E0B',
                                                }} />
                                        </div>
                                        {completitud < 100 && (
                                            <p className="text-xs text-slate-400 mt-1.5">Completa tu perfil para aumentar tu visibilidad en la vitrina.</p>
                                        )}
                                    </div>
                                </div>
                            </div>
                        </div>

                        {loading ? (
                            <div className="flex items-center justify-center h-32">
                                <Loader2 className="w-8 h-8 animate-spin text-[#4D9FC1]" />
                            </div>
                        ) : !perfil ? (
                            <div className="bg-white rounded-2xl border border-slate-100 p-8 text-center space-y-3">
                                <p className="font-bold text-[#0F243E]">Aún no tienes un perfil laboral.</p>
                                <Link to="/talento/completar-perfil" className="inline-block px-4 py-2 rounded-xl bg-[#4D9FC1] text-white text-sm font-bold">
                                    Completar perfil
                                </Link>
                            </div>
                        ) : (
                            <>
                                <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
                                    <Seccion icono={GraduationCap} titulo="Formación y experiencia">
                                        <div className="space-y-3">
                                            {[
                                                { label: 'Carrera u ocupación', valor: perfil.carreraOcupacion },
                                                { label: 'Nivel educacional', valor: perfil.nivelEducacional },
                                                { label: 'Años de experiencia', valor: `${perfil.anosExperiencia}` },
                                            ].map(({ label, valor }) => (
                                                <div key={label} className="flex items-center justify-between py-2 border-b border-slate-50">
                                                    <p className="text-xs font-semibold text-slate-500">{label}</p>
                                                    <p className="text-sm font-semibold text-[#0F243E]">{valor}</p>
                                                </div>
                                            ))}
                                        </div>
                                    </Seccion>

                                    <Seccion icono={Briefcase} titulo="Preferencias">
                                        <div className="space-y-3">
                                            <div className="flex items-center justify-between py-2 border-b border-slate-50">
                                                <p className="text-xs font-semibold text-slate-500">Pretensión de renta</p>
                                                <p className="text-sm font-semibold text-[#0F243E]">
                                                    {perfil.pretensionRenta != null ? formatoCLP(perfil.pretensionRenta) : 'No informada'}
                                                </p>
                                            </div>
                                            <p className="text-xs text-slate-400">Las empresas solo ven un rango, nunca el monto exacto.</p>
                                            {perfil.discapacidadLey21015 && (
                                                <div className="bg-purple-50 border border-purple-100 rounded-xl p-3">
                                                    <p className="text-xs font-bold text-purple-700">✓ Marca de inclusión laboral Ley 21.015</p>
                                                </div>
                                            )}
                                        </div>
                                    </Seccion>
                                </div>

                                <Seccion icono={Zap} titulo="Competencias técnicas">
                                    <Etiquetas items={perfil.competencias} vacio="Sin competencias agregadas." />
                                </Seccion>

                                <Seccion icono={Globe} titulo="Idiomas">
                                    <Etiquetas items={perfil.idiomas} vacio="Sin idiomas agregados." />
                                </Seccion>
                            </>
                        )}

                        {/* Comprobante: se adjunta al registrarse; la OMIL lo revisa. */}
                        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
                            <h3 className="font-bold text-sm flex items-center gap-2 mb-4" style={{ color: '#0F243E' }}>
                                <Upload className="w-4 h-4" style={{ color: '#4D9FC1' }} />
                                Comprobante de residencia
                            </h3>
                            <div className="flex items-center gap-3 p-3 bg-slate-50 rounded-xl border border-slate-100">
                                <IconoEstado className="w-4 h-4 text-slate-500" />
                                <div>
                                    <p className="text-xs font-bold text-slate-700">Adjuntado al registrarte</p>
                                    <p className="text-xs text-slate-500">{estado.comprobante}</p>
                                </div>
                            </div>
                        </div>

                    </main>
                </div>
            </div>
        </div>
    );
};

export default PerfilTalento;
