/** Tipos, padrões e mensagens da janela "Armador de Paredes". A lógica dos casos fica em casos.ts. */

/** externa: no perímetro externo do pavimento (todas as paredes do pavimento entram na conta) · indefinida: não classificada (ex.: parede curva). */
export type PosicaoDaParede = "externa" | "interna" | "indefinida";

export type ParedeLida = { id: number; nome: string; nivel: string; alturaCm: number; portas: number; janelas: number; posicao: PosicaoDaParede };

/**
 * Cota de uma cinta, medida da base da parede (cm). soNoTrechoExterno: em parede só em parte no perímetro externo, a
 * cinta fica só nos trechos externos (a barra termina no nó, como num L); desligado, vai na parede inteira.
 */
export type CotaDeCinta = { cm: number; blocos: number[]; soNoTrechoExterno: boolean };

export type ResultadoDoCaso = {
  casoId: string;
  /** True se o caso ficou com aço no modelo depois deste processamento. */
  processado: boolean;
  /** Nenhuma parede do caso foi armada: todas têm aço horizontal em grupo (nada foi mexido nelas). */
  impedido: boolean;
  cintas: number;
  vergas: number;
  contravergas: number;
  /** Barras de lintel (aço do lintel). */
  linteis: number;
  blocosMarcados: number;
  blocosEmGrupo: number;
  aberturasNaCotaDaCinta: number;
  /** Aço horizontal que já estava nas paredes, apagado antes de armar (a limpeza). */
  acosApagados: number;
  /** Emendas com transpasse (barras acima do comprimento máximo divididas). */
  emendas: number;
  erros: string[];
};

/** De que altura (e posição) é um caso gerado por altura; null num caso personalizado. */
export type ChaveDoCaso = { alturaCm: number; posicao: PosicaoDaParede | null };

export type Caso = {
  id: string;
  nome: string;
  /** altura: gerado pela altura das paredes · personalizado: criado no "+". */
  origem: "altura" | "personalizado";
  chave: ChaveDoCaso | null;
  /** Cor do card e das paredes no Revit ("#rrggbb"). */
  cor: string;
  paredes: ParedeLida[];
  /** Cotas das cintas; os blocos de cada uma voltam pré-selecionados ao selecionar de novo. */
  cintas: CotaDeCinta[];
  /** Blocos da última seleção que não estavam em nenhuma parede do caso. */
  blocosForaDoCaso: number;
  /** Cota de referência do detalhamento (cm acima da base da parede); null = usa o padrão de todos os casos. */
  referenciaCm: number | null;
  vergas: { ligado: boolean; portas: boolean; janelas: boolean; contravergas: boolean };
  marcarCanaleta: boolean;
  /** Há aço deste caso no modelo (processar de novo limpa as paredes e arma outra vez). */
  processado: boolean;
  /** Configuração usada no último processamento: diferente da atual = "alterado depois de processar". */
  assinaturaProcessada: string | null;
  resultado: ResultadoDoCaso | null;
};

export type Regras = {
  nomeDoTipoDoAco: string;
  /** Aço das portas/janelas lintel (tipo com Modelo = modeloDoLintel). */
  nomeDoTipoDoAcoLintel: string;
  /** Modelo (parâmetro de tipo) que marca uma porta/janela como lintel; vazio = nenhuma. */
  modeloDoLintel: string;
  /** true: o lintel vira cinta da parede inteira na cota acima do vão · false: aço só no vão, como uma verga. */
  lintelComoCinta: boolean;
  /** Barras do lintel com barra dupla (parâmetro de instância "Barra Dupla" marcado). */
  lintelComBarraDupla: boolean;
  comprimentoMinimoCm: number;
  vaoLimiteCm: number;
  apoioVaoCurtoCm: number;
  apoioVaoLongoCm: number;
  extensaoContravergaCm: number;
  acrescimoNaDobraCm: number;
  espacamentoDoDetalhamentoCm: number;
  /** Comprimento total máximo de uma barra (com dobras e transpasses); acima disso, emenda com transpasse. */
  comprimentoMaximoCm: number;
  /** Comprimento total mínimo da última barra de uma emenda: menor que isso, a anterior encolhe. */
  comprimentoMinimoDaEmendaCm: number;
  /** Desencontro do H_DETALHE entre barras vizinhas de uma emenda. */
  desencontroDoDetalhamentoCm: number;
  /** Transpasse de cada barra depois da emenda, por tipo de aço (nome); sem valor = TRANSPASSE_PADRAO_CM. */
  transpassePorBitolaCm: Record<string, number>;
};

/** Altura da fiada quando o Revit não informa (a cinta é chamada um módulo acima do bloco). */
export const MODULO_PADRAO_CM = 20;

/** Transpasse de cada barra depois da emenda (a sobreposição é o dobro), quando a bitola não tem valor próprio. */
export const TRANSPASSE_PADRAO_CM = 30;

export const transpasseDe = (regras: Regras, tipoDoAco: string) => regras.transpassePorBitolaCm[tipoDoAco] ?? TRANSPASSE_PADRAO_CM;

/**
 * Como a janela isola os elementos numa vista 3D ao selecionar no Revit. Cintas: uma parede (a mais longa do caso) e
 * seus blocos é leve; todas as paredes do caso trazem todos os blocos e pesam em modelos grandes.
 */
export type IsolamentoDasCintas = "umaParede" | "todasAsParedes" | "nenhum";

/** Paredes que formam o perímetro do pavimento (externas/internas): todas, ou só as da mesma altura de cada parede. */
export type BaseDoPerimetro = "todasAsParedes" | "mesmaAltura";

