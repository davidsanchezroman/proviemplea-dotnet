import { Link } from 'react-router-dom';
import { AlertCircle } from 'lucide-react';
import Navbar from '../../components/layout/Navbar';
import Sidebar from '../../components/layout/Sidebar';
import AntecedentesPanel from '../../components/talento/AntecedentesPanel';
import { talentoService } from '../../services/api';

const Antecedentes = () => {
    return (
        <div className="min-h-screen bg-[#F8FAFC]">
            <Navbar />
            <div className="mx-auto max-w-7xl px-4 py-8 sm:px-6 lg:px-8">
                <div className="flex gap-8">
                    <Sidebar />
                    <main className="min-w-0 flex-1 max-lg:pb-20 space-y-6">
                        <header className="flex flex-col justify-between gap-4 sm:flex-row sm:items-center">
                            <div>
                                <h1 className="text-2xl font-black text-[#0F243E]">Antecedentes educacionales y laborales</h1>
                                <p className="mt-1 text-sm text-slate-500">
                                    Agrega varios registros; cada uno se guarda como antecedente independiente de tu CV ciego.
                                </p>
                            </div>
                            <Link to="/talento/perfil" className="text-sm font-semibold text-[#287A96] hover:underline">
                                Volver a mi perfil
                            </Link>
                        </header>

                        <AntecedentesPanel servicio={talentoService} sinPerfil={
                                <section className="rounded-2xl border border-slate-100 bg-white p-8 text-center shadow-sm">
                                    <AlertCircle className="mx-auto mb-3 h-10 w-10 text-amber-500" />
                                    <h2 className="font-bold text-[#0F243E]">Primero crea tu perfil profesional</h2>
                                    <p className="mx-auto mt-2 max-w-xl text-sm leading-6 text-slate-500">
                                        Los estudios y experiencias se guardan dentro de tu perfil laboral.
                                        Completa los datos básicos y vuelve aquí para agregar tus antecedentes.
                                    </p>
                                    <Link to="/talento/completar-perfil" className="mt-5 inline-flex rounded-xl bg-[#4198B4] px-5 py-3 text-sm font-bold text-white">
                                        Completar perfil profesional
                                    </Link>
                                </section>
                        } />
                    </main>
                </div>
            </div>
        </div>
    );
};

export default Antecedentes;
