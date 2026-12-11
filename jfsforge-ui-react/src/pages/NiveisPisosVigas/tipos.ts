/* Contrato da janela "Níveis de pisos e vigas" com o Revit (NiveisPisosVigasHandler). */

export type Referencia = "pontoBase" | "pontoDeLevantamento" | "origemInterna";

/** Guardada no projeto (Extensible Storage). Cores: cota em mm (texto) → "#RRGGBB". */
export type Configuracao = {
  referencia: Referencia;
  precisaoMm: number;
  incluirPisos: boolean;
  incluirVigas: boolean;
  /** Comentário de tipo que marca as vigas no Quadro estrutural (padrão "Viga de concreto"). */
  comentarioDasVigas: string;
  /** Tipos de vista que recebem os filtros (todas as vistas do projeto de cada tipo marcado). */
  vistasDosFiltros: VistasDosFiltros;
  tipoDeCotaDosPisos: number | null;
  tipoDeCotaDasVigas: number | null;
  cores: Record<string, string>;
  /** Usadas na ordem pelos níveis sem cor escolhida; acabadas, as cores ficam aleatórias (estáveis por cota). */
  coresPreferenciais: string[];
  /** Cotas (mm) dos níveis sem cor: filtro sem sobreposição (fica a cor do modelo de vista) e forma vazia na legenda. */
  naoColorir: number[];
  legenda: ConfiguracaoDaLegenda;
};

export type FormaDaLegenda = "retangulo" | "circulo";

export type ConfiguracaoDaLegenda = {
  /** Nome da legenda que o usuário cria no projeto (a ferramenta não cria vistas); o que ela desenhou lá é refeito a cada rodada. */
  nome: string;
  titulo: string;
  forma: FormaDaLegenda;
  tipoDeTextoDoTitulo: number | null;
  tipoDeTextoDosNiveis: number | null;
  /** Estilo de linha do contorno das regiões; null = linhas médias. */
  linhaDaBorda: number | null;
};

export type VistasDosFiltros = { plantas: boolean; elevacoes: boolean; cortes: boolean; vistas3D: boolean };

export const comentarioPadraoDasVigas = "Viga de concreto";

export const vistasPadrao: VistasDosFiltros = { plantas: true, elevacoes: true, cortes: true, vistas3D: true };

export const legendaPadrao: ConfiguracaoDaLegenda = {
  nome: "LEGENDA DE NÍVEIS",
  titulo: "NÍVEIS DE PISOS E VIGAS",
  forma: "retangulo",
  tipoDeTextoDoTitulo: null,
  tipoDeTextoDosNiveis: null,
  linhaDaBorda: null,
};

export type Nivel = { cotaMm: number; rotulo: string; pisos: number; vigas: number; /** null = não colorir. */ cor: string | null };

/** Item de uma lista do projeto (tipos de cota, de texto, estilos de linha). */
export type ItemDoProjeto = { id: number; nome: string };

/** A legenda no projeto: a ferramenta só aplica quando ela existe. */
export type SituacaoDaLegenda = { nome: string; existe: boolean; /** O que o usuário precisa fazer, quando não existe. */ problema: string | null };

export type Estado = {
  tipo: "estado";
  projeto: string;
  vista: { nome: string; aceitaCotas: boolean };
  legenda: SituacaoDaLegenda;
  /** Quantas vistas o projeto tem de cada tipo. */
  quantasVistas: Record<keyof VistasDosFiltros, number>;
  tiposDeCota: ItemDoProjeto[];
  tiposDeTexto: ItemDoProjeto[];
  /** Estilos de linha aceitos no contorno da região preenchida. */
  linhasDaBorda: ItemDoProjeto[];
  /** Id das linhas médias (o contorno quando nada foi escolhido); null = o projeto não as tem. */
  linhaPadraoDaBorda: number | null;
  /** As cores preferenciais de fábrica (para "Restaurar"). */
  coresDeFabrica: string[];
  config: Configuracao;
  configGravada: boolean;
  niveis: Nivel[];
};

export type MensagemDoRevit =
  | Estado
  | { tipo: "aplicado"; feito: string[]; problemas: string[] }
  | { tipo: "erro"; mensagem: string };

export type MensagemParaORevit =
  | { tipo: "pronto" }
  | { tipo: "atualizar"; config: Configuracao }
  | { tipo: "salvarConfig"; config: Configuracao }
  | { tipo: "aplicar"; config: Configuracao; cotas: boolean; filtros: boolean; legenda: boolean }
  | { tipo: "selecionar"; cotaMm: number };

/** Completa o que faltar na configuração recebida (projetos gravados por versões anteriores). */
export function normalizarConfiguracao(config: Partial<Configuracao>, coresDeFabrica: string[]): Configuracao {
  return {
    ...(config as Configuracao),
    comentarioDasVigas: config.comentarioDasVigas ?? comentarioPadraoDasVigas,
    vistasDosFiltros: { ...vistasPadrao, ...config.vistasDosFiltros },
    cores: config.cores ?? {},
    coresPreferenciais: config.coresPreferenciais ?? [...coresDeFabrica],
    naoColorir: config.naoColorir ?? [],
    legenda: { ...legendaPadrao, ...config.legenda },
  };
}

export const enviarParaORevit = (mensagem: MensagemParaORevit) => window.chrome?.webview?.postMessage(mensagem);
