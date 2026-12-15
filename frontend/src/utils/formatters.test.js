import { describe, expect, it } from 'vitest';
import { aFecha, formatearFechaRelativa } from './formatters';

describe('fechas de la API', () => {
    it('lee como UTC las fechas sin zona y respeta las que la traen', () => {
        const esperado = Date.UTC(2026, 11, 13, 21, 30);
        expect(aFecha('2026-12-13T21:30:00').getTime()).toBe(esperado);
        expect(aFecha('2026-12-13T21:30:00.0000000').getTime()).toBe(esperado);
        expect(aFecha('2026-12-13T21:30:00Z').getTime()).toBe(esperado);
        expect(aFecha('2026-12-13T18:30:00-03:00').getTime()).toBe(esperado);
    });

    it('muestra Hoy para algo recién creado, aunque el reloj del equipo esté atrasado', () => {
        const sinZona = (ms) => new Date(Date.now() + ms).toISOString().replace('Z', '');
        expect(formatearFechaRelativa(sinZona(0))).toBe('Hoy');
        expect(formatearFechaRelativa(sinZona(60_000))).toBe('Hoy');
        expect(formatearFechaRelativa(sinZona(-25 * 3_600_000))).toBe('Hace 1 día');
    });
});
