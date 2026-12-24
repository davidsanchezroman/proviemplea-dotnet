// =============================================
// PROVIEMPLEA - PERFIL TALENTO
// archivo: src/pages/talento/PerfilTalento.jsx
// descripción: Vista del perfil laboral del vecino, sus
// antecedentes (estudios y experiencias) y el progreso de
// completitud. Datos: GET /api/vecinos/me/perfil, /estudios y
// /experiencias, más el estado de validación de la sesión.
// =============================================

import { useState, useEffect } from 'react';
import { Link } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import AvisoColocado from '../../components/talento/AvisoColocado';
import DatosPersonalesForm from '../../components/privacy/DatosPersonalesForm';
import { talentoService } from '../../services/api';
import { useAuth } from '../../context/AuthContext';
import {
    User, GraduationCap, Briefcase, Zap,
    Settings, Edit, CheckCircle, Clock,
    Upload, Eye, AlertTriangle, AlertCircle, Loader2
} from 'lucide-react';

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
    // Un rechazado no inicia sesión, pero un token emitido antes del rechazo sigue vigente hasta vencer.
    Rechazada: {
        texto: 'Cuenta rechazada por la OMIL',
        clase: 'bg-red-100 text-red-800 border-red-200',
        icono: AlertCircle,
        comprobante: 'Rechazado: puedes subir uno nuevo desde el inicio de sesión',
    },
};

// Un estado desconocido se muestra tal cual, en vez de hacerlo pasar por Pendiente.
const estadoDe = (valor) => ESTADOS[valor] ?? {
    texto: valor ? `Estado de la cuenta: ${valor}` : 'Estado de la cuenta no disponible',
    clase: 'bg-slate-100 text-slate-700 border-slate-200',
    icono: AlertCircle,
    comprobante: 'Consulta su estado con la OMIL',
};

