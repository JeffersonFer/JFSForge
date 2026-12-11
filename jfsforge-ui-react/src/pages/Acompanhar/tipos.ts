/* Contrato da janela "Acompanhar" com o Revit (mensagens e dados). */

export type Peca = { comprimento: number; modulo: boolean; entreNos: boolean; pontasSoltas: boolean };
/** deslocamentoMaximoDoTCm: limite da peça de T (Limites da linha); ausente na linha sem peça de T. */
export type LinhaData = { id: string; rotulo: string; pecas: Peca[]; deslocamentoMaximoDoTCm?: number | null };

/**
 * Quantitativo de alvenaria do pavimento. Área de parede = área dos blocos (enrijecedores "BE", "Área do Bloco") +
 * área das aberturas estruturais (largura × altura bruta). Aço = "Massa" das barras verticais + horizontais.
 * Graute = "Volume" dos pilaretes + grautes horizontais. Aço e graute: null enquanto não forem calculados.
 * Os campos de detalhe (blocos/aberturas e o que ficou sem medida) só vêm do Revit.
 */
export type QuantitativoAlvenaria = {
  areaM2: number;
  acoKg?: number | null;
  grauteM3?: number | null;
  areaDosBlocosM2?: number;
  areaDasAberturasM2?: number;
  blocosSemArea?: number;
  aberturasSemMedida?: number;
  acoVerticalKg?: number | null;
  acoHorizontalKg?: number | null;
  barrasSemMassa?: number;
  grauteDosPilaretesM3?: number | null;
  grauteHorizontalM3?: number | null;
  grautesSemVolume?: number;
};

/**
 * Um instantâneo. contagens[idDaLinha][comprimento] = quantidade de blocos.
 * alvenaria: opcional, os registros antigos (antes das taxas) não têm. Um arquivo = um pavimento, então é um
 * quantitativo só, calculado de três formas: real (o que está modelado), simulado sem blocos e simulado de
 * pilaretes. Os simulados são opcionais (podem não ter sido calculados).
 */
export type Registro = {
  momento: string;
  data: string;
  contagens: Record<string, Record<string, number>>;
  alvenaria?: Alvenaria;
};

export type FormaDeCalculo = "real" | "semBlocos" | "pilaretes";
export type Alvenaria = { real: QuantitativoAlvenaria } & Partial<Record<Exclude<FormaDeCalculo, "real">, QuantitativoAlvenaria | null>>;

/** Portas e janelas na modulação: as mesmas opções das configurações das fiadas (gravadas na configuração do projeto). */
export type OpcoesDeAberturas = { considerarNaModulacao: boolean; compensadoresSobJanelas: boolean };

/** Desenvolvedor › Ler parede: o arquivo JSON gravado e um resumo (parede e quantos elementos de cada classe). */
export type LeituraDeParede = { arquivo: string; resumo: string };

export type MensagemDoRevit =
  | { tipo: "estado"; linhas: LinhaData[]; historico: Registro[]; aberturas?: OpcoesDeAberturas }
  | { tipo: "erro"; mensagem: string }
  | { tipo: "leitura"; arquivo: string; resumo: string }
  | { tipo: "leituraCancelada" };

export type MensagemParaORevit =
  | { tipo: "carregar" }
  | { tipo: "atualizar" }
  | { tipo: "limpar" }
  | { tipo: "alternarUso"; linha: string; comprimento: number; campo: "entreNos" | "pontasSoltas"; ligado: boolean }
  | { tipo: "configAberturas"; campo: keyof OpcoesDeAberturas; ligado: boolean }
  | { tipo: "configDeslocamentoDoT"; linha: string; valor: number }
  | { tipo: "lerParede" }
  | { tipo: "lerParedes" }
  | { tipo: "abrirLeitura"; arquivo: string };
