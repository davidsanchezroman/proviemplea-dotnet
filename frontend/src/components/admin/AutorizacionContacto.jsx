import { useState } from 'react';
import { Loader2 } from 'lucide-react';
import PoliticaAviso from '../privacy/PoliticaAviso';
import usePoliticaPrivacidad from '../../hooks/usePoliticaPrivacidad';
import { adminService } from '../../services/api';

// Autorización para compartir el contacto con empresas derivadas, firmada en la oficina. La OMIL solo la
// registra para quien no tiene clave propia; los demás deciden en su cuenta (la API lo exige).
const AutorizacionContacto = ({ vecinoId, detalle, onGuardada }) => {
    const { politica, errorPolitica } = usePoliticaPrivacidad();
    const [respaldo, setRespaldo] = useState('');
    const [firmado, setFirmado] = useState(false);
    const [guardando, setGuardando] = useState(false);
    const [error, setError] = useState('');
    const autorizado = detalle.contactoEmpresasAutorizado;
    const tieneClave = detalle.acceso === 'Activo';
    const puedeRegistrar = detalle.vecino.activo && !tieneClave && (autorizado || detalle.datosPersonalesAutorizados);

    const registrar = async (event) => {
        event.preventDefault();
        setGuardando(true);
        setError('');
        try {
            await adminService.registrarContactoEmpresas(vecinoId, !autorizado, respaldo.trim());
            onGuardada(!autorizado);
        } catch (err) {
            const data = err.response?.data;
            setError(Object.values(data?.errors ?? {}).flat()[0] || data?.detail || 'No fue posible registrar la decisión.');
            setGuardando(false);
        }
    };

    return (
        <section aria-label="Compartir contacto con empresas" className="space-y-3 rounded-2xl border border-slate-100 bg-white p-5 text-sm text-slate-600">
            <h2 className="font-bold text-[#0F243E]">Compartir contacto con empresas</h2>
            <p>
                {autorizado
                    ? 'Autorización vigente: al derivar un caso, la OMIL puede entregar su nombre, correo y teléfono a esa empresa.'
                    : 'Sin autorización: las empresas no pueden recibir su nombre, correo ni teléfono.'}
            </p>
            {tieneClave && <p className="text-xs text-slate-500">La persona tiene su propia clave: cambia esta decisión en “Privacidad y mis datos”.</p>}
            {puedeRegistrar && (
                <form onSubmit={registrar} className="space-y-3">
                    {!autorizado && politica && <PoliticaAviso politica={politica} titulo="Texto que debe firmar la persona" texto={politica.textoConsentimientoContacto} />}
                    {!autorizado && errorPolitica && <p role="alert" className="text-red-700">{errorPolitica}</p>}
                    <label className="flex items-start gap-2 text-slate-700">
                        <input type="checkbox" required checked={firmado} onChange={e => setFirmado(e.target.checked)} className="mt-1 h-4 w-4 accent-[#287A96]" />
                        <span>{autorizado ? 'La persona firmó el retiro de su autorización.' : 'La persona conoció este texto y firmó la autorización.'}</span>
                    </label>
                    <label className="block text-xs font-semibold text-slate-600">Dónde quedó el documento firmado
                        <input required minLength={5} maxLength={200} value={respaldo} onChange={e => setRespaldo(e.target.value)}
                            placeholder="Ejemplo: folio 123, carpeta de atención presencial"
                            className="mt-1 w-full rounded-xl border border-slate-200 px-3 py-2 text-sm font-normal" />
                    </label>
                    <button type="submit" disabled={guardando || !firmado || respaldo.trim().length < 5 || (!autorizado && !politica)}
                        className={`inline-flex items-center gap-2 rounded-xl px-4 py-2 text-sm font-bold text-white disabled:opacity-60 ${autorizado ? 'bg-slate-600' : 'bg-[#287A96]'}`}>
                        {guardando && <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />}
                        {autorizado ? 'Registrar retiro' : 'Registrar autorización'}
                    </button>
                    {error && <p role="alert" className="text-red-700">{error}</p>}
                </form>
            )}
        </section>
    );
};

export default AutorizacionContacto;
