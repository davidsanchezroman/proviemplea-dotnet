import { useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { vitrinaService } from '../../services/api';
import { ArrowLeft, Award, Briefcase, CheckCircle, Clock, ExternalLink, GraduationCap, Loader2, Lock, Globe, Zap } from 'lucide-react';

const DetalleTalento = () => {
    const { id } = useParams();
    const navigate = useNavigate();
    const [talento, setTalento] = useState(null);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState('');

    useEffect(() => {
        vitrinaService.getTalento(id)
            .then(res => setTalento(res.data))
            .catch(err => {
                setTalento(null);
                setError(err.response?.data?.detail || 'No fue posible cargar el perfil desde la vitrina.');
            })
            .finally(() => setLoading(false));
    }, [id]);

    if (loading) {
        return <div className="min-h-screen bg-[#F8FAFC]"><Navbar /><div className="flex h-96 items-center justify-center"><Loader2 className="w-8 h-8 animate-spin" /></div></div>;
    }

    if (!talento) {
        return <div className="min-h-screen bg-[#F8FAFC]"><Navbar /><div className="mx-auto max-w-3xl p-8 text-slate-500">{error || 'Talento no encontrado en la vitrina.'}</div></div>;
    }

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="flex-1 space-y-6">
                        <div className="flex items-center gap-4">
                            <button onClick={() => navigate('/empresa/vitrina')} className="p-2 rounded-xl border border-slate-200"><ArrowLeft className="w-4 h-4" /></button>
                            <div>
                                <h1 className="text-2xl font-black text-[#0F243E]">CV Ciego</h1>
                                <p className="text-sm text-slate-500">Perfil disponible sin datos personales identificables</p>
                            </div>
                        </div>

                        <div className="bg-[#0F243E] rounded-2xl p-6 text-white">
                            <div className="flex items-start justify-between">
                                <div>
                                    <span className="inline-block px-3 py-1 rounded-lg bg-white/10 text-xs font-black">CV Ciego</span>
                                    <p className="mt-4 text-xs text-slate-300 uppercase">Código oficial</p>
                                    <h2 className="text-2xl font-black">{talento.codigoTalento}</h2>
                                    <p className="text-slate-200 mt-1">{talento.carreraOcupacion}</p>
                                </div>
                                <Lock className="w-7 h-7 text-slate-400" />
                            </div>
                        </div>

                        {talento.resumenLaboral && (
                            <section className="rounded-2xl border bg-white p-6">
                                <h3 className="mb-3 text-sm font-black uppercase tracking-wider text-slate-400">
                                    Resumen laboral
                                </h3>
                                <p className="whitespace-pre-line text-sm leading-6 text-slate-700">
                                    {talento.resumenLaboral}
                                </p>
                            </section>
                        )}

                        <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
                            <div className="bg-white rounded-2xl border p-5">
                                <p className="text-xs font-bold text-slate-400 uppercase mb-2 flex items-center gap-2"><GraduationCap className="w-4 h-4" />Educación</p>
                                <p className="font-bold text-[#0F243E]">{talento.nivelEducacional}</p>
                            </div>
                            <div className="bg-white rounded-2xl border p-5">
                                <p className="text-xs font-bold text-slate-400 uppercase mb-2 flex items-center gap-2"><Clock className="w-4 h-4" />Experiencia</p>
                                <p className="font-bold text-[#0F243E]">{talento.anosExperiencia} años</p>
                            </div>
                            <div className="bg-white rounded-2xl border p-5">
                                <p className="text-xs font-bold text-slate-400 uppercase mb-2 flex items-center gap-2"><Briefcase className="w-4 h-4" />Renta</p>
                                <p className="font-bold text-[#0F243E]">{talento.rangoRenta}</p>
                            </div>
                        </div>

                        {talento.discapacidadLey21015 && (
                            <div className="rounded-2xl border border-purple-200 bg-purple-50 p-4 text-sm text-purple-800">
                                Marca de inclusión laboral Ley 21.015
                            </div>
                        )}

                        {talento.portafolioUrl && /^https?:\/\//i.test(talento.portafolioUrl) && (
                            <a
                                href={talento.portafolioUrl}
                                target="_blank"
                                rel="noopener noreferrer"
                                className="inline-flex items-center gap-2 rounded-xl border border-[#4198B4] bg-white px-4 py-2.5 text-sm font-bold text-[#287A96] hover:bg-[#E8F4F7]"
                            >
                                <ExternalLink className="h-4 w-4" aria-hidden="true" />
                                Ver portafolio multimedia
                            </a>
                        )}

                        <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
                            <section className="rounded-2xl border bg-white p-6">
                                <h3 className="mb-3 flex items-center gap-2 text-sm font-black uppercase tracking-wider text-slate-400">
                                    <GraduationCap className="h-4 w-4" /> Formación académica
                                </h3>
                                {talento.antecedentesEducacionales?.length ? (
                                    <ul className="space-y-3">
                                        {talento.antecedentesEducacionales.map((estudio, index) => (
                                            <li key={`${estudio.carrera || estudio.nivelEducacional}-${estudio.anioEgreso}-${index}`} className="rounded-xl bg-slate-50 p-4">
                                                <p className="font-bold text-[#0F243E]">{estudio.nivelEducacional}</p>
                                                {['Técnica', 'Universitaria'].includes(estudio.nivelEducacional) && estudio.carrera && (
                                                    <p className="mt-1 text-sm text-slate-600">{estudio.carrera}</p>
                                                )}
                                                <p className="mt-2 text-xs text-slate-500">
                                                    {estudio.enCurso ? 'En curso' : estudio.anioEgreso ?? 'Año de egreso no informado'}
                                                </p>
                                            </li>
                                        ))}
                                    </ul>
                                ) : <p className="text-sm text-slate-400">Sin información educacional registrada.</p>}
                            </section>

                            <section className="rounded-2xl border bg-white p-6">
                                <h3 className="mb-3 flex items-center gap-2 text-sm font-black uppercase tracking-wider text-slate-400">
                                    <Briefcase className="h-4 w-4" /> Experiencia laboral
                                </h3>
                                {talento.experienciasLaborales?.length ? (
                                    <ul className="space-y-3">
                                        {talento.experienciasLaborales.map((experiencia, index) => (
                                            <li key={`${experiencia.cargo}-${experiencia.anioInicio}-${index}`} className="rounded-xl bg-slate-50 p-4">
                                                <p className="text-sm text-slate-600">{experiencia.empresa}</p>
                                                <p className="font-bold text-[#0F243E]">{experiencia.cargo}</p>
                                                <p className="mt-2 text-xs text-slate-500">
                                                    {experiencia.anioInicio} — {experiencia.actualmenteTrabajando ? 'Actualidad' : experiencia.anioTermino ?? 'Sin fecha de término'}
                                                </p>
                                                {experiencia.descripcion && (
                                                    <p className="mt-3 whitespace-pre-line text-sm leading-6 text-slate-600">
                                                        {experiencia.descripcion}
                                                    </p>
                                                )}
                                            </li>
                                        ))}
                                    </ul>
                                ) : <p className="text-sm text-slate-400">Sin experiencia laboral registrada.</p>}
                            </section>
                        </div>

                        <section className="rounded-2xl border bg-white p-6">
                            <h3 className="mb-3 flex items-center gap-2 text-sm font-black uppercase tracking-wider text-slate-400">
                                <Award className="h-4 w-4" /> Cursos complementarios
                            </h3>
                            {talento.cursosComplementarios?.length ? (
                                <ul className="space-y-2">
                                    {talento.cursosComplementarios.map((curso, index) => (
                                        <li key={`${curso.nombre}-${curso.anioObtencion}-${index}`} className="rounded-xl bg-slate-50 p-4">
                                            <p className="font-bold text-[#0F243E]">{curso.nombre}</p>
                                            <p className="mt-1 text-xs text-slate-500">{curso.anioObtencion}</p>
                                        </li>
                                    ))}
                                </ul>
                            ) : <p className="text-sm text-slate-400">Sin cursos complementarios informados.</p>}
                        </section>

                        <div className="bg-white rounded-2xl border p-6">
                            <h3 className="text-sm font-black uppercase tracking-wider text-slate-400 mb-3 flex items-center gap-2"><Zap className="w-4 h-4" />Competencias técnicas</h3>
                            {talento.competencias?.length ? (
                                <div className="flex flex-wrap gap-2">
                                    {talento.competencias.map((competencia, i) => (
                                        <span key={i} className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl border bg-[#4198B410] border-[#4198B430] text-sm text-[#0F243E]">
                                            <CheckCircle className="w-3 h-3 text-[#4198B4]" />{competencia}
                                        </span>
                                    ))}
                                </div>
                            ) : <p className="text-sm text-slate-400">Sin competencias informadas.</p>}
                        </div>

                        <div className="bg-white rounded-2xl border p-6">
                            <h3 className="text-sm font-black uppercase tracking-wider text-slate-400 mb-3 flex items-center gap-2"><Globe className="w-4 h-4" />Idiomas</h3>
                            {talento.idiomas?.length ? (
                                <div className="flex flex-wrap gap-2">
                                    {talento.idiomas.map((idioma, i) => (
                                        <span key={`${idioma.nombre}-${i}`} className="px-3 py-1.5 rounded-xl bg-slate-100 text-sm text-slate-700">
                                            {idioma.nombre} · {idioma.nivel || 'Nivel no informado'}
                                        </span>
                                    ))}
                                </div>
                            ) : <p className="text-sm text-slate-400">Sin idiomas informados.</p>}
                        </div>
                    </main>
                </div>
            </div>
        </div>
    );
};

export default DetalleTalento;
