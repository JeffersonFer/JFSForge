// Validação na janela, com as mesmas faixas do Core (vêm nos metadados). O Core valida de novo ao salvar.
import { formatar, obter, type Caminho } from "./caminhos";
import type { Configuracao, DescricaoDeCampo, MetadadosDaJanela } from "./tipos";

/** Erros por caminho ("ForaDoModulo.JuntaMinimaIdealCm" → mensagem). Vazio = pode salvar. */
export type Erros = Record<string, string>;

/**
 * Faixa de um campo pelo caminho. Os campos das linhas de blocos têm a mesma faixa em toda linha e peça, por isso o
 * Core manda uma descrição por nome (ex.: "Linhas.14x39.Pecas.39.NoTrecho" → CamposDaPeca.NoTrecho).
 */
export function descricaoDoCampo(metadados: MetadadosDaJanela, caminho: Caminho): DescricaoDeCampo | undefined {
  const [raiz, , secao, ...resto] = caminho.map(String);
  if (raiz === "Linhas") {
    if (secao === "Pecas") return metadados.CamposDaPeca[resto[1]];
    if (secao === "Pesos") return metadados.CamposDosPesos[resto[0]];
    if (secao === "Limites") return metadados.CamposDosLimites[resto[0]];
  }
  return metadados.Campos[caminho.join(".")];
}

/** Mensagem de erro do valor na faixa, ou undefined se está certo. */
export function erroDaFaixa(valor: unknown, campo: DescricaoDeCampo): string | undefined {
  if (typeof valor !== "number" || Number.isNaN(valor)) return "Informe um número.";
  const foraDaFaixa = valor < campo.Minimo || valor > campo.Maximo;
  if (campo.Inteiro && (foraDaFaixa || !Number.isInteger(valor))) return `Inteiro de ${formatar(campo.Minimo)} a ${formatar(campo.Maximo)}.`;
  if (foraDaFaixa) return `Entre ${formatar(campo.Minimo)} e ${formatar(campo.Maximo)}${campo.Unidade ? " " + campo.Unidade : ""}.`;
  return undefined;
}

export function validar(configuracao: Configuracao, metadados: MetadadosDaJanela): Erros {
  const erros: Erros = {};
  const conferir = (caminho: Caminho, campo: DescricaoDeCampo | undefined) => {
    if (!campo) return;
    const erro = erroDaFaixa(obter(configuracao, caminho), campo);
    if (erro) erros[caminho.join(".")] = erro;
  };

  // Campos gerais.
  for (const [caminho, campo] of Object.entries(metadados.Campos)) conferir(caminho.split("."), campo);

  // Campos das linhas de blocos (mesma faixa em toda linha e peça). Custo null = peça proibida ali, não é erro.
  for (const [linha, ajustes] of Object.entries(configuracao.Linhas)) {
    for (const [comprimento, peca] of Object.entries(ajustes.Pecas))
      for (const [chave, campo] of Object.entries(metadados.CamposDaPeca))
        if (peca[chave as keyof typeof peca] !== null) conferir(["Linhas", linha, "Pecas", comprimento, chave], campo);
    for (const [chave, campo] of Object.entries(metadados.CamposDosPesos)) conferir(["Linhas", linha, "Pesos", chave], campo);
    for (const [chave, campo] of Object.entries(metadados.CamposDosLimites)) conferir(["Linhas", linha, "Limites", chave], campo);
  }

  // Coerência da faixa das juntas.
  const fora = configuracao.ForaDoModulo;
  if (fora.JuntaMinimaIdealCm > fora.JuntaMaximaIdealCm)
    erros["ForaDoModulo.JuntaMaximaIdealCm"] ??= "A junta máxima ideal não pode ser menor que a mínima ideal.";
  if (fora.JuntaMinimaAceitaCm > fora.JuntaMinimaIdealCm)
    erros["ForaDoModulo.JuntaMinimaAceitaCm"] ??= "A mínima aceita não pode passar da mínima ideal.";
  if (fora.JuntaMaximaAceitaCm < fora.JuntaMaximaIdealCm)
    erros["ForaDoModulo.JuntaMaximaAceitaCm"] ??= "A máxima aceita não pode ser menor que a máxima ideal.";

  // Multiplicador das regras.
  for (const [regraId, ajuste] of Object.entries(configuracao.Regras))
    if (Number.isNaN(ajuste.Peso) || ajuste.Peso < 0) erros[`Regras.${regraId}.Peso`] = "Multiplicador não pode ser negativo.";

  return erros;
}
