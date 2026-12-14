import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import Conversacion from '../intermediacion/Conversacion';
import {
    AlertCircle, BriefcaseBusiness, CheckCircle, Loader2,
    Mail, Phone, UserRound, X,
} from 'lucide-react';
import { DESCARTE_EMPRESA, ETAPAS_EMPRESA, ESTADOS_INTERMEDIACION } from '../../constants/api';
import { intermediacionOmilService } from '../../services/api';
import { ESTADOS_SUGERIDOS, mapearErrorApi } from '../../utils/intermediacion';
import TimelineBitacora from './TimelineBitacora';

const fechaCompleta = (fecha) => {
    const valor = new Date(fecha);
    return Number.isNaN(valor.getTime())
        ? fecha
        : valor.toLocaleString('es-CL', { dateStyle: 'medium', timeStyle: 'short' });
};

const Ficha = ({ titulo, children }) => (
    <section className="rounded-2xl border border-slate-100 bg-white p-5 shadow-sm">
        <h3 className="mb-4 text-sm font-black uppercase tracking-wider text-slate-400">{titulo}</h3>
        {children}
    </section>
);

const VistaContacto = ({ talento }) => (
    <div className="text-xs text-slate-600">
        <p>La empresa verá exactamente esto, mientras el caso siga derivado:</p>
        <ul aria-label="Datos que verá la empresa" className="mt-1 list-disc break-words pl-4">
            <li>{talento.nombreCompleto}</li>
            <li>{talento.email || 'Correo no informado'}</li>
            <li>{talento.telefono || 'Teléfono no informado'}</li>
        </ul>
        <p className="mt-1">El talento recibirá un aviso con el nombre de la empresa.</p>
    </div>
);

const SinContacto = ({ autorizado, talentoId, children }) => (
    <p className="rounded-xl bg-amber-50 p-3 text-sm text-amber-900">
        {autorizado
            ? 'El talento no tiene correo ni teléfono registrados. Agrégalos en '
            : 'El talento no ha autorizado compartir su contacto con empresas. Puede hacerlo en “Privacidad y mis datos” o, si no tiene clave propia, firmarlo en la oficina y registrarlo en '}
        <Link to={`/admin/talentos/${talentoId}`} className="font-bold underline">su ficha</Link>.
        {children}
    </p>
);

