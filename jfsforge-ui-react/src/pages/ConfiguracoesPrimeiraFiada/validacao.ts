import { formatar } from "./caminhos";
import type { Configuracao, DescricaoDeCampo } from "./tipos";

/** Erros por caminho ("ForaDoModulo.JuntaMinimaIdealCm" → mensagem). Vazio = pode salvar. */
export type Erros = Record<string, string>;

export const LIMITES_DOS_INTEIROS: Record<string, [number, number]> = {
  MaximoPorTrecho: [0, 6],
  EspeciaisPorTrecho: [1, 6],
  EspeciaisNoMeio: [0, 3],
};

export function validar(configuracao: Configuracao, campos: Record<string, DescricaoDeCampo>): Erros {
  const erros: Erros = {};

  // Campos com faixa definida no Core.
  for (const [caminho, campo] of Object.entries(campos)) {
    const valor = caminho.split(".").reduce<unknown>((atual, chave) => (atual as Record<string, unknown>)?.[chave], configuracao);
    if (typeof valor !== "number" || Number.isNaN(valor)) erros[caminho] = "Informe um número.";
    else if (valor < campo.Minimo || valor > campo.Maximo)
      erros[caminho] = `Entre ${formatar(campo.Minimo)} e ${formatar(campo.Maximo)}${campo.Unidade ? " " + campo.Unidade : ""}.`;
  }

  // Coerência da faixa das juntas.
  const fora = configuracao.ForaDoModulo;
  if (fora.JuntaMinimaIdealCm > fora.JuntaMaximaIdealCm)
    erros["ForaDoModulo.JuntaMaximaIdealCm"] ??= "A junta máxima ideal não pode ser menor que a mínima ideal.";
  if (fora.JuntaMinimaAceitaCm > fora.JuntaMinimaIdealCm)
    erros["ForaDoModulo.JuntaMinimaAceitaCm"] ??= "A mínima aceita não pode passar da mínima ideal.";
  if (fora.JuntaMaximaAceitaCm < fora.JuntaMaximaIdealCm)
    erros["ForaDoModulo.JuntaMaximaAceitaCm"] ??= "A máxima aceita não pode ser menor que a máxima ideal.";

  // Avançado: custos e pesos não negativos; inteiros dentro da faixa.
  for (const [linhaId, ajustes] of Object.entries(configuracao.Linhas)) {
    for (const [comprimento, peca] of Object.entries(ajustes.Pecas)) {
      for (const [chave, valor] of Object.entries(peca)) {
        const caminho = `Linhas.${linhaId}.Pecas.${comprimento}.${chave}`;
        if (typeof valor !== "number") continue;
        if (Number.isNaN(valor)) erros[caminho] = "Informe um número.";
        else if (chave in LIMITES_DOS_INTEIROS) {
          const [minimo, maximo] = LIMITES_DOS_INTEIROS[chave];
          if (!Number.isInteger(valor) || valor < minimo || valor > maximo) erros[caminho] = `Inteiro de ${minimo} a ${maximo}.`;
        } else if (valor < 0) erros[caminho] = "Não pode ser negativo.";
      }
    }
    for (const [chave, valor] of Object.entries(ajustes.Pesos)) {
      if (Number.isNaN(valor)) erros[`Linhas.${linhaId}.Pesos.${chave}`] = "Informe um número.";
      else if (valor < 0) erros[`Linhas.${linhaId}.Pesos.${chave}`] = "Não pode ser negativo.";
    }
    for (const [chave, valor] of Object.entries(ajustes.Limites)) {
      const [minimo, maximo] = LIMITES_DOS_INTEIROS[chave] ?? [0, 99];
      if (!Number.isInteger(valor) || valor < minimo || valor > maximo)
        erros[`Linhas.${linhaId}.Limites.${chave}`] = `Inteiro de ${minimo} a ${maximo}.`;
    }
  }

  for (const [regraId, ajuste] of Object.entries(configuracao.Regras)) {
    if (Number.isNaN(ajuste.Peso) || ajuste.Peso < 0) erros[`Regras.${regraId}.Peso`] = "Multiplicador não pode ser negativo.";
  }

  return erros;
}
