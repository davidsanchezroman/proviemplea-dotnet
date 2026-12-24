import { Navigate } from 'react-router-dom';
import CambiarContrasenaForm from '../../components/privacy/CambiarContrasenaForm';
import { useAuth } from '../../context/AuthContext';

// T-07: primer ingreso con la clave que entregó la OMIL. La API no permite nada más hasta cambiarla.
const CambiarClaveTemporal = () => {
    const { usuario, claveCambiada, logout, getDashboardRuta } = useAuth();

    if (!usuario?.debeCambiarClave) return <Navigate to={getDashboardRuta()} replace />;

    return (
        <main className="flex min-h-screen items-center justify-center bg-[#F8FAFC] p-6">
            <div className="w-full max-w-3xl space-y-4">
                <h1 className="text-2xl font-black text-[#0F243E]">Crea tu propia contraseña</h1>
                <p className="text-sm text-slate-600">Ingresaste con la clave temporal que te entregó la OMIL. Escríbela abajo como contraseña actual y elige una nueva que solo tú conozcas.</p>
                <CambiarContrasenaForm alCambiar={claveCambiada} />
                <button type="button" onClick={logout} className="text-sm font-semibold text-slate-600 hover:underline">Cerrar sesión</button>
            </div>
        </main>
    );
};

export default CambiarClaveTemporal;
