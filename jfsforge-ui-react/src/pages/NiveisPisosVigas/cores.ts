/* Conversão entre "#RRGGBB" e os canais R, G, B (0–255). */

export type Rgb = { r: number; g: number; b: number };

const HEX = /^#?([0-9a-f]{6})$/i;

export const ehHex = (texto: string) => HEX.test(texto.trim());

/** "#RRGGBB" (com ou sem #) → canais; inválido = cinza médio. */
export function paraRgb(hex: string): Rgb {
  const achado = HEX.exec(hex.trim());
  if (!achado) return { r: 128, g: 128, b: 128 };
  const valor = parseInt(achado[1], 16);
  return { r: (valor >> 16) & 255, g: (valor >> 8) & 255, b: valor & 255 };
}

export const paraHex = ({ r, g, b }: Rgb) =>
  "#" + [r, g, b].map((canal) => canal.toString(16).padStart(2, "0")).join("").toUpperCase();

/** Texto digitado num canal → 0–255 (vazio ou inválido = 0). */
export const canal = (texto: string) => Math.min(255, Math.max(0, Math.round(Number(texto) || 0)));