const PerfilTalento = () => {
    const { usuario } = useAuth();
    const [perfil, setPerfil] = useState(null);
    const [estudios, setEstudios] = useState([]);
    const [experiencias, setExperiencias] = useState([]);
    const [error, setError] = useState('');
    const [loading, setLoading] = useState(true);

    useEffect(() => {
        let activo = true;
        const cargar = async () => {
            try {
                const perfilRes = await talentoService.getPerfil();
                const [estudiosRes, experienciasRes] = await Promise.all([
                    talentoService.getEstudios(),
                    talentoService.getExperiencias(),
                ]);
                if (!activo) return;
                setPerfil(perfilRes.data);
                setEstudios(estudiosRes.data || []);
                setExperiencias(experienciasRes.data || []);
            } catch (err) {
                if (!activo) return;
                if (err.response?.status !== 404) {
                    setError(err.response?.data?.detail || 'No fue posible cargar el perfil y sus antecedentes.');
                }
            } finally {
                if (activo) setLoading(false);
            }
        };
        cargar();
        return () => {
            activo = false;
        };
    }, []);

    // Completitud: los datos que alimentan el CV ciego (la Ley 21.015 es opcional).
    const criterios = perfil ? [
        Boolean(perfil.carreraOcupacion),
        Boolean(perfil.nivelEducacional),
        perfil.pretensionRenta != null,
        perfil.competencias?.length > 0,
        perfil.idiomas?.length > 0,
        estudios.length > 0,
        experiencias.length > 0,
    ] : [];
    const completitud = criterios.length ? Math.round(100 * criterios.filter(Boolean).length / criterios.length) : 0;
    const estado = estadoDe(usuario?.estadoValidacion);
    const IconoEstado = estado.icono;

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="flex-1 max-lg:min-w-0 max-lg:pb-20 space-y-6">

                        {/* Header */}
                        <div className="flex items-center justify-between max-sm:flex-col max-sm:items-start max-sm:gap-3">
                            <div>
                                <h1 className="text-2xl font-black" style={{ color: '#0F243E' }}>
                                    Mi Perfil
                                </h1>
                                <p className="text-slate-500 text-sm mt-1">
                                    Gestiona tu información laboral y personal.
                                </p>
                            </div>
                            <div className="flex gap-3">
                                <Link to="/talento/cv-ciego"
                                    className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl
                    text-sm font-semibold border-2 transition-all hover:bg-slate-50"
                                    style={{ borderColor: '#4198B4', color: '#4198B4' }}>
                                    <Eye className="w-4 h-4" />
                                    Ver CV Ciego
                                </Link>
                                <Link to="/talento/completar-perfil"
                                    className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl
                    text-white text-sm font-semibold transition-opacity hover:opacity-90"
                                    style={{ backgroundColor: '#4198B4' }}>
                                    <Edit className="w-4 h-4" />
                                    Editar perfil
                                </Link>
                            </div>
                        </div>

                        <AvisoColocado />

                        {/* Card usuario + completitud */}
                        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
                            <div className="flex items-start gap-5">

                                {/* Avatar */}
                                <div className="w-16 h-16 rounded-2xl flex items-center justify-center
                  text-white font-black text-2xl shrink-0"
                                    style={{ backgroundColor: '#4198B4' }}>
                                    {perfil?.codigoTalento?.charAt(0) || 'P'}
                                </div>

                                {/* Info usuario */}
                                <div className="flex-1">
                                    <div className="flex items-start justify-between gap-4">
                                        <div>
                                            <h2 className="text-lg font-black" style={{ color: '#0F243E' }}>
                                                {perfil?.carreraOcupacion || 'Vecino/a de Providencia'}
                                            </h2>
                                            <p className="text-sm text-slate-500">
                                                {perfil ? <>Código de talento <span className="whitespace-nowrap">{perfil.codigoTalento}</span></> : 'Aún sin perfil laboral'}
                                            </p>
                                            <span className={`inline-flex items-center gap-1.5 mt-2 text-xs font-bold px-2.5 py-1 rounded-full border ${estado.clase}`}>
                                                <IconoEstado className="w-3 h-3" />
                                                {estado.texto}
                                            </span>
                                        </div>

                                    </div>

                                    {/* Barra de completitud */}
                                    <div className="mt-4">
                                        <div className="flex items-center justify-between mb-1.5">
                                            <p className="text-xs font-semibold text-slate-600">
                                                Completitud del perfil
                                            </p>
                                            <p className="text-xs font-black" style={{ color: '#4198B4' }}>
                                                {completitud}%
                                            </p>
                                        </div>
                                        <div className="w-full h-2 bg-slate-100 rounded-full overflow-hidden">
                                            <div className="h-full rounded-full transition-all duration-500"
                                                style={{
                                                    width: `${completitud}%`,
                                                    backgroundColor: completitud >= 80 ? '#22C55E' : completitud >= 50 ? '#4198B4' : '#F59E0B'
                                                }} />
                                        </div>
                                        {completitud < 100 && (
                                            <p className="text-xs text-slate-400 mt-1.5">
                                                Completa tu perfil para aumentar tu visibilidad en la vitrina.
                                            </p>
                                        )}
                                    </div>
                                </div>
                            </div>
                        </div>

                        {loading && (
                            <div className="flex items-center gap-3 rounded-xl border border-slate-200 bg-white p-4 text-sm text-slate-500">
                                <Loader2 className="h-4 w-4 animate-spin" /> Cargando perfil y antecedentes…
                            </div>
                        )}
                        {error && (
                            <div role="alert" className="flex items-start gap-3 rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">
                                <AlertCircle className="mt-0.5 h-5 w-5 shrink-0" /> {error}
                            </div>
                        )}
                        <DatosPersonalesForm />
                        {!loading && !error && !perfil && (
                            <div className="rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900">
                                Aún no has creado tu perfil profesional.{' '}
                                <Link to="/talento/completar-perfil" className="font-bold underline">Completar perfil</Link>
                            </div>
                        )}

                        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">

                            {/* Resumen */}
                            <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
                                <div className="flex items-center justify-between mb-4">
                                    <h3 className="font-bold text-sm flex items-center gap-2"
                                        style={{ color: '#0F243E' }}>
                                        <User className="w-4 h-4" style={{ color: '#4198B4' }} />
                                        Resumen profesional
                                    </h3>
                                    <Link to="/talento/completar-perfil"
                                        className="text-xs font-semibold hover:underline"
                                        style={{ color: '#4198B4' }}>
                                        Editar
                                    </Link>
                                </div>
                                <div className="space-y-2 text-sm text-slate-600">
                                    <p><span className="font-semibold text-slate-500">Ocupación:</span> {perfil?.carreraOcupacion || 'Sin especificar'}</p>
                                    <p><span className="font-semibold text-slate-500">Años de experiencia:</span> {perfil?.anosExperiencia ?? 'Sin especificar'}</p>
                                    <p><span className="font-semibold text-slate-500">Pretensión de renta:</span> {perfil?.pretensionRenta != null ? `$${Number(perfil.pretensionRenta).toLocaleString('es-CL')} CLP` : 'Sin especificar'}</p>
                                    <p className="text-xs text-slate-400">Las empresas solo ven un rango de renta, nunca el monto exacto.</p>
                                    {perfil?.resumenLaboral && (
                                        <p className="whitespace-pre-line leading-6">
                                            <span className="font-semibold text-slate-500">Resumen:</span> {perfil.resumenLaboral}
                                        </p>
                                    )}
                                </div>
                            </div>

                            {/* Preferencias */}
                            <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
                                <div className="flex items-center justify-between mb-4">
                                    <h3 className="font-bold text-sm flex items-center gap-2"
                                        style={{ color: '#0F243E' }}>
                                        <Settings className="w-4 h-4" style={{ color: '#4198B4' }} />
                                        Preferencias laborales
                                    </h3>
                                    <Link to="/talento/completar-perfil"
                                        className="text-xs font-semibold hover:underline"
                                        style={{ color: '#4198B4' }}>
                                        Editar
                                    </Link>
                                </div>
                                <div className="space-y-3">
                                    {[
                                        { label: 'Nivel educacional', valor: perfil?.nivelEducacional },
                                        {
                                            label: 'Idiomas',
                                            valor: perfil?.idiomas?.map(idioma =>
                                                `${idioma.nombre} (${idioma.nivel || 'nivel no informado'})`
                                            ).join(', '),
                                        },
                                    ].map(({ label, valor }) => (
                                        <div key={label} className="flex items-center justify-between
                      py-2 border-b border-slate-50">
                                            <p className="text-xs font-semibold text-slate-500">{label}</p>
                                            <p className="text-sm font-semibold capitalize"
                                                style={{ color: valor ? '#0F243E' : '#cbd5e1' }}>
                                                {valor || 'No especificado'}
                                            </p>
                                        </div>
                                    ))}
                                    {perfil?.discapacidadLey21015 && (
                                        <div className="bg-purple-50 border border-purple-100 rounded-xl p-3">
                                            <p className="text-xs font-bold text-purple-700">
                                                Inclusión laboral Ley 21.015 declarada
                                            </p>
                                        </div>
                                    )}
                                </div>
                            </div>

                            {/* Educación */}
                            <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
                                <div className="flex items-center justify-between mb-4">
                                    <h3 className="font-bold text-sm flex items-center gap-2"
                                        style={{ color: '#0F243E' }}>
                                        <GraduationCap className="w-4 h-4" style={{ color: '#4198B4' }} />
                                        Educación
                                    </h3>
                                    <Link to="/talento/antecedentes"
                                        className="text-xs font-semibold hover:underline"
                                        style={{ color: '#4198B4' }}>
                                        Gestionar
                                    </Link>
                                </div>
                                {estudios.length > 0 ? (
                                    <div className="space-y-3">
                                        {estudios.map((edu) => (
                                            <div key={edu.id} className="flex items-start gap-3 p-3
                        bg-slate-50 rounded-xl">
                                                <div className="w-8 h-8 rounded-lg flex items-center
                          justify-center shrink-0"
                                                    style={{ backgroundColor: '#4198B4' }}>
                                                    <GraduationCap className="w-4 h-4 text-white" />
                                                </div>
                                                <div>
                                                    <p className="font-bold text-xs text-slate-800">
                                                        {edu.nivelEducacional}
                                                    </p>
                                                    <p className="text-xs text-slate-600">{edu.titulo}</p>
                                                    <p className="text-xs text-slate-400">{edu.institucion}</p>
                                                    <p className="mt-1 text-xs text-slate-400">
                                                        {edu.fechaInicio} — {edu.enCurso ? 'En curso' : edu.fechaTermino || 'Sin fecha de término'}
                                                    </p>
                                                </div>
                                            </div>
                                        ))}
                                    </div>
                                ) : (
                                    <div className="text-center py-6">
                                        <p className="text-sm text-slate-400">Sin educación agregada.</p>
                                        <Link to="/talento/antecedentes"
                                            className="text-xs font-semibold mt-2 inline-block hover:underline"
                                            style={{ color: '#4198B4' }}>
                                            + Agregar educación
                                        </Link>
                                    </div>
                                )}
                            </div>

                            {/* Experiencia */}
                            <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
                                <div className="flex items-center justify-between mb-4">
                                    <h3 className="font-bold text-sm flex items-center gap-2"
                                        style={{ color: '#0F243E' }}>
                                        <Briefcase className="w-4 h-4" style={{ color: '#4198B4' }} />
                                        Experiencia laboral
                                    </h3>
                                    <Link to="/talento/antecedentes"
                                        className="text-xs font-semibold hover:underline"
                                        style={{ color: '#4198B4' }}>
                                        Gestionar
                                    </Link>
                                </div>
                                {experiencias.length > 0 ? (
                                    <div className="space-y-3">
                                        {experiencias.map((lab) => (
                                            <div key={lab.id} className="p-3 bg-slate-50 rounded-xl">
                                                <p className="font-bold text-xs text-slate-800">{lab.cargo}</p>
                                                <p className="text-xs text-slate-600">{lab.empresa}</p>
                                                {lab.fechaInicio && (
                                                    <p className="text-xs text-slate-400 mt-0.5 flex items-center gap-1">
                                                        <Clock className="w-3 h-3" />
                                                        {lab.fechaInicio} — {lab.actualmenteTrabajando ? 'Actualidad' : lab.fechaTermino || 'Sin fecha de término'}
                                                    </p>
                                                )}
                                                {lab.descripcion && <p className="mt-2 text-xs leading-relaxed text-slate-500">{lab.descripcion}</p>}
                                            </div>
                                        ))}
                                    </div>
                                ) : (
                                    <div className="text-center py-6">
                                        <p className="text-sm text-slate-400">Sin experiencia agregada.</p>
                                        <Link to="/talento/antecedentes"
                                            className="text-xs font-semibold mt-2 inline-block hover:underline"
                                            style={{ color: '#4198B4' }}>
                                            + Agregar experiencia
                                        </Link>
                                    </div>
                                )}
                            </div>
                        </div>

                        {/* Competencias */}
                        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
                            <div className="flex items-center justify-between mb-4">
                                <h3 className="font-bold text-sm flex items-center gap-2"
                                    style={{ color: '#0F243E' }}>
                                    <Zap className="w-4 h-4" style={{ color: '#4198B4' }} />
                                    Competencias técnicas
                                </h3>
                                <Link to="/talento/completar-perfil"
                                    className="text-xs font-semibold hover:underline"
                                    style={{ color: '#4198B4' }}>
                                    Editar
                                </Link>
                            </div>
                            {perfil?.competencias?.length > 0 ? (
                                <div className="flex flex-wrap gap-2">
                                    {perfil.competencias.map((comp, idx) => (
                                        <span key={idx} className="flex items-center gap-1.5 text-xs
                      font-semibold px-3 py-1.5 rounded-xl border"
                                            style={{ backgroundColor: '#4198B4/10', borderColor: '#4198B4/30', color: '#0F243E' }}>
                                            <CheckCircle className="w-3 h-3" style={{ color: '#4198B4' }} />
                                            {comp.nombre || comp}
                                        </span>
                                    ))}
                                </div>
                            ) : (
                                <div className="text-center py-6">
                                    <p className="text-sm text-slate-400">Sin competencias agregadas.</p>
                                    <Link to="/talento/completar-perfil"
                                        className="text-xs font-semibold mt-2 inline-block hover:underline"
                                        style={{ color: '#4198B4' }}>
                                        + Agregar competencias
                                    </Link>
                                </div>
                            )}
                        </div>

                        {/* Comprobante: se adjunta al registrarse; la OMIL lo revisa. */}
                        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm p-6">
                            <h3 className="font-bold text-sm flex items-center gap-2 mb-4" style={{ color: '#0F243E' }}>
                                <Upload className="w-4 h-4" style={{ color: '#4198B4' }} />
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