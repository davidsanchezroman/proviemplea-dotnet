import { Clock3, Phone, Mail, MessageCircle, CircleDot, UserRound } from 'lucide-react';

const iconosAccion = {
    Llamada: Phone,
    Correo: Mail,
    WhatsApp: MessageCircle,
    CambioEstado: CircleDot,
    Derivacion: CircleDot,
    Cierre: CircleDot,
    Creacion: CircleDot,
    Otro: Clock3,
};

const fechaCompleta = (fecha) => {
    const valor = new Date(fecha);
    return Number.isNaN(valor.getTime())
        ? fecha
        : valor.toLocaleString('es-CL', { dateStyle: 'medium', timeStyle: 'short' });
};

const TimelineBitacora = ({ entradas = [] }) => (
    <ol className="space-y-0">
        {entradas.map((entrada, indice) => {
            const Icono = iconosAccion[entrada.tipoAccion] || Clock3;
            return (
                <li key={entrada.id} className="relative flex gap-3 pb-5 last:pb-0">
                    {indice < entradas.length - 1 && (
                        <span className="absolute left-[15px] top-8 h-[calc(100%-1rem)] w-px bg-slate-200" />
                    )}
                    <span className="relative z-10 flex h-8 w-8 shrink-0 items-center justify-center rounded-full bg-[#E8F4F7] text-[#287A96]">
                        <Icono className="h-4 w-4" aria-hidden="true" />
                    </span>
                    <div className="min-w-0 flex-1 rounded-xl border border-slate-100 bg-slate-50 p-3">
                        <div className="flex flex-wrap items-center justify-between gap-2">
                            <p className="text-xs font-bold text-[#0F243E]">
                                {entrada.tipoAccion} · {entrada.actorNombre}
                            </p>
                            <time className="text-[11px] text-slate-500" dateTime={entrada.fechaRegistro}>
                                {fechaCompleta(entrada.fechaRegistro)}
                            </time>
                        </div>
                        {(entrada.estadoAnterior || entrada.estadoNuevo) && (
                            <p className="mt-1 text-xs text-slate-500">
                                {entrada.estadoAnterior || 'Inicio'} → {entrada.estadoNuevo || '—'}
                            </p>
                        )}
                        <p className="mt-2 whitespace-pre-line text-sm leading-5 text-slate-700">
                            {entrada.observacion}
                        </p>
                        {entrada.observacionTalento && (
                            <div className="mt-3 rounded-lg border border-sky-200 bg-sky-50 p-3">
                                <p className="text-[10px] font-black uppercase tracking-wide text-sky-800">
                                    Visible para el talento
                                </p>
                                <p className="mt-1 whitespace-pre-line text-sm text-sky-900">
                                    {entrada.observacionTalento}
                                </p>
                            </div>
                        )}
                        <p className="mt-2 flex items-center gap-1 text-[11px] text-slate-400">
                            <UserRound className="h-3 w-3" aria-hidden="true" />
                            {entrada.actorRol}
                        </p>
                    </div>
                </li>
            );
        })}
    </ol>
);

export default TimelineBitacora;
