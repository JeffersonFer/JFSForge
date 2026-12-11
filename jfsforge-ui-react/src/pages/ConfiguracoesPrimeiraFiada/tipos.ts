// Formato da configuração como o Revit envia (JSON do Core: ConfiguracaoSerializador, nomes em PascalCase).

export type RegraDoL = "Horizontal" | "Vertical" | "MaisLonga" | "MaisCurta";
export type RegraDoObliquo = "MaisProximaDaHorizontal" | "MaisLonga";
export type Desempate = "MaisAntiga" | "MaisNova";
export type ComportamentoForaDoModulo = "FolgaNaPontaLivre" | "DistribuirNasJuntas" | "NaoLancar";
export type ModoDeOtimizacao = "SoRegra" | "Livre" | "ComLimiar";
export type DirecaoDaDefasagem = "PorTrecho" | "ParedeInteira";

export type CustoDaPeca = {
  NoTrecho: number;
  NaQuina: number | null;
  NaPontaLivre: number | null;
  NoBatente: number | null;
  SobraNoBatente: number | null;
  NoVao: number;
  ForaDoMeioDaParede: number;
  AoLadoDo54: number;
  EncostadaNaQuina: number;
  PodeEncostarNo54Perpendicular: boolean;
  PodeFicarNaAmarracaoDoL: boolean;
  AvisarNoTrecho: boolean;
  MaximoPorTrecho: number;
  /** false = desligada: nunca colocada entre os nós (D22). O inteiro nunca é desligado. */
  UsarEntreOsNos: boolean;
  /** false = desligada: nunca colocada nas pontas soltas (extremidade livre). O inteiro nunca é desligado. */
  UsarNasPontasSoltas: boolean;
};

export type PesosDaLinha = {
  PorPecaUsada: number;
  PorCentimetroDeFolga: number;
  PecaRuimNoBatente: number;
  JuntaAlteradaLongeDoBatente: number;
  PorCentimetroDeJuntaVariavel: number;
  JuntaForaDaFaixaIdeal: number;
  JuntaAPrumo: number;
  JuntaAPrumoAteCm: number;
  AmarracaoFraca: number;
  AmarracaoFracaAteCm: number;
  AmarracaoMenorQueMeioBloco: number;
};

export type LimitesDoGerador = {
  EspeciaisPorTrecho: number;
  EspeciaisNoMeio: number;
  DefasagemDaSegundaFiadaCm: number;
  DeslocamentoMaximoDaPecaDeTCm: number;
};

export type AjustesDaLinha = {
  Pecas: Record<string, CustoDaPeca>;
  Pesos: PesosDaLinha;
  Limites: LimitesDoGerador;
};

export type AjusteDeRegra = { Ligada: boolean; Peso: number };

export type Configuracao = {
  Versao: number;
  AlturaDaFiadaCm: number;
  QuemPassa: { CantoL: RegraDoL; T: string; Cruz: string; Obliquo: RegraDoObliquo; Desempate: Desempate };
  ForaDoModulo: {
    Comportamento: ComportamentoForaDoModulo;
    FolgaMaximaCm: number;
    JuntaMinimaIdealCm: number;
    JuntaMaximaIdealCm: number;
    JuntaMinimaAceitaCm: number;
    JuntaMaximaAceitaCm: number;
  };
  Otimizacao: { Modo: ModoDeOtimizacao; Limiar: number };
  Aberturas: { ConsiderarNaModulacao: boolean; CompensadoresSobJanelas: boolean };
  SegundaFiada: { Direcao: DirecaoDaDefasagem };
  /** Autocompletar: ligado no rodapé da janela do Completar (docs/autocompletar.md). */
  CompletarFiadas: { AlturaDoBlocoEspecialCm: number; MenorBlocoEspecialCm: number; ConsiderarBlocoDe11: boolean; Autocompletar: boolean };
  Edicao: { PausaNaEdicaoDeNosSegundos: number };
  Substituicoes: { Revisar: boolean };
  Tolerancias: {
    ParalelismoGraus: number;
    FechamentoCm: number;
    AgrupamentoDeNosCm: number;
    PontaQuaseEncostadaCm: number;
    MargemDeVizinhasCm: number;
    EspessuraDoNucleoCm: number;
  };
  Catalogo: { Tipos: Record<string, Record<string, string>> };
  Linhas: Record<string, AjustesDaLinha>;
  Regras: Record<string, AjusteDeRegra>;
};

export type DescricaoDeCampo = { Minimo: number; Maximo: number; Fabrica: number; Unidade: string; Descricao: string; Inteiro: boolean };
export type DescricaoDeRegra = { Id: string; Nome: string; Descricao: string; Tipo: "Restricao" | "Preferencia" | "Amarracao" };

/** Uma linha de blocos (Id = chave em Linhas e no catálogo, ex.: "14x39"). */
export type DescricaoDaLinha = { Id: string; Nome: string; ComprimentoDoInteiroCm: number };

/** Faixas de todos os campos e lista de regras (CamposDaConfiguracao.Metadados no Core). */
export type MetadadosDaJanela = {
  Campos: Record<string, DescricaoDeCampo>;
  CamposDaPeca: Record<string, DescricaoDeCampo>;
  CamposDosPesos: Record<string, DescricaoDeCampo>;
  CamposDosLimites: Record<string, DescricaoDeCampo>;
  Regras: DescricaoDeRegra[];
  LinhasDeBlocos: DescricaoDaLinha[];
};

export type Origem = "Projeto" | "MeuPadrao" | "Fabrica";

/** Revit → janela. */
export type MensagemDoRevit =
  | {
      tipo: "carregar";
      configuracao: Configuracao;
      fabrica: Configuracao;
      origem: Origem;
      temNoProjeto: boolean;
      temMeuPadrao: boolean;
      nomeDoProjeto: string;
      metadados: MetadadosDaJanela;
      avisos: string[];
    }
  | {
      tipo: "salvo";
      destino: "projeto" | "meuPadrao";
      configuracao: Configuracao;
      origem: Origem;
      temNoProjeto: boolean;
      temMeuPadrao: boolean;
      correcoes: string[];
    }
  | { tipo: "removido"; configuracao: Configuracao; origem: Origem; temNoProjeto: boolean; temMeuPadrao: boolean }
  | { tipo: "erro"; mensagem: string };

/** Janela → Revit. */
export type MensagemParaORevit =
  | { tipo: "pronto" }
  | { tipo: "salvar"; destino: "projeto" | "meuPadrao"; configuracao: Configuracao }
  | { tipo: "removerDoProjeto" }
  | { tipo: "fechar" };

export function enviarParaORevit(mensagem: MensagemParaORevit) {
  window.chrome?.webview?.postMessage(mensagem);
}
