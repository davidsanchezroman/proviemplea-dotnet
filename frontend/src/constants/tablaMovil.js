// Tablas como tarjetas apiladas bajo 1024 px (BL-120). Solo clases max-lg:,
// así el escritorio no cambia. Los role explícitos conservan la semántica de
// tabla en navegadores que la pierden al cambiar el display (WebKit).
// ponytail: probado solo en Chromium (E2E móvil con Pixel 7); revisar en Safari
// iOS con VoiceOver antes del piloto.
export const tablaMovil = 'max-lg:block';
// La cabecera queda solo para lectores de pantalla; la vista usa data-label.
export const cabeceraMovil = 'max-lg:sr-only';
export const cuerpoMovil = 'max-lg:block';
export const filaMovil = 'max-lg:block max-lg:px-4 max-lg:py-3';
export const celdaMovil = 'max-lg:block max-lg:px-0 max-lg:py-1';
// Rótulo visible en móvil a partir de data-label (reemplaza la cabecera oculta).
export const rotuloMovil = 'max-lg:before:block max-lg:before:content-[attr(data-label)] max-lg:before:text-[10px] max-lg:before:font-black max-lg:before:uppercase max-lg:before:tracking-wider max-lg:before:text-slate-400';
