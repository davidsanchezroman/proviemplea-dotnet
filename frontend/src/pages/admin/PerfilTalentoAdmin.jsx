import { useEffect, useMemo, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { ArrowLeft, Loader2 } from 'lucide-react';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import AntecedentesPanel from '../../components/talento/AntecedentesPanel';
import PerfilLaboralForm from '../../components/talento/PerfilLaboralForm';
import { adminService } from '../../services/api';
import { formatearFecha } from '../../utils/formatters';

// T-06: la OMIL completa el CV de un vecino que atiende en persona. Usa los mismos formularios que el
// vecino; la API aplica sus mismas reglas y registra al ejecutivo como autor de cada cambio.
const PerfilTalentoAdmin = () => {
    const { id } = useParams();
    const servicio = useMemo(() => adminService.perfilDeVecino(id), [id]);
    const [ficha, setFicha] = useState(null);
    const [perfil, setPerfil] = useState(null);
    const [cargando, setCargando] = useState(true);
    const [error, setError] = useState('');
    const [mensaje, setMensaje] = useState('');

    useEffect(() => {
        let activo = true;
        const cargar = async () => {
            try {
                const { data } = await adminService.getVecino(id);
                const respuesta = data.tienePerfil ? await servicio.getPerfil() : null;
                if (!activo) return;
                setFicha(data);
                setPerfil(respuesta?.data ?? null);
            } catch (err) {
                if (activo) setError(err.response?.data?.detail || 'No fue posible cargar el perfil del talento.');
            } finally {
                if (activo) setCargando(false);
            }
        };
        cargar();
        return () => { activo = false; };
    }, [id, servicio]);

    const volverAPublicar = async () => {
        setError('');
        try {
            const { data } = await servicio.cambiarDisponibilidad(true);
            setPerfil(actual => ({ ...actual, ...data }));
            setMensaje('El perfil vuelve a estar disponible para la vitrina.');
        } catch (err) {
            setError(err.response?.data?.detail || 'No fue posible volver a publicar el perfil.');
        }
    };

    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="mx-auto max-w-7xl px-4 py-8 sm:px-6 lg:px-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="min-w-0 flex-1 space-y-6 max-lg:pb-20">
                        <header className="flex items-center gap-4">
                            <Link to={`/admin/talentos/${id}`} aria-label="Volver a la ficha" className="rounded-xl border border-slate-200 p-2">
                                <ArrowLeft className="h-4 w-4" />
                            </Link>
                            <div>
                                <h1 className="text-2xl font-black text-[#0F243E]">Perfil laboral del talento</h1>
                                <p className="text-sm text-slate-500">
                                    {ficha ? `${ficha.vecino.nombreCompleto} · cada cambio queda registrado a tu nombre` : 'Atención presencial OMIL'}
                                </p>
                            </div>
                        </header>

                        {error && <div role="alert" className="rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-700">{error}</div>}
                        {mensaje && <div role="status" className="rounded-xl border border-green-200 bg-green-50 p-4 text-sm text-green-700">{mensaje}</div>}

                        {cargando ? (
                            <p className="flex items-center gap-3 rounded-2xl bg-white p-12 text-slate-500"><Loader2 className="h-5 w-5 animate-spin" /> Cargando perfil…</p>
                        ) : ficha && (
                            <>
                                {perfil?.fechaContratacionUtc && (
                                    <section className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-blue-200 bg-blue-50 p-5 text-sm text-blue-900">
                                        <p>Figura como colocado desde el {formatearFecha(perfil.fechaContratacionUtc)} y no aparece en la vitrina.</p>
                                        <button type="button" onClick={volverAPublicar} className="rounded-xl bg-[#287A96] px-4 py-2 text-xs font-bold text-white">Volver a publicar</button>
                                    </section>
                                )}
                                <section aria-label="Perfil laboral">
                                    <PerfilLaboralForm
                                        servicio={servicio}
                                        perfil={perfil}
                                        inclusionAutorizada={ficha.inclusionAutorizada}
                                        avisoInclusion={ficha.inclusionAutorizada
                                            ? 'El talento autorizó el uso de este dato.'
                                            : 'Solo el talento puede autorizar el uso de este dato, desde Privacidad y mis datos.'}
                                        onEnviar={() => { setError(''); setMensaje(''); }}
                                        onGuardado={guardado => { setPerfil(guardado); setMensaje('Perfil laboral guardado.'); }}
                                    />
                                </section>
                                {perfil
                                    ? <AntecedentesPanel servicio={servicio} />
                                    : <p className="rounded-2xl border border-slate-100 bg-white p-6 text-sm text-slate-500">Guarda primero el perfil laboral para agregar estudios, experiencia y cursos.</p>}
                            </>
                        )}
                    </main>
                </div>
            </div>
        </div>
    );
};

export default PerfilTalentoAdmin;
