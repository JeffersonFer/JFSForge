/* Regras de detalhe pelo nome: as mesmas contas do Revit (RegrasDeDetalhePeloNome), para avisar antes de salvar. */

/** Como o Revit compara no filtro "contém": sem espaços nas pontas e sem diferença de maiúsculas (acentos contam). */
export const comoORevit = (texto: string) => texto.trim().toLowerCase();

/**
 * A regra de detalhe que pegaria os nomes das elevações de parede (prefixo + número, como o Renumerar dá): contida no
 * prefixo ("PAR", "AR") ou fim do prefixo seguido de número ("R1", "PAR12", "3"). Mesma regra do Revit; null se nenhuma.
 */
export const problemaComPrefixos = (regras: string[], prefixos: string[]) => {
  for (const regra of regras.map((texto) => texto.trim()).filter(Boolean)) {
    const minuscula = regra.toLowerCase();
    const comNumero = /^(.*?)[0-9]+$/.exec(minuscula);
    const prefixo = prefixos.map((texto) => texto.trim()).filter(Boolean).find((texto) =>
      texto.toLowerCase().includes(minuscula) || (comNumero !== null && texto.toLowerCase().endsWith(comNumero[1])));
    if (prefixo)
      return `A regra "${regra}" pegaria as elevações de parede com o prefixo "${prefixo}" (${prefixo}1, ${prefixo}2...), que virariam detalhe. Use um texto que não apareça nesses nomes.`;
  }
  return null;
};
