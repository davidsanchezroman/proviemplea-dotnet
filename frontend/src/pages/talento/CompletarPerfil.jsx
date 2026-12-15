import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import PerfilLaboralForm from '../../components/talento/PerfilLaboralForm';
import { privacidadService, talentoService } from '../../services/api';
import { AlertCircle, CheckCircle, Loader2 } from 'lucide-react';

const CompletarPerfil = () => {
    const [cargando, setCargando] = useState(true);
    const [perfil, setPerfil] = useState(null);
    const [error, setError] = useState('');
    const [errorConsentimiento, setErrorConsentimiento] = useState('');
    const [inclusionAutorizada, setInclusionAutorizada] = useState(false);
    const [exito, setExito] = useState(false);

    useEffect(() => {
        let activo = true;
        const cargar = async () => {
            const [consentimientos, respuesta] = await Promise.allSettled([
                privacidadService.getConsentimientos(),
                talentoService.getPerfil(),
            ]);
            if (!activo) return;
            if (consentimientos.status === 'fulfilled')
                setInclusionAutorizada(consentimientos.value.data?.find(item => item.tipo === 'InclusionLaboral')?.aceptado ?? false);
            else
                setErrorConsentimiento('No se pudo verificar la autorización de inclusión. Adminístrala desde Privacidad y mis datos.');
            if (respuesta.status === 'fulfilled') setPerfil(respuesta.value.data);
            else if (respuesta.reason.response?.status !== 404)
                setError(respuesta.reason.response?.data?.detail || 'No se pudo cargar el perfil profesional.');
            setCargando(false);
        };
        cargar();
        return () => { activo = false; };
    }, []);

    const avisoInclusion = errorConsentimiento ? (
        <p role="alert" className="text-red-700">{errorConsentimiento}</p>
    ) : !inclusionAutorizada ? (
        <p>
            Este dato es opcional y requiere una autorización diferenciada.
            {' '}<Link to="/cuenta/privacidad" className="font-semibold text-[#287A96] hover:underline">Revisar autorización</Link>
        </p>
    ) : (
        <p>
            Tu autorización diferenciada está vigente. Puedes cambiarla en{' '}
            <Link to="/cuenta/privacidad" className="font-semibold text-[#287A96] hover:underline">Privacidad y mis datos</Link>.
        </p>
    );

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="max-w-7xl mx-auto px-4 py-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="flex-1 max-lg:min-w-0 max-lg:pb-20">
                        <h1 className="text-2xl font-black text-[#0F243E]">Completar perfil laboral</h1>
                        <p className="text-sm text-slate-500 mb-6">Estos datos alimentan el CV ciego de la vitrina.</p>
                        {exito && <div role="status" className="mb-4 flex flex-wrap items-center gap-2 rounded-xl border border-green-200 bg-green-50 p-4 text-green-700"><CheckCircle className="h-5 w-5" />Perfil guardado correctamente. <Link to="/talento/antecedentes" className="font-bold underline">Agregar educación y experiencia</Link></div>}
                        {error && <div role="alert" className="mb-4 p-4 rounded-xl bg-red-50 border border-red-200 text-red-700 flex gap-2"><AlertCircle className="w-5 h-5" />{error}</div>}
                        {perfil && !exito && (
                            <Link to="/talento/antecedentes" className="inline-flex items-center gap-2 rounded-xl border border-[#4198B4] px-4 py-2.5 text-sm font-bold text-[#287A96] hover:bg-[#E8F4F7]">
                                Gestionar educación y experiencia
                            </Link>
                        )}
                        {cargando ? (
                            <p className="flex items-center gap-3 rounded-2xl bg-white p-12 text-slate-500"><Loader2 className="h-5 w-5 animate-spin" /> Cargando perfil…</p>
                        ) : !error && (
                            // Si el perfil no cargó, no se muestra el formulario vacío: guardarlo borraría los datos.
                            <PerfilLaboralForm
                                servicio={talentoService}
                                perfil={perfil}
                                inclusionAutorizada={inclusionAutorizada}
                                avisoInclusion={avisoInclusion}
                                bloqueado={!!errorConsentimiento}
                                onEnviar={() => setExito(false)}
                                onGuardado={guardado => { setPerfil(guardado); setExito(true); }}
                            />
                        )}
                    </main>
                </div>
            </div>
        </div>
    );
};

export default CompletarPerfil;
