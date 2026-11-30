// Leitura e alteração de valores pelo caminho no objeto (ex.: ["ForaDoModulo", "JuntaMinimaIdealCm"]), sem mutar o original.

export type Caminho = (string | number)[];

export function obter(objeto: unknown, caminho: Caminho): unknown {
  let atual: unknown = objeto;
  for (const chave of caminho) {
    if (atual === null || typeof atual !== "object") return undefined;
    atual = (atual as Record<string, unknown>)[String(chave)];
  }
  return atual;
}

export function definir<T>(objeto: T, caminho: Caminho, valor: unknown): T {
  const copia = structuredClone(objeto) as unknown as Record<string, unknown>;
  let atual = copia;
  caminho.slice(0, -1).forEach((chave) => {
    const proximo = atual[String(chave)];
    if (proximo === null || typeof proximo !== "object") atual[String(chave)] = {};
    atual = atual[String(chave)] as Record<string, unknown>;
  });
  atual[String(caminho[caminho.length - 1])] = valor;
  return copia as unknown as T;
}

export function iguais(primeiro: unknown, segundo: unknown): boolean {
  return JSON.stringify(primeiro) === JSON.stringify(segundo);
}

/** Número com vírgula e sem casas inúteis (ex.: 0,5 · 20 · 10000). */
export function formatar(numero: number | null | undefined): string {
  if (numero === null || numero === undefined || Number.isNaN(numero)) return "—";
  return numero.toLocaleString("pt-BR", { maximumFractionDigits: 3 });
}
