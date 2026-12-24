import { AlertTriangle, ExternalLink, ShieldCheck } from 'lucide-react';

const PoliticaAviso = ({ politica, texto, titulo = 'Autorización de tratamiento de datos' }) => (
    <section className="rounded-2xl border border-slate-200 bg-white p-5 space-y-3">
        <div className="flex flex-col sm:flex-row items-start gap-3">
            <div className="mt-0.5 rounded-lg bg-[#E8F4F7] p-2 text-[#287A96]">
                {politica.esProvisional
                    ? <AlertTriangle className="h-5 w-5" />
                    : <ShieldCheck className="h-5 w-5" />}
            </div>
            <div className="min-w-0 flex-1">
                <div className="flex flex-wrap items-center gap-2">
                    <h3 className="font-bold text-[#0F243E]">{titulo}</h3>
                    <span className="rounded-full bg-slate-100 px-2.5 py-1 text-xs font-semibold text-slate-600">
                        Versión {politica.version}
                    </span>
                </div>
                {politica.esProvisional && (
                    <p className="mt-2 text-sm font-semibold text-amber-800">
                        Aviso de muestra: el texto y la política definitivos deben ser entregados por la OMIL
                        y revisados por el área jurídica municipal antes de producción.
                    </p>
                )}
            </div>
        </div>
        <p className="whitespace-pre-line text-sm leading-6 text-slate-700">{texto}</p>
        {politica.urlPolitica && (
            <a
                href={politica.urlPolitica}
                target="_blank"
                rel="noreferrer"
                className="inline-flex items-center gap-1.5 text-sm font-semibold text-[#287A96] hover:underline"
            >
                Revisar política de privacidad
                <ExternalLink className="h-4 w-4" />
            </a>
        )}
    </section>
);

export default PoliticaAviso;
