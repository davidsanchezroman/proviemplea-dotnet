// =============================================
// PROVIEMPLEA - CV CIEGO TALENTO
// archivo: src/pages/talento/CVCiego.jsx
// descripción: Muestra cómo ve la empresa el
// perfil del vecino. Sin datos personales.
// Solo experiencia, competencias y habilidades.
// Datos: GET /api/vecinos/me/perfil (mismo código TAL que la vitrina).
// =============================================

import { useState, useEffect } from 'react';
import { Link } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { useAuth } from '../../context/AuthContext';
import { talentoService } from '../../services/api';
import { Eye, Lock, Printer, CheckCircle, Briefcase, GraduationCap, Zap, Globe, Loader2 } from 'lucide-react';

const formatoCLP = (valor) => `$${Number(valor).toLocaleString('es-CL')}`;

const CVCiego = () => {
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

    const aprobado = usuario?.estadoValidacion === 'Aprobada';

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
                                style={{ backgroundColor: 'rgba(77,159,193,0.3)' }}>
                                <Eye className="w-5 h-5" style={{ color: '#4D9FC1' }} />
                            </div>
                            <div>
                                <p className="font-bold text-white text-sm">¿Qué es el CV Ciego?</p>
                                <p className="text-slate-300 text-xs mt-1 leading-relaxed">
                                    Tu perfil se muestra a las empresas sin nombre, RUN, correo, teléfono ni dirección.
                                    Solo ven tus competencias, experiencia y un rango de renta. Esto elimina sesgos
                                    inconscientes en el proceso de selección.
                                </p>
                            </div>
                        </div>

                        {loading ? (
                            <div className="flex items-center justify-center h-48">
                                <Loader2 className="w-8 h-8 animate-spin text-[#4D9FC1]" />
                            </div>
                        ) : !perfil ? (
                            <div className="bg-white rounded-2xl border border-slate-100 p-8 text-center space-y-3">
                                <p className="font-bold text-[#0F243E]">Aún no tienes un perfil laboral.</p>
                                <p className="text-sm text-slate-500">Complétalo para obtener tu código de talento y aparecer en la vitrina.</p>
                                <Link to="/talento/completar-perfil"
                                    className="inline-block px-4 py-2 rounded-xl bg-[#4D9FC1] text-white text-sm font-bold">
                                    Completar perfil
                                </Link>
                            </div>
                        ) : (
                            <div className="bg-white rounded-2xl border border-slate-100 shadow-sm overflow-hidden">

                                {/* Header del CV */}
                                <div className="p-6 border-b border-slate-100"
                                    style={{ background: 'linear-gradient(135deg, #0F243E, #4D9FC1)' }}>
                                    <div className="flex items-start justify-between">
                                        <div>
                                            <div className="flex items-center gap-2 mb-3">
                                                <span className="bg-white/20 text-white text-xs font-black
                        px-2.5 py-1 rounded-lg uppercase tracking-wider">
                                                    CV Ciego
                                                </span>
                                                {aprobado ? (
                                                    <span className="bg-green-400/20 text-green-300 text-xs font-bold px-2.5 py-1 rounded-lg">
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
                                                {perfil.codigoTalento}
                                            </h2>
                                            <p className="text-white/80 text-sm mt-1">
                                                {perfil.carreraOcupacion}
                                            </p>
                                        </div>
                                        <div className="bg-white/10 p-3 rounded-xl border border-white/20">
                                            <Lock className="w-6 h-6 text-white/60" />
                                        </div>
                                    </div>
                                </div>

                                {/* Contenido del CV */}
                                <div className="p-6 space-y-6">

                                    {/* Datos ocultos */}
                                    <div className="bg-slate-50 rounded-xl p-4 border border-slate-100">
                                        <p className="text-xs font-bold text-slate-400 uppercase tracking-wider mb-3">
                                            Datos protegidos — No visibles para empresas
                                        </p>
                                        <div className="flex flex-wrap gap-2">
                                            {['Nombre completo', 'RUN', 'Correo', 'Teléfono', 'Dirección', 'Renta exacta'].map(item => (
                                                <span key={item} className="flex items-center gap-1.5 text-xs
                        bg-red-50 text-red-600 border border-red-100 px-2.5 py-1 rounded-lg font-medium">
                                                    <Lock className="w-3 h-3" />
                                                    {item}
                                                </span>
                                            ))}
                                        </div>
                                    </div>

                                    {/* Formación y experiencia */}
                                    <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
                                        {[
                                            { icon: GraduationCap, titulo: 'Educación', valor: perfil.nivelEducacional },
                                            { icon: Briefcase, titulo: 'Experiencia', valor: `${perfil.anosExperiencia} años` },
                                            {
                                                icon: Lock, titulo: 'Pretensión de renta',
                                                valor: perfil.pretensionRenta ? formatoCLP(perfil.pretensionRenta) : 'No informada',
                                                nota: 'Las empresas ven solo un rango',
                                            },
                                        ].map(({ icon: Icon, titulo, valor, nota }) => (
                                            <div key={titulo} className="flex items-center gap-3 bg-slate-50 border border-slate-100 rounded-xl px-4 py-3">
                                                <Icon className="w-4 h-4 text-slate-400" />
                                                <div>
                                                    <p className="text-[10px] text-slate-400 uppercase font-bold">{titulo}</p>
                                                    <p className="text-sm font-semibold text-slate-700">{valor}</p>
                                                    {nota && <p className="text-[10px] text-slate-400">{nota}</p>}
                                                </div>
                                            </div>
                                        ))}
                                    </div>

                                    {/* Competencias */}
                                    <div>
                                        <h3 className="text-sm font-black uppercase tracking-wider text-slate-400 mb-3
                    flex items-center gap-2">
                                            <Zap className="w-4 h-4" />
                                            Competencias técnicas
                                        </h3>
                                        {perfil.competencias?.length > 0 ? (
                                            <div className="flex flex-wrap gap-2">
                                                {perfil.competencias.map(comp => (
                                                    <span key={comp} className="flex items-center gap-1.5 text-xs font-semibold
                          px-3 py-1.5 rounded-xl border border-slate-200 text-[#0F243E]">
                                                        <CheckCircle className="w-3 h-3" style={{ color: '#4D9FC1' }} />
                                                        {comp}
                                                    </span>
                                                ))}
                                            </div>
                                        ) : (
                                            <p className="text-sm text-slate-400 italic">Sin competencias registradas.</p>
                                        )}
                                    </div>

                                    {/* Idiomas */}
                                    <div>
                                        <h3 className="text-sm font-black uppercase tracking-wider text-slate-400 mb-3
                    flex items-center gap-2">
                                            <Globe className="w-4 h-4" />
                                            Idiomas
                                        </h3>
                                        {perfil.idiomas?.length > 0 ? (
                                            <div className="flex flex-wrap gap-2">
                                                {perfil.idiomas.map(idioma => (
                                                    <span key={idioma} className="text-xs font-semibold px-3 py-1.5 rounded-xl bg-slate-50 border border-slate-200 text-slate-700">
                                                        {idioma}
                                                    </span>
                                                ))}
                                            </div>
                                        ) : (
                                            <p className="text-sm text-slate-400 italic">Sin idiomas registrados.</p>
                                        )}
                                    </div>

                                    {/* Nota privacidad */}
                                    <div className="bg-indigo-50 border border-indigo-100 rounded-xl p-4
                  flex items-start gap-3">
                                        <Lock className="w-4 h-4 text-indigo-500 shrink-0 mt-0.5" />
                                        <p className="text-xs text-indigo-700 leading-relaxed">
                                            <strong>Privacidad garantizada:</strong> tus datos personales solo se
                                            entregan a una empresa a través de la OMIL Municipal de Providencia.
                                        </p>
                                    </div>
                                </div>
                            </div>
                        )}
                    </main>
                </div>
            </div>
        </div>
    );
};

export default CVCiego;