export type Configuracoes = {
  comentarioParedes: string;
  perimetro: BaseDoPerimetro;
  /**
   * Cota de referência do detalhamento (H_DETALHE) para todos os casos, em cm acima da base da parede.
   * 0 = base da parede = cota dos blocos da 1ª fiada (o bloco que se escolhia antes).
   */
  referenciaPadraoCm: number;
  separarExternasEInternas: boolean;
  /** Ao alterar paredes: vista 3D só com as paredes do comentário (sem blocos). */
  isolarParedes: boolean;
  isolamentoDasCintas: IsolamentoDasCintas;
  regras: Regras;
};

export const REGRAS_DE_FABRICA: Regras = {
  nomeDoTipoDoAco: "Ø 10",
  nomeDoTipoDoAcoLintel: "Ø 12.5",
  modeloDoLintel: "Lintel",
  lintelComoCinta: false,
  lintelComBarraDupla: true,
  comprimentoMinimoCm: 15,
  vaoLimiteCm: 100,
  apoioVaoCurtoCm: 15,
  apoioVaoLongoCm: 30,
  extensaoContravergaCm: 15,
  acrescimoNaDobraCm: 5,
  espacamentoDoDetalhamentoCm: 50,
  comprimentoMaximoCm: 1200,
  comprimentoMinimoDaEmendaCm: 100,
  desencontroDoDetalhamentoCm: 10,
  transpassePorBitolaCm: {},
};

export const CONFIGURACOES_DE_FABRICA: Configuracoes = {
  comentarioParedes: "Estrutural",
  perimetro: "todasAsParedes",
  referenciaPadraoCm: 0,
  separarExternasEInternas: true,
  isolarParedes: true,
  isolamentoDasCintas: "umaParede",
  regras: REGRAS_DE_FABRICA,
};

/** O que a janela guarda no projeto (Revit) para reabrir como estava. */
export type EstadoSalvo = {
  versao: 1;
  config: Configuracoes;
  paredes: ParedeLida[];
  /** Paredes do modelo com o comentário na última leitura: as que aparecerem depois são "novas". */
  paredesDoModelo: number[];
  casos: Caso[];
  gerouCasos: boolean;
  selecaoMudou: boolean;
  coresLigadas: boolean;
};

/** Revit → janela. */
export type MensagemDoRevit =
  /** selecao: paredes do botão "Aço Horizontal Seleção" (null = Geral). */
  /** moduloCm: altura da fiada; a cinta é chamada pela cota um módulo acima do bloco (bloco a 80 cm = cinta de 100). */
  | { tipo: "inicio"; nomeDoProjeto: string; tiposDeAco: string[]; moduloCm?: number; estado: unknown; selecao: number[] | null }
  | { tipo: "paredes"; casoId: string | null; paredes: ParedeLida[]; doModelo: number[] }
  | { tipo: "paredesConferidas"; atuais: ParedeLida[]; removidas: number[]; novas: ParedeLida[]; doModelo: number[] }
  | { tipo: "paredesDescritas"; paredes: ParedeLida[] }
  | { tipo: "cintas"; casoId: string; cotas: Omit<CotaDeCinta, "soNoTrechoExterno">[]; foraDoCaso: number }
  | { tipo: "selecaoCancelada"; casoId: string | null }
  | { tipo: "processado"; resultados: ResultadoDoCaso[] }
  /** paredes: as que foram limpas (as com aço em grupo ficam de fora). */
  | { tipo: "limpo"; casoId: string | null; paredes: number[]; acosApagados: number; blocosDesmarcados: number; blocosEmGrupo: number; erros: string[] }
  | { tipo: "erro"; mensagem: string; casoId?: string | null };

/** Caso como o Revit recebe para processar. */
export type CasoParaProcessar = {
  id: string;
  nome: string;
  paredes: number[];
  cintasCm: number[];
  /** As cotas de cintasCm que ficam só no trecho externo. */
  cintasSoNoTrechoExternoCm: number[];
  referenciaCm: number;
  vergas: { portas: boolean; janelas: boolean; contravergas: boolean };
  marcarCanaleta: boolean;
};

/** Janela → Revit. */
export type MensagemParaORevit =
  | { tipo: "pronto" }
  | { tipo: "salvarEstado"; estado: EstadoSalvo }
  | { tipo: "lerParedesDoModelo"; comentario: string; perimetro: BaseDoPerimetro }
  | { tipo: "selecionarParedes"; casoId: string | null; comentario: string; perimetro: BaseDoPerimetro; preSelecionadas: number[]; isolar: boolean }
  | { tipo: "conferirParedes"; comentario: string; perimetro: BaseDoPerimetro; ids: number[]; conhecidas: number[] }
  | { tipo: "descreverParedes"; comentario: string; perimetro: BaseDoPerimetro; ids: number[] }
  | { tipo: "selecionarCintas"; casoId: string; paredes: number[]; preSelecionados: number[]; isolamento: IsolamentoDasCintas }
  | { tipo: "mostrar"; ids: number[] }
  | { tipo: "colorir"; casos: { cor: string; paredes: number[] }[] }
  /** comentario e perimetro: para achar os trechos externos das paredes (cintas só no trecho externo). */
  | { tipo: "processar"; regras: Regras; casos: CasoParaProcessar[]; comentario: string; perimetro: BaseDoPerimetro }
  /** Apaga o aço horizontal das paredes e põe SP_CANALETA = 0 nos blocos delas. */
  | { tipo: "limpar"; casoId: string | null; paredes: number[] };

/** O que está esperando o Revit (desliga os outros botões que usam o Revit). casoId null = ação geral. */
export type Ocupado = { acao: "paredes" | "conferir" | "cintas" | "processar" | "limpar"; casoId: string | null } | null;
