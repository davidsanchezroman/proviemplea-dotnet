import { useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import { vitrinaService } from '../../services/api';
import { ArrowLeft, Briefcase, CheckCircle, Clock, GraduationCap, Loader2, Lock, MapPin, Zap } from 'lucide-react';

const DetalleTalento = () => {
    const { id } = useParams();
    const navigate = useNavigate();
    const [talento, setTalento] = useState(null);
    const [loading, setLoading] = useState(true);

    useEffect(() => {
        vitrinaService.getTalento(id)
            .then(res => setTalento(res.data))
            .catch(() => setTalento(null))
            .finally(() => setLoading(false));
    }, [id]);

    if (loading) {
        return <div className="min-h-screen bg-[#F8FAFC]"><Navbar /><div className="flex h-96 items-center justify-center"><Loader2 className="w-8 h-8 animate-spin" /></div></div>;
    }

    if (!talento) {
        return <div className="min-h-screen bg-[#F8FAFC]"><Navbar /><div className="p-8 text-slate-500">Talento no encontrado en la vitrina.</div></div>;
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

                        <div className="bg-white rounded-2xl border p-6">
                            <h3 className="text-sm font-black uppercase tracking-wider text-slate-400 mb-3 flex items-center gap-2"><Zap className="w-4 h-4" />Competencias técnicas</h3>
                            {talento.competencias?.length ? (
                                <div className="flex flex-wrap gap-2">
                                    {talento.competencias.map((competencia, i) => (
                                        <span key={i} className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl border bg-[#4D9FC110] border-[#4D9FC130] text-sm text-[#0F243E]">
                                            <CheckCircle className="w-3 h-3 text-[#4D9FC1]" />{competencia}
                                        </span>
                                    ))}
                                </div>
                            ) : <p className="text-sm text-slate-400">Sin competencias informadas.</p>}
                        </div>

                        <div className="bg-white rounded-2xl border p-6">
                            <h3 className="text-sm font-black uppercase tracking-wider text-slate-400 mb-3 flex items-center gap-2"><MapPin className="w-4 h-4" />Idiomas</h3>
                            {talento.idiomas?.length ? (
                                <div className="flex flex-wrap gap-2">
                                    {talento.idiomas.map((idioma, i) => <span key={i} className="px-3 py-1.5 rounded-xl bg-slate-100 text-sm text-slate-700">{idioma}</span>)}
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
