// =============================================
// PROVIEMPLEA - CV CIEGO TALENTO
// archivo: src/pages/talento/CVCiego.jsx
// descripción: Muestra cómo ve la empresa el
// perfil del vecino. Sin datos personales.
// Solo experiencia, competencias y habilidades.
// =============================================

import { useState, useEffect } from 'react';
import { Link } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { perfeccionamientoService, talentoService } from '../../services/api';
import { useAuth } from '../../context/AuthContext';
import { AlertCircle, Award, Eye, Lock, Printer, CheckCircle, Briefcase, GraduationCap, Zap, Globe, Clock, Loader2 } from 'lucide-react';

const CVCiego = () => {
    const { usuario } = useAuth();
    const aprobado = usuario?.estadoValidacion === 'Aprobada';
    const [perfil, setPerfil] = useState(null);
    const [estudios, setEstudios] = useState([]);
    const [experiencias, setExperiencias] = useState([]);
    const [cursos, setCursos] = useState([]);
    const [error, setError] = useState('');
    const [perfilInexistente, setPerfilInexistente] = useState(false);
    const [loading, setLoading] = useState(true);

    useEffect(() => {
        let activo = true;
        const cargar = async () => {
            try {
                const [perfilRes, estudiosRes, experienciasRes, cursosRes] = await Promise.all([
                    talentoService.getPerfil(),
                    talentoService.getEstudios(),
                    talentoService.getExperiencias(),
                    perfeccionamientoService.getMisCursos(),
                ]);
                if (!activo) return;
                setPerfil(perfilRes.data);
                setEstudios(estudiosRes.data || []);
                setExperiencias(experienciasRes.data || []);
                setCursos(cursosRes.data || []);
            } catch (err) {
                if (!activo) return;
                setPerfilInexistente(err.response?.status === 404);
                setError(err.response?.data?.detail || 'No fue posible cargar tu CV ciego.');
            } finally {
                if (activo) setLoading(false);
            }
        };
        cargar();
        return () => {
            activo = false;
        };
    }, []);

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="flex-1 max-lg:min-w-0 max-lg:pb-20 space-y-6">

                        {/* Header */}
                        <div className="flex items-center justify-between">
                            <div>
                                <h1 className="text-2xl font-black" style={{ color: '#0F243E' }}>
                                    Mi CV Ciego
                                </h1>
                                <p className="text-slate-500 text-sm mt-1">
                                    Así te ven las empresas — sin datos personales identificables.
                                </p>
                            </div>
                            {perfil && (
                                <button
                                    onClick={() => window.print()}
                                    className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl
                  text-white text-sm font-semibold transition-opacity hover:opacity-90"
                                    style={{ backgroundColor: '#0F243E' }}>
                                    <Printer className="w-4 h-4" />
                                    Imprimir
                                </button>
                            )}
                        </div>

                        {/* Banner informativo */}
                        <div className="bg-[#0F243E] rounded-2xl p-5 flex items-start gap-4">
                            <div className="w-10 h-10 rounded-xl flex items-center justify-center shrink-0"
                                style={{ backgroundColor: 'rgba(65,152,180,0.3)' }}>
                                <Eye className="w-5 h-5" style={{ color: '#4198B4' }} />
                            </div>
                            <div>
                                <p className="font-bold text-white text-sm">¿Qué es el CV Ciego?</p>
                                <p className="text-slate-300 text-xs mt-1 leading-relaxed">
                                    Tu perfil se muestra a las empresas sin nombre, foto, edad, género ni dirección.
                                    Incluye tu resumen laboral, experiencia, formación sin institución, cursos,
                                    conocimientos e idiomas con nivel. No muestra tus datos de contacto.
                                </p>
                            </div>
                        </div>

                        {/* CV Ciego */}
                        <div className="bg-white rounded-2xl border border-slate-100 shadow-sm overflow-hidden">

                            {/* Header del CV */}
                            <div className="p-6 border-b border-slate-100"
                                style={{ background: 'linear-gradient(135deg, #0F243E, #4198B4)' }}>
                                <div className="flex items-start justify-between">
                                    <div>
                                        <div className="flex flex-wrap items-center gap-2 mb-3">
                                            <span className="bg-white/20 text-white text-xs font-black whitespace-nowrap
                        px-2.5 py-1 rounded-lg uppercase tracking-wider">
                                                CV Ciego
                                            </span>
                                            {aprobado ? (
                                                <span className="bg-green-400/20 text-green-300 text-xs font-bold px-2.5 py-1 rounded-lg whitespace-nowrap">
                                                    ✓ Verificado OMIL
                                                </span>
                                            ) : (
                                                <span className="bg-yellow-400/20 text-yellow-200 text-xs font-bold px-2.5 py-1 rounded-lg">
                                                    En revisión OMIL: aún no visible en la vitrina
                                                </span>
                                            )}
                                        </div>
                                        <p className="text-white/60 text-xs font-mono uppercase tracking-widest">
                                            Código oficial
                                        </p>
                                        <h2 className="text-2xl font-black text-white mt-1">
                                            {perfil?.codigoTalento || 'Perfil en preparación'}
                                        </h2>
                                        <p className="text-white/80 text-sm mt-1">
                                            {perfil?.carreraOcupacion || 'Perfil en construcción'}
                                        </p>
                                    </div>
                                    <div className="bg-white/10 p-3 rounded-xl border border-white/20">
                                        <Lock className="w-6 h-6 text-white/60" />
                                    </div>
                                </div>
                            </div>

                            {/* Contenido del CV */}
                            <div className="p-6 space-y-6">
                                {loading ? (
                                    <div className="flex items-center justify-center gap-3 py-12 text-sm text-slate-500">
                                        <Loader2 className="h-5 w-5 animate-spin" /> Cargando tu CV ciego…
                                    </div>
                                ) : error ? (
                                    <div role="alert" className="rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">
                                        <div className="flex items-start gap-2">
                                            <AlertCircle className="mt-0.5 h-5 w-5 shrink-0" />
                                            <span>{error}</span>
                                        </div>
                                        {perfilInexistente && (
                                            <Link to="/talento/completar-perfil" className="mt-2 inline-block font-bold underline">
                                                Completar perfil
                                            </Link>
                                        )}
                                    </div>
                                ) : (
                                    <>

                                {/* Datos ocultos */}
                                <div className="bg-slate-50 rounded-xl p-4 border border-slate-100">
                                    <p className="text-xs font-bold text-slate-400 uppercase tracking-wider mb-3">
                                        Datos protegidos — No visibles para empresas
                                    </p>
                                    <div className="flex flex-wrap gap-2">
                                        {['Nombre completo', 'RUN', 'Correo', 'Teléfono', 'Dirección', 'Renta exacta', 'Institución de estudios'].map(item => (
                                            <span key={item} className="flex items-center gap-1.5 text-xs
                        bg-red-50 text-red-600 border border-red-100 px-2.5 py-1 rounded-lg font-medium">
                                                <Lock className="w-3 h-3" />
                                                {item}
                                            </span>
                                        ))}
                                    </div>
                                </div>

                                {/* Perfil profesional */}
                                <div>
                                        <h3 className="text-sm font-black uppercase tracking-wider text-slate-400 mb-3">
                                            Perfil profesional
                                        </h3>
                                        <p className="text-slate-700 text-sm leading-relaxed">
                                            {perfil?.carreraOcupacion || 'Sin ocupación especificada.'}
                                        </p>
                                        {perfil?.resumenLaboral && (
                                            <p className="mt-3 whitespace-pre-line text-sm leading-6 text-slate-600">
                                                {perfil.resumenLaboral}
                                            </p>
                                        )}
                                        <p className="mt-1 text-sm text-slate-500">
                                            {perfil?.nivelEducacional || 'Nivel educacional no especificado'}
                                            {perfil?.anosExperiencia != null && ` · ${perfil.anosExperiencia} años de experiencia`}
                                        </p>
                                </div>

                                {/* Información profesional */}
                                <div>
                                    <h3 className="text-sm font-black uppercase tracking-wider text-slate-400 mb-3">
                                        Información profesional
                                    </h3>
                                    <div className="flex flex-wrap gap-3">
                                        <div className="flex items-center gap-2 rounded-xl border border-slate-100 bg-slate-50 px-4 py-2.5">
                                            <Clock className="h-4 w-4 text-slate-400" />
                                            <div>
                                                <p className="text-[10px] font-bold uppercase text-slate-400">Experiencia</p>
                                                <p className="text-sm font-semibold text-slate-700">
                                                    {perfil?.anosExperiencia ?? 'No especificados'}{perfil?.anosExperiencia != null ? ' años' : ''}
                                                </p>
                                            </div>
                                        </div>
                                        {perfil?.idiomas?.map((idioma, indice) => (
                                            <div key={`${idioma.nombre}-${indice}`} className="flex items-center gap-2 rounded-xl border border-slate-100 bg-slate-50 px-4 py-2.5">
                                                <Globe className="h-4 w-4 text-slate-400" />
                                                <div>
                                                    <p className="text-[10px] font-bold uppercase text-slate-400">Idioma</p>
                                                    <p className="text-sm font-semibold text-slate-700">
                                                        {idioma.nombre} · {idioma.nivel || 'Nivel no informado'}
                                                    </p>
                                                </div>
                                            </div>
                                        ))}
                                    </div>
                                </div>

                                {/* Educación */}
                                <div>
                                    <h3 className="text-sm font-black uppercase tracking-wider text-slate-400 mb-3
                    flex items-center gap-2">
                                        <GraduationCap className="w-4 h-4" />
                                        Formación académica
                                    </h3>
                                    {estudios.length > 0 ? (
                                        <div className="space-y-3">
                                            {estudios.map((edu) => (
                                                <div key={edu.id} className="flex items-start gap-3 p-4
                          bg-slate-50 rounded-xl border border-slate-100">
                                                    <div className="w-8 h-8 rounded-lg flex items-center justify-center shrink-0"
                                                        style={{ backgroundColor: '#4198B4' }}>
                                                        <GraduationCap className="w-4 h-4 text-white" />
                                                    </div>
                                                    <div>
                                                        <p className="font-bold text-sm text-slate-800">{edu.nivelEducacional}</p>
                                                        {['Técnica', 'Universitaria'].includes(edu.nivelEducacional) && edu.titulo && (
                                                            <p className="text-sm text-slate-600">{edu.titulo}</p>
                                                        )}
                                                        <p className="mt-1 text-xs text-slate-400">
                                                            {edu.enCurso ? 'En curso' : edu.fechaTermino?.slice(0, 4) || 'Año de egreso no informado'}
                                                        </p>
                                                    </div>
                                                </div>
                                            ))}
                                        </div>
                                    ) : (
                                        <p className="text-sm text-slate-400 italic">Sin información educacional registrada.</p>
                                    )}
                                </div>

                                {/* Experiencia */}
                                <div>
                                    <h3 className="text-sm font-black uppercase tracking-wider text-slate-400 mb-3
                    flex items-center gap-2">
                                        <Briefcase className="w-4 h-4" />
                                        Experiencia laboral
                                    </h3>
                                    {experiencias.length > 0 ? (
                                        <div className="space-y-3">
                                            {experiencias.map((lab) => (
                                                <div key={lab.id} className="p-4 bg-slate-50 rounded-xl border border-slate-100">
                                                    <div className="flex items-start justify-between">
                                                        <div>
                                                            <p className="text-sm text-slate-600">{lab.empresa}</p>
                                                            <p className="font-bold text-sm text-slate-800">{lab.cargo}</p>
                                                        </div>
                                                        {lab.fechaInicio && (
                                                            <p className="text-xs text-slate-400">
                                                                {lab.fechaInicio.slice(0, 4)} — {lab.actualmenteTrabajando ? 'Actualidad' : lab.fechaTermino?.slice(0, 4) || 'Sin fecha de término'}
                                                            </p>
                                                        )}
                                                    </div>
                                                    {lab.descripcion && (
                                                        <p className="mt-3 whitespace-pre-line text-sm leading-6 text-slate-600">
                                                            {lab.descripcion}
                                                        </p>
                                                    )}
                                                </div>
                                            ))}
                                        </div>
                                    ) : (
                                        <p className="text-sm text-slate-400 italic">Sin experiencia laboral registrada.</p>
                                    )}
                                </div>

                                {/* Competencias */}
                                <div>
                                    <h3 className="text-sm font-black uppercase tracking-wider text-slate-400 mb-3
                    flex items-center gap-2">
                                        <Zap className="w-4 h-4" />
                                        Competencias técnicas
                                    </h3>
                                    {perfil?.competencias?.length > 0 ? (
                                        <div className="flex flex-wrap gap-2">
                                            {perfil.competencias.map((comp, idx) => (
                                                <span key={idx} className="flex items-center gap-1.5 text-xs font-semibold
                          px-3 py-1.5 rounded-xl border"
                                                    style={{ backgroundColor: '#4198B4/10', borderColor: '#4198B4/30', color: '#0F243E' }}>
                                                    <CheckCircle className="w-3 h-3" style={{ color: '#4198B4' }} />
                                                    {comp.nombre || comp}
                                                </span>
                                            ))}
                                        </div>
                                    ) : (
                                        <p className="text-sm text-slate-400 italic">Sin competencias registradas.</p>
                                    )}
                                </div>

                                {/* Cursos complementarios */}
                                <div>
                                    <h3 className="mb-3 flex items-center gap-2 text-sm font-black uppercase tracking-wider text-slate-400">
                                        <Award className="h-4 w-4" />
                                        Cursos complementarios
                                    </h3>
                                    {cursos.length > 0 ? (
                                        <ul className="space-y-2">
                                            {cursos.map(curso => (
                                                <li key={curso.id} className="rounded-xl border border-slate-100 bg-slate-50 p-4">
                                                    <p className="text-sm font-bold text-slate-800">{curso.nombre}</p>
                                                    <p className="mt-1 text-xs text-slate-500">{curso.anioObtencion}</p>
                                                </li>
                                            ))}
                                        </ul>
                                    ) : (
                                        <p className="text-sm italic text-slate-400">Sin cursos complementarios registrados.</p>
                                    )}
                                </div>

                                {perfil?.discapacidadLey21015 === true && (
                                    <div className="rounded-xl border border-purple-200 bg-purple-50 p-4 text-sm text-purple-800">
                                        Indicador de inclusión laboral Ley 21.015
                                    </div>
                                )}

                                {/* Nota privacidad */}
                                <div className="bg-indigo-50 border border-indigo-100 rounded-xl p-4
                  flex items-start gap-3">
                                    <Lock className="w-4 h-4 text-indigo-500 shrink-0 mt-0.5" />
                                    <p className="text-xs text-indigo-700 leading-relaxed">
                                        <strong>Privacidad:</strong> El CV ciego no incluye tu nombre, correo ni teléfono.
                                        La OMIL solo puede entregarlos a una empresa a la que te derive, si lo autorizas.
                                    </p>
                                </div>
                                    </>
                                )}
                            </div>
                        </div>
                    </main>
                </div>
            </div>
        </div>
    );
};

export default CVCiego;
