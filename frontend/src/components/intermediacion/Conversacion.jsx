import { useEffect, useState } from 'react';
import { Loader2, Send } from 'lucide-react';
import { mapearErrorApi } from '../../utils/intermediacion';
import { formatearFecha } from '../../utils/formatters';

// Mensajes de un caso entre la empresa y la OMIL (T-05). El vecino no participa.
// Al cargar, la API marca como leídos los mensajes del otro rol.
const Conversacion = ({ cargar, enviar, rolPropio, puedeEscribir, etiqueta }) => {
    const [mensajes, setMensajes] = useState(null);
    const [texto, setTexto] = useState('');
    const [enviando, setEnviando] = useState(false);
    const [error, setError] = useState('');

    useEffect(() => {
        let vigente = true;
        cargar()
            .then(r => { if (vigente) setMensajes(r.data); })
            .catch(err => { if (vigente) setError(mapearErrorApi(err, 'No fue posible cargar los mensajes.')); });
        return () => { vigente = false; };
    }, [cargar]);

    const enviarMensaje = async (event) => {
        event.preventDefault();
        setEnviando(true);
        setError('');
        try {
            const { data } = await enviar(texto.trim());
            setMensajes(actuales => [...(actuales || []), data]);
            setTexto('');
        } catch (err) {
            setError(mapearErrorApi(err, 'No fue posible enviar el mensaje.'));
        } finally {
            setEnviando(false);
        }
    };

    return (
        <div className="space-y-3">
            {mensajes === null && !error && <Loader2 className="h-5 w-5 animate-spin text-[#4198B4]" aria-label="Cargando mensajes" />}
            {mensajes?.length === 0 && <p className="text-xs text-slate-500">Aún no hay mensajes.</p>}
            {mensajes?.length > 0 && (
                <ul className="max-h-64 space-y-2 overflow-y-auto" aria-label={etiqueta}>
                    {mensajes.map(m => {
                        const propio = m.rolRemitente === rolPropio;
                        return (
                            <li key={m.id} className={`max-w-[85%] rounded-xl px-3 py-2 text-sm ${propio ? 'ml-auto bg-[#E8F4F7] text-[#0F243E]' : 'bg-white text-slate-700 border border-slate-200'}`}>
                                <p className="text-[11px] font-bold text-slate-500">
                                    {m.rolRemitente === 'AdminOMIL' ? 'OMIL' : 'Empresa'} · {formatearFecha(m.fechaEnvioUtc)}
                                </p>
                                <p className="whitespace-pre-wrap">{m.contenido}</p>
                            </li>
                        );
                    })}
                </ul>
            )}
            {puedeEscribir ? (
                <form onSubmit={enviarMensaje} className="flex gap-2">
                    <textarea value={texto} onChange={event => setTexto(event.target.value)} rows={2} maxLength={2000}
                        aria-label={`Escribir mensaje: ${etiqueta}`}
                        className="min-w-0 flex-1 rounded-lg border border-slate-200 px-2 py-1.5 text-sm" />
                    <button type="submit" disabled={enviando || texto.trim().length < 2}
                        className="inline-flex items-center gap-1 self-end rounded-lg bg-[#4198B4] px-3 py-2 text-xs font-bold text-white disabled:opacity-50">
                        <Send className="h-3.5 w-3.5" aria-hidden="true" /> Enviar
                    </button>
                </form>
            ) : (
                <p className="text-xs text-slate-500">El caso terminó: la conversación queda solo de lectura.</p>
            )}
            {error && <p role="alert" className="text-xs text-red-700">{error}</p>}
        </div>
    );
};

export default Conversacion;
