import { useState } from 'react';
import { Copy, KeyRound } from 'lucide-react';

// T-07: clave que la OMIL entrega en persona. Vive solo en memoria: al salir de la página no se puede recuperar.
const ClaveTemporal = ({ email, clave }) => {
    const [copiada, setCopiada] = useState(false);
    const copiar = () => navigator.clipboard?.writeText(clave).then(() => setCopiada(true)).catch(() => setCopiada(false));

    return (
        <section aria-label="Clave temporal" className="space-y-3 rounded-2xl border border-amber-200 bg-amber-50 p-5 text-sm text-amber-900">
            <p className="flex items-center gap-2 font-bold"><KeyRound className="h-4 w-4 shrink-0" aria-hidden="true" /> Entrega esta clave ahora: no se volverá a mostrar</p>
            <p>Correo: <span className="break-all font-semibold">{email}</span></p>
            <p className="flex flex-wrap items-center gap-2">Clave temporal:
                <code className="rounded-lg bg-white px-3 py-1 text-base font-bold tracking-wide" data-testid="clave-temporal">{clave}</code>
                <button type="button" onClick={copiar} className="inline-flex items-center gap-1 rounded-lg border border-amber-300 px-2 py-1 text-xs font-bold">
                    <Copy className="h-3 w-3" aria-hidden="true" /> {copiada ? 'Copiada' : 'Copiar'}
                </button>
            </p>
            <p>Al ingresar por primera vez, el sistema le pedirá crear su propia contraseña.</p>
        </section>
    );
};

export default ClaveTemporal;
