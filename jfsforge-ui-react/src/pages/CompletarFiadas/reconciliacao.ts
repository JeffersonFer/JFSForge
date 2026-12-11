// A conta da pilha de fiadas feita no cliente (recálculo ao vivo). O Core refaz de forma autoritativa ao confirmar.
import type { CardDeAltura, FiadaPlanejada, Interferencia, ModoInterferencia } from "./tipos";

/** Sobra desprezível (arredondamento): abaixo disto, considera que bate. */
export const TOLERANCIA_CM = 0.5;

/** Altura total de uma fiada (bloco + junta), em cm. */
export function alturaDaFiada(fiada: FiadaPlanejada, card: CardDeAltura): number {
  if (fiada.tipo === "normal") return card.AlturaDaFiadaCm;
  if (fiada.tipo === "bloco11") return card.BlocoDe11Cm + card.JuntaCm;
  return (fiada.alturaBlocoCm || 0) + card.JuntaCm;
}

const arredondar = (valor: number) => Math.round(valor * 10) / 10;

/** Modo efetivo de uma interferência: o que o usuário escolheu ou, na falta, o sugerido pelo motor. */
function modoDe(interf: Interferencia, modos: Record<string, ModoInterferencia>): ModoInterferencia {
  return modos[interf.Id] ?? interf.Modo;
}

/** Índice da fiada cujo intervalo natural contém a base da laje — onde a interferência encosta. */
function fiadaDaInterferencia(interf: Interferencia, fiadas: FiadaPlanejada[], card: CardDeAltura): number {
  let base = 0;
  for (let i = 0; i < fiadas.length; i++) {
    const topo = base + alturaDaFiada(fiadas[i], card);
    if (interf.BaseCm < topo - 1e-9) return i;
    base = topo;
  }
  return Math.max(0, fiadas.length - 1);
}

/**
 * Cota da base de cada fiada, de baixo para cima (bases[0] = 0), com as interferências "nascer sobre a laje" aplicadas:
 * a fiada onde a laje encosta sobe para topo da laje + junta e as de cima sobem junto. "Cortar" não mexe nas cotas.
 */
export function basesDasFiadas(
  fiadas: FiadaPlanejada[],
  card: CardDeAltura,
  interferencias: Interferencia[] = [],
  modos: Record<string, ModoInterferencia> = {},
): number[] {
  const alvoPorFiada = new Map<number, number>();
  for (const interf of interferencias) {
    if (modoDe(interf, modos) !== "nascer") continue;
    const i = fiadaDaInterferencia(interf, fiadas, card);
    // Nasce no topo da laje e alinha como a 1ª fiada à base da parede (sem somar junta: o copiador reproduz o deslocamento da 1ª).
    const alvo = interf.TopoCm;
    alvoPorFiada.set(i, Math.max(alvoPorFiada.get(i) ?? 0, alvo));
  }

  const bases: number[] = [];
  let baseNatural = 0;
  let deslocamento = 0;
  for (let i = 0; i < fiadas.length; i++) {
    let base = baseNatural + deslocamento;
    const alvo = alvoPorFiada.get(i);
    if (alvo !== undefined && alvo > base) {
      deslocamento += alvo - base;
      base = alvo;
    }
    bases.push(arredondar(base));
    baseNatural += alturaDaFiada(fiadas[i], card);
  }
  return bases;
}

/** Altura acumulada da pilha, em cm (topo da última fiada), já com o deslocamento das interferências. */
export function totalDaPilha(
  fiadas: FiadaPlanejada[],
  card: CardDeAltura,
  interferencias: Interferencia[] = [],
  modos: Record<string, ModoInterferencia> = {},
): number {
  if (fiadas.length === 0) return 0;
  const bases = basesDasFiadas(fiadas, card, interferencias, modos);
  return arredondar(bases[bases.length - 1] + alturaDaFiada(fiadas[fiadas.length - 1], card));
}

export type Reconciliacao = {
  totalCm: number;
  diffCm: number;
  estado: "bate" | "falta" | "passa";
};

export function reconciliar(
  fiadas: FiadaPlanejada[],
  card: CardDeAltura,
  interferencias: Interferencia[] = [],
  modos: Record<string, ModoInterferencia> = {},
): Reconciliacao {
  const totalCm = totalDaPilha(fiadas, card, interferencias, modos);
  const diffCm = arredondar(totalCm - card.AlturaCm);
  const estado = Math.abs(diffCm) <= TOLERANCIA_CM ? "bate" : diffCm < 0 ? "falta" : "passa";
  return { totalCm, diffCm, estado };
}

/** Uma fiada personalizada é válida quando a altura do bloco está entre o mínimo e 19 cm. */
export function customInvalida(fiada: FiadaPlanejada, card: CardDeAltura): boolean {
  if (fiada.tipo !== "custom") return false;
  const h = fiada.alturaBlocoCm;
  return Number.isNaN(h) || h < card.MenorBlocoCm || h > 19;
}
