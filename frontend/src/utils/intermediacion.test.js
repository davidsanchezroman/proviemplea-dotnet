import { describe, expect, it } from 'vitest';
import { ESTADOS_SUGERIDOS, esEstadoFinalIntermediacion } from './intermediacion';

describe('transiciones de intermediación OMIL', () => {
    it('solo ofrece transiciones admitidas por el backend', () => {
        expect(ESTADOS_SUGERIDOS.NuevaSolicitud).toEqual(['EnGestion', 'CerradoSinColocacion']);
        expect(ESTADOS_SUGERIDOS.EnGestion).toEqual(['DerivadoEmpresa', 'CerradoSinColocacion']);
        expect(ESTADOS_SUGERIDOS.DerivadoEmpresa).toEqual(['Colocado', 'CerradoSinColocacion']);
    });

    it('no permite continuar un caso finalizado', () => {
        expect(esEstadoFinalIntermediacion('Colocado')).toBe(true);
        expect(esEstadoFinalIntermediacion('CerradoSinColocacion')).toBe(true);
        expect(ESTADOS_SUGERIDOS.Colocado).toEqual([]);
        expect(ESTADOS_SUGERIDOS.CerradoSinColocacion).toEqual([]);
    });
});
