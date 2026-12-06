import { useState } from 'react';
import { AlertCircle, Loader2, X } from 'lucide-react';
import { empresaService } from '../../services/api';
import { mapearErrorApi } from '../../utils/intermediacion';

const SolicitarIntermediacionModal = ({ talento, onClose, onCreated, onDuplicate }) => {
    const [cargoReferencia, setCargoReferencia] = useState('');
    const [mensajeEmpresa, setMensajeEmpresa] = useState('');
    const [enviando, setEnviando] = useState(false);
    const [error, setError] = useState('');

    if (!talento) return null;

    const enviar = async (event) => {
        event.preventDefault();
        setEnviando(true);
        setError('');
        try {
            const respuesta = await empresaService.crearIntermediacion([{
                codigoTalento: talento.codigoTalento,
                cargoReferencia: cargoReferencia.trim() || null,
                mensajeEmpresa: mensajeEmpresa.trim() || null,
            }]);
            onCreated(respuesta.data?.[0]);
        } catch (err) {
            if (err.response?.status === 409) onDuplicate(talento.codigoTalento);
            setError(mapearErrorApi(err, 'No fue posible enviar la solicitud a la OMIL.'));
        } finally {
            setEnviando(false);
        }
    };

    return (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/30 p-4 backdrop-blur-sm" role="presentation">
            <section
                role="dialog"
                aria-modal="true"
                aria-labelledby="solicitar-intermediacion-titulo"
                className="max-h-[90vh] w-full max-w-lg overflow-y-auto rounded-2xl bg-white p-6 text-slate-900 shadow-2xl"
            >
                <header className="flex items-start justify-between gap-4">
                    <div>
                        <p className="text-xs font-bold uppercase tracking-widest text-[#287A96]">Intermediación municipal</p>
                        <h2 id="solicitar-intermediacion-titulo" className="mt-1 text-xl font-black text-[#0F243E]">
                            Solicitar intermediación OMIL
                        </h2>
                    </div>
                    <button type="button" onClick={onClose} aria-label="Cerrar" className="rounded-lg p-2 text-slate-500 hover:bg-slate-100">
                        <X className="h-5 w-5" />
                    </button>
                </header>
                <p className="mt-4 rounded-xl bg-slate-50 p-3 text-sm text-slate-600">
                    Talento <span className="font-mono font-bold text-[#0F243E]">{talento.codigoTalento}</span>.
                    La OMIL revisará tu solicitud y coordinará el contacto; no recibirás datos personales desde la vitrina.
                </p>
                {error && (
                    <div role="alert" className="mt-4 flex gap-2 rounded-xl border border-red-200 bg-red-50 p-3 text-sm text-red-700">
                        <AlertCircle className="h-5 w-5 shrink-0" />{error}
                    </div>
                )}
                <form onSubmit={enviar} className="mt-5 space-y-4">
                    <label className="block text-sm font-semibold text-slate-700">
                        Cargo de referencia <span className="font-normal text-slate-400">(opcional)</span>
                        <input
                            value={cargoReferencia}
                            onChange={event => setCargoReferencia(event.target.value)}
                            maxLength={150}
                            className="mt-1 w-full rounded-xl border border-slate-200 bg-white px-4 py-3 text-sm text-slate-900 outline-none focus:border-[#4198B4] focus:ring-2 focus:ring-[#4198B4]/20"
                        />
                    </label>
                    <label className="block text-sm font-semibold text-slate-700">
                        Mensaje para la OMIL <span className="font-normal text-slate-400">(opcional)</span>
                        <textarea
                            value={mensajeEmpresa}
                            onChange={event => setMensajeEmpresa(event.target.value)}
                            maxLength={1000}
                            rows={4}
                            placeholder="Cuéntanos qué necesitas coordinar."
                            className="mt-1 w-full resize-y rounded-xl border border-slate-200 bg-white px-4 py-3 text-sm text-slate-900 outline-none placeholder:text-slate-400 focus:border-[#4198B4] focus:ring-2 focus:ring-[#4198B4]/20"
                        />
                    </label>
                    <footer className="flex flex-col-reverse gap-2 pt-1 sm:flex-row sm:justify-end">
                        <button type="button" onClick={onClose} disabled={enviando} className="rounded-xl border border-slate-200 px-4 py-2.5 text-sm font-bold text-slate-600 disabled:opacity-50">
                            Cancelar
                        </button>
                        <button type="submit" disabled={enviando} className="inline-flex items-center justify-center gap-2 rounded-xl bg-[#4198B4] px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50">
                            {enviando ? <Loader2 className="h-4 w-4 animate-spin" /> : null}
                            Enviar solicitud
                        </button>
                    </footer>
                </form>
            </section>
        </div>
    );
};

export default SolicitarIntermediacionModal;