const IntermediacionDetalleDrawer = ({ id, onClose, onUpdated }) => {
    const [detalle, setDetalle] = useState(null);
    const [cargando, setCargando] = useState(true);
    const [guardando, setGuardando] = useState(false);
    const [error, setError] = useState('');
    const [mensaje, setMensaje] = useState('');
    // Al abrir el caso se leen los mensajes de la empresa: la bandeja se refresca al cerrar (onUpdated).
    const cargarMensajes = useCallback(() => intermediacionOmilService.mensajes(id), [id]);
    const enviarMensaje = useCallback(contenido => intermediacionOmilService.enviarMensaje(id, contenido), [id]);
    const [estadoDestino, setEstadoDestino] = useState('');
    const [observacionEstado, setObservacionEstado] = useState('');
    const [motivoCierre, setMotivoCierre] = useState('');
    const [compartirContacto, setCompartirContacto] = useState(false);
    const [tipoAccion, setTipoAccion] = useState('Llamada');
    const [observacionBitacora, setObservacionBitacora] = useState('');
    const [avisarTalento, setAvisarTalento] = useState(false);
    const [mensajeTalento, setMensajeTalento] = useState('');

    const cargarDetalle = async () => {
        setCargando(true);
        setError('');
        try {
            const respuesta = await intermediacionOmilService.detalle(id);
            setDetalle(respuesta.data);
            return true;
        } catch (err) {
            setError(mapearErrorApi(err, 'No fue posible cargar el detalle del caso.'));
            return false;
        } finally {
            setCargando(false);
        }
    };

    useEffect(() => {
        let activo = true;
        const cargar = async () => {
            setCargando(true);
            setError('');
            try {
                const respuesta = await intermediacionOmilService.detalle(id);
                if (activo) setDetalle(respuesta.data);
            } catch (err) {
                if (activo) setError(mapearErrorApi(err, 'No fue posible cargar el detalle del caso.'));
            } finally {
                if (activo) setCargando(false);
            }
        };
        cargar();
        return () => { activo = false; };
    }, [id]);

    const actualizar = async (accion) => {
        setGuardando(true);
        setError('');
        setMensaje('');
        try {
            await accion();
            const detalleActualizado = await cargarDetalle();
            await onUpdated();
            if (!detalleActualizado) return;
            setMensaje('Los cambios quedaron registrados en la bitácora.');
            setEstadoDestino('');
            setObservacionEstado('');
            setMotivoCierre('');
            setCompartirContacto(false);
            setObservacionBitacora('');
            setAvisarTalento(false);
            setMensajeTalento('');
        } catch (err) {
            setError(mapearErrorApi(err, 'No fue posible guardar los cambios.'));
        } finally {
            setGuardando(false);
        }
    };

    const estadosSiguientes = ESTADOS_SUGERIDOS[detalle?.estado] || [];
    const talento = detalle?.talento;
    const cv = detalle?.cvCiego;
    const empresa = detalle?.empresa;
    const tieneContacto = !!(talento?.email || talento?.telefono);
    const derivando = estadoDestino === 'DerivadoEmpresa';
    // La bitácora indica si el cierre lo registró la empresa o la OMIL (T-08).
    const resultado = detalle?.bitacora?.some(b => b.actorRol === 'Empresa' && b.estadoNuevo === 'CerradoSinColocacion')
        ? DESCARTE_EMPRESA
        : ESTADOS_INTERMEDIACION[detalle?.estado];

    return (
        <div className="fixed inset-0 z-50 flex justify-end" role="presentation">
            <button
                type="button"
                aria-label="Cerrar detalle"
                onClick={onClose}
                className="absolute inset-0 bg-slate-950/50"
            />
            <aside
                role="dialog"
                aria-modal="true"
                aria-labelledby="intermediacion-drawer-title"
                className="relative flex h-full w-full max-w-2xl flex-col bg-[#F8FAFC] shadow-2xl"
            >
                <header className="flex items-start justify-between gap-4 bg-[#0F243E] px-5 py-5 text-white sm:px-7">
                    <div>
                        <p className="text-xs font-bold uppercase tracking-widest text-[#9ED3E2]">Gestión OMIL · Caso #{id}</p>
                        <h2 id="intermediacion-drawer-title" className="mt-1 text-xl font-black">
                            Ficha de intermediación
                        </h2>
                    </div>
                    <button type="button" onClick={onClose} className="rounded-lg p-2 text-white/80 hover:bg-white/10 hover:text-white" aria-label="Cerrar">
                        <X className="h-5 w-5" />
                    </button>
                </header>

                <div className="flex-1 space-y-4 overflow-y-auto p-4 sm:p-6">
                    {error && (
                        <div role="alert" className="flex gap-2 rounded-xl border border-red-200 bg-red-50 p-3 text-sm text-red-700">
                            <AlertCircle className="h-5 w-5 shrink-0" />{error}
                        </div>
                    )}
                    {mensaje && (
                        <div role="status" className="flex gap-2 rounded-xl border border-green-200 bg-green-50 p-3 text-sm text-green-800">
                            <CheckCircle className="h-5 w-5 shrink-0" />{mensaje}
                        </div>
                    )}
                    {cargando && !detalle ? (
                        <div className="flex items-center justify-center rounded-2xl bg-white p-12 text-sm text-slate-500">
                            <Loader2 className="mr-2 h-5 w-5 animate-spin" />Cargando ficha y verificando consentimientos…
                        </div>
                    ) : detalle ? (
                        <>
                            <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-white p-4 shadow-sm">
                                <div>
                                    <p className="font-mono text-xs font-bold uppercase text-slate-400">{cv?.codigoTalento}</p>
                                    <p className="mt-1 text-sm text-slate-500">
                                        Actualizado {fechaCompleta(detalle.fechaUltimaActualizacion)}
                                    </p>
                                </div>
                                <span className={`rounded-full px-3 py-1 text-xs font-bold ${resultado?.color || 'bg-slate-100 text-slate-700'}`}>
                                    {resultado?.label || detalle.estado}
                                </span>
                            </div>
                            {detalle.etapaEmpresa && (
                                <p className="text-sm text-slate-600">
                                    Etapa informada por la empresa: <strong>{ETAPAS_EMPRESA[detalle.etapaEmpresa]}</strong>
                                </p>
                            )}
                            {detalle.contactoCompartidoUtc && (
                                <p className="text-sm text-slate-600">
                                    Contacto del talento compartido con la empresa por <strong>{detalle.contactoCompartidoPor}</strong> el {fechaCompleta(detalle.contactoCompartidoUtc)}.
                                    {estadosSiguientes.length === 0
                                        ? ' El caso terminó: la empresa ya no lo ve.'
                                        : !detalle.contactoAutorizado && ' El talento retiró su autorización: la empresa ya no lo ve.'}
                                </p>
                            )}

                            <Ficha titulo="Identidad y contacto del talento">
                                <p className="text-lg font-black text-[#0F243E]">{talento?.nombreCompleto}</p>
                                <p className="mt-1 text-sm text-slate-600">RUN: {talento?.run}</p>
                                <div className="mt-3 flex flex-wrap gap-2">
                                    {talento?.telefono && (
                                        <a href={`tel:${talento.telefono}`} className="inline-flex items-center gap-2 rounded-lg border border-slate-200 px-3 py-2 text-sm font-semibold text-[#287A96] hover:bg-[#E8F4F7]">
                                            <Phone className="h-4 w-4" />{talento.telefono}
                                        </a>
                                    )}
                                    {talento?.email && (
                                        <a href={`mailto:${talento.email}`} className="inline-flex items-center gap-2 rounded-lg border border-slate-200 px-3 py-2 text-sm font-semibold text-[#287A96] hover:bg-[#E8F4F7]">
                                            <Mail className="h-4 w-4" />{talento.email}
                                        </a>
                                    )}
                                </div>
                            </Ficha>

                            <Ficha titulo="Empresa solicitante">
                                <p className="text-base font-bold text-[#0F243E]">{empresa?.razonSocial}</p>
                                <p className="mt-1 text-sm text-slate-600">{empresa?.rutEmpresa}</p>
                                <p className="mt-3 text-sm font-semibold text-slate-700">
                                    Contacto: {empresa?.nombreContacto}
                                </p>
                                <div className="mt-2 flex flex-wrap gap-3 text-sm">
                                    {empresa?.email && <a className="text-[#287A96] hover:underline" href={`mailto:${empresa.email}`}>{empresa.email}</a>}
                                    {empresa?.telefono
                                        ? <a className="text-[#287A96] hover:underline" href={`tel:${empresa.telefono}`}>{empresa.telefono}</a>
                                        : <span className="text-slate-500">Teléfono no informado</span>}
                                </div>
                                <div className="mt-4 rounded-xl bg-slate-50 p-3">
                                    <p className="text-xs font-bold uppercase text-slate-400">Cargo de referencia</p>
                                    <p className="mt-1 text-sm text-slate-700">{detalle.cargoReferencia || 'No especificado'}</p>
                                    <p className="mt-3 text-xs font-bold uppercase text-slate-400">Mensaje de la empresa</p>
                                    <p className="mt-1 whitespace-pre-line text-sm text-slate-700">{detalle.mensajeEmpresa || 'Sin mensaje.'}</p>
                                </div>
                            </Ficha>

                            <Ficha titulo="CV universal ciego">
                                <div className="space-y-5">
                                    <div className="flex flex-wrap items-start justify-between gap-3">
                                        <div>
                                            <p className="text-lg font-bold text-[#0F243E]">{cv?.carreraOcupacion}</p>
                                            <p className="mt-1 text-sm text-slate-500">
                                                {cv?.nivelEducacional} · {cv?.anosExperiencia} años de experiencia
                                            </p>
                                        </div>
                                        {cv?.discapacidadLey21015 && (
                                            <span className="rounded-full border border-purple-200 bg-purple-50 px-3 py-1 text-xs font-bold text-purple-800">
                                                Inclusión Ley 21.015
                                            </span>
                                        )}
                                    </div>
                                    {cv?.resumenLaboral && <p className="whitespace-pre-line text-sm leading-6 text-slate-700">{cv.resumenLaboral}</p>}
                                    <div>
                                        <h4 className="mb-2 flex items-center gap-2 text-xs font-black uppercase text-slate-400"><BriefcaseBusiness className="h-4 w-4" />Experiencia laboral</h4>
                                        <div className="space-y-2">
                                            {(cv?.experienciasLaborales || []).map((item, index) => (
                                                <article key={`${item.cargo}-${item.anioInicio}-${index}`} className="rounded-xl bg-slate-50 p-3">
                                                    <p className="text-xs text-slate-500">{item.empresa}</p>
                                                    <p className="font-bold text-[#0F243E]">{item.cargo}</p>
                                                    <p className="mt-1 text-xs text-slate-500">
                                                        {item.anioInicio} – {item.actualmenteTrabajando ? 'Actualidad' : item.anioTermino || 'Sin término'}
                                                    </p>
                                                    {item.descripcion && <p className="mt-2 whitespace-pre-line text-sm text-slate-700">{item.descripcion}</p>}
                                                </article>
                                            ))}
                                            {!cv?.experienciasLaborales?.length && <p className="text-sm text-slate-500">Sin experiencias registradas.</p>}
                                        </div>
                                    </div>
                                    <div>
                                        <h4 className="mb-2 text-xs font-black uppercase text-slate-400">Formación · institución omitida</h4>
                                        <ul className="space-y-2">
                                            {(cv?.antecedentesEducacionales || []).map((item, index) => (
                                                <li key={`${item.nivelEducacional}-${item.anioEgreso}-${index}`} className="rounded-xl bg-slate-50 p-3 text-sm">
                                                    <span className="font-bold text-[#0F243E]">{item.nivelEducacional}</span>
                                                    {item.carrera && <span className="text-slate-600"> · {item.carrera}</span>}
                                                    <span className="block text-xs text-slate-500">{item.enCurso ? 'En curso' : item.anioEgreso || 'Año no informado'}</span>
                                                </li>
                                            ))}
                                            {!cv?.antecedentesEducacionales?.length && <li className="text-sm text-slate-500">Sin formación registrada.</li>}
                                        </ul>
                                    </div>
                                    <div className="grid gap-4 sm:grid-cols-2">
                                        <div>
                                            <h4 className="mb-2 text-xs font-black uppercase text-slate-400">Cursos</h4>
                                            <ul className="space-y-1 text-sm text-slate-700">
                                                {(cv?.cursosComplementarios || []).map((item, index) => <li key={`${item.nombre}-${index}`}>{item.nombre} · {item.anioObtencion}</li>)}
                                                {!cv?.cursosComplementarios?.length && <li className="text-slate-500">Sin cursos registrados.</li>}
                                            </ul>
                                        </div>
                                        <div>
                                            <h4 className="mb-2 text-xs font-black uppercase text-slate-400">Idiomas</h4>
                                            <ul className="space-y-1 text-sm text-slate-700">
                                                {(cv?.idiomas || []).map((item, index) => <li key={`${item.nombre}-${index}`}>{item.nombre} · {item.nivel}</li>)}
                                                {!cv?.idiomas?.length && <li className="text-slate-500">Sin idiomas registrados.</li>}
                                            </ul>
                                        </div>
                                    </div>
                                    <div>
                                        <h4 className="mb-2 text-xs font-black uppercase text-slate-400">Conocimientos técnicos</h4>
                                        <div className="flex flex-wrap gap-2">
                                            {(cv?.competencias || []).map((item, index) => <span key={`${item}-${index}`} className="rounded-lg bg-[#E8F4F7] px-2.5 py-1 text-xs font-semibold text-[#0F243E]">{item}</span>)}
                                            {!cv?.competencias?.length && <span className="text-sm text-slate-500">Sin conocimientos registrados.</span>}
                                        </div>
                                    </div>
                                </div>
                            </Ficha>

                            {detalle.estado === 'DerivadoEmpresa' && !detalle.contactoCompartidoUtc && (
                                <Ficha titulo="Compartir contacto con la empresa">
                                    {detalle.contactoAutorizado && tieneContacto ? (
                                        <div className="space-y-3">
                                            <VistaContacto talento={talento} />
                                            <button type="button" disabled={guardando} onClick={() => actualizar(() => intermediacionOmilService.compartirContacto(id))}
                                                className="inline-flex items-center gap-2 rounded-xl bg-[#287A96] px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50">
                                                {guardando && <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />}Compartir contacto
                                            </button>
                                        </div>
                                    ) : (
                                        <SinContacto autorizado={detalle.contactoAutorizado} talentoId={talento.id} />
                                    )}
                                </Ficha>
                            )}

                            {estadosSiguientes.length > 0 && (
                                <Ficha titulo="Actualizar gestión">
                                    <form
                                        className="space-y-3"
                                        onSubmit={event => {
                                            event.preventDefault();
                                            if (!estadoDestino) return;
                                            actualizar(() => intermediacionOmilService.cambiarEstado(id, {
                                                estado: estadoDestino,
                                                observacion: observacionEstado.trim(),
                                                motivoCierre: estadoDestino === 'CerradoSinColocacion' ? motivoCierre.trim() : null,
                                                compartirContacto: derivando && compartirContacto,
                                            }));
                                        }}
                                    >
                                        <label className="block text-xs font-bold text-slate-600">
                                            Nuevo estado
                                            <select value={estadoDestino} onChange={event => setEstadoDestino(event.target.value)} required className="mt-1 w-full rounded-xl border border-slate-200 px-3 py-2.5 text-sm">
                                                <option value="">Selecciona una transición</option>
                                                {estadosSiguientes.map(estado => <option key={estado} value={estado}>{ESTADOS_INTERMEDIACION[estado].label}</option>)}
                                            </select>
                                        </label>
                                        <label className="block text-xs font-bold text-slate-600">
                                            Observación obligatoria
                                            <textarea value={observacionEstado} onChange={event => setObservacionEstado(event.target.value)} required minLength={3} maxLength={1500} rows={3} className="mt-1 w-full rounded-xl border border-slate-200 px-3 py-2.5 text-sm" />
                                        </label>
                                        {derivando && (detalle.contactoAutorizado && tieneContacto ? (
                                            <div className="rounded-xl border border-slate-200 bg-slate-50 p-3 text-sm text-slate-700">
                                                <label className="flex items-start gap-2 font-semibold">
                                                    <input type="checkbox" checked={compartirContacto} onChange={event => setCompartirContacto(event.target.checked)} className="mt-1" />
                                                    Compartir los datos de contacto con {empresa?.razonSocial}
                                                </label>
                                                {compartirContacto && (
                                                    <div className="mt-2 pl-5 text-xs text-slate-600">
                                                        <VistaContacto talento={talento} />
                                                    </div>
                                                )}
                                            </div>
                                        ) : (
                                            <SinContacto autorizado={detalle.contactoAutorizado} talentoId={talento.id}>
                                                {' '}Si derivas ahora, la empresa no recibirá sus datos; podrás compartirlos después.
                                            </SinContacto>
                                        ))}
                                        {estadoDestino === 'CerradoSinColocacion' && (
                                            <label className="block text-xs font-bold text-slate-600">
                                                Motivo de cierre (mínimo 10 caracteres)
                                                <textarea value={motivoCierre} onChange={event => setMotivoCierre(event.target.value)} required minLength={10} maxLength={500} rows={2} className="mt-1 w-full rounded-xl border border-slate-200 px-3 py-2.5 text-sm" />
                                            </label>
                                        )}
                                        <button type="submit" disabled={guardando || !estadoDestino || observacionEstado.trim().length < 3 || (estadoDestino === 'CerradoSinColocacion' && motivoCierre.trim().length < 10)} className="inline-flex items-center gap-2 rounded-xl bg-[#4198B4] px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50">
                                            {guardando && <Loader2 className="h-4 w-4 animate-spin" />}Guardar estado
                                        </button>
                                    </form>
                                </Ficha>
                            )}

                            {!['Colocado', 'CerradoSinColocacion'].includes(detalle.estado) && (
                                <Ficha titulo="Agregar gestión a la bitácora">
                                    <form
                                        className="space-y-3"
                                        onSubmit={event => {
                                            event.preventDefault();
                                            actualizar(() => intermediacionOmilService.agregarBitacora(id, {
                                                tipoAccion,
                                                observacion: observacionBitacora.trim(),
                                                mensajeTalento: avisarTalento ? mensajeTalento.trim() : null,
                                            }));
                                        }}
                                    >
                                        <div className="grid gap-3 sm:grid-cols-[10rem_1fr]">
                                            <label className="text-xs font-bold text-slate-600">
                                                Tipo de gestión
                                                <select value={tipoAccion} onChange={event => setTipoAccion(event.target.value)} className="mt-1 w-full rounded-xl border border-slate-200 px-3 py-2.5 text-sm">
                                                    {['Llamada', 'Correo', 'WhatsApp', 'Otro'].map(tipo => <option key={tipo} value={tipo}>{tipo}</option>)}
                                                </select>
                                            </label>
                                            <label className="text-xs font-bold text-slate-600">
                                                Observación
                                                <textarea value={observacionBitacora} onChange={event => setObservacionBitacora(event.target.value)} required minLength={3} maxLength={1500} rows={2} className="mt-1 w-full rounded-xl border border-slate-200 px-3 py-2.5 text-sm" />
                                            </label>
                                        </div>
                                        <label className="flex items-start gap-2 text-sm text-slate-700">
                                            <input type="checkbox" checked={avisarTalento} onChange={event => setAvisarTalento(event.target.checked)} className="mt-1" />
                                            Enviar también una actualización al talento
                                        </label>
                                        {avisarTalento && (
                                            <label className="block text-xs font-bold text-slate-600">
                                                Mensaje visible al talento
                                                <textarea
                                                    value={mensajeTalento}
                                                    onChange={event => setMensajeTalento(event.target.value)}
                                                    required
                                                    minLength={3}
                                                    maxLength={1000}
                                                    rows={2}
                                                    className="mt-1 w-full rounded-xl border border-slate-200 px-3 py-2.5 text-sm"
                                                />
                                                <span className="mt-1 block font-normal text-slate-500">
                                                    Se enviará como aviso; la observación anterior seguirá siendo interna.
                                                </span>
                                            </label>
                                        )}
                                        <button type="submit" disabled={guardando || observacionBitacora.trim().length < 3 || (avisarTalento && mensajeTalento.trim().length < 3)} className="inline-flex items-center gap-2 rounded-xl border border-[#4198B4] px-4 py-2.5 text-sm font-bold text-[#287A96] disabled:opacity-50">
                                            {guardando && <Loader2 className="h-4 w-4 animate-spin" />}Registrar gestión
                                        </button>
                                    </form>
                                </Ficha>
                            )}

                            <Ficha titulo="Mensajes con la empresa">
                                <p className="mb-3 text-xs text-slate-500">
                                    La empresa ve estos mensajes: no incluyas nombre, RUN ni datos de contacto del talento. El contacto solo se comparte al derivar.
                                </p>
                                <Conversacion cargar={cargarMensajes} enviar={enviarMensaje} rolPropio="AdminOMIL"
                                    etiqueta="Mensajes con la empresa" puedeEscribir={estadosSiguientes.length > 0} />
                            </Ficha>

                            <Ficha titulo="Bitácora cronológica">
                                {detalle.bitacora?.length
                                    ? <TimelineBitacora entradas={detalle.bitacora} />
                                    : <p className="text-sm text-slate-500">Aún no hay eventos registrados.</p>}
                            </Ficha>
                        </>
                    ) : null}
                </div>
            </aside>
        </div>
    );
};

export default IntermediacionDetalleDrawer;
