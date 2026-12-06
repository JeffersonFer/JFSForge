export const formatar = (numero: number) => numero.toLocaleString("pt-BR", { maximumFractionDigits: 1 });

/** Lista curta de textos: "a, b e c". */
export function juntar(itens: string[]): string {
  if (itens.length <= 1) return itens.join("");
  return `${itens.slice(0, -1).join(", ")} e ${itens[itens.length - 1]}`;
}

/** "1 parede" / "3 paredes". */
export const contar = (quantidade: number, singular: string, plural = `${singular}s`) =>
  `${quantidade} ${quantidade === 1 ? singular : plural}`;
