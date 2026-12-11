/** Uma parede de um conjunto, como o Revit descreve. */
export type ParedeDoConjunto = {
  id: number;
  rotulo: string;
  detalhe: string;
  existe: boolean;
  referencia: boolean;
};

export type Situacao = "ok" | "semElevacao" | "elevacaoExcluida" | "paredeExcluida" | "referenciaExcluida";

/** Paredes alinhadas representadas por uma elevação (a referência vem primeiro). */
export type Conjunto = {
  id: string;
  elevacao: { id: number; nome: string } | null;
  situacao: Situacao;
  /** A categoria da parede de referência está incluída (Categorias de parede). Fora: lista recolhida à parte. */
  incluido: boolean;
  paredes: ParedeDoConjunto[];
  /** Do plano da elevação à face da parede de referência (cm); null sem elevação ou parede. O plugin cria a 0,25. */
  afastamentoCm: number | null;
  /** Mais de 0,30 cm (ou dentro da parede): aviso para conferir se é a parede certa. */
  afastamentoSuspeito: boolean;
};

export type Margens = { lateralCm: number; superiorCm: number; inferiorCm: number };

/**
 * Medidas das folhas de elevações, em cm de papel a partir da borda do carimbo: margens, espaço entre as vistas
 * (horizontal) e entre as linhas (vertical), o quadro do carimbo (a partir do canto inferior direito) e a faixa do
 * quantitativo na última folha (a partir da borda direita, altura toda). Título: o tipo de vista na folha (null = o que
 * as vistas já têm) e a posição do centro dele, em % da meia crop a partir do centro da crop (100/100 = quina superior
 * direita; negativo vai para a esquerda / para baixo).
 */
/** As telas com configurações gravadas, que têm "restaurar padrões". */
export type TelaComPadroes = "numeracao" | "crop" | "folhas" | "categorias" | "detalhes";

export type ConfiguracaoDasFolhas = {
  margemEsquerdaCm: number; margemDireitaCm: number; margemSuperiorCm: number; margemInferiorCm: number;
  espacamentoHorizontalCm: number; espacamentoVerticalCm: number;
  carimboLarguraCm: number; carimboAlturaCm: number; quantitativo: boolean; quantitativoLarguraCm: number;
  tipoDoTitulo: number | null; tituloHorizontalPct: number; tituloVerticalPct: number;
  /** Na linha, alinha as vistas pela cota do modelo (os níveis na mesma altura); desligado, pela base da crop. */
  alinharPeloNivel: boolean;
};

/** Formato que o Organizar pode usar: um tipo de carimbo e o tamanho dele (existe = o tipo ainda está no projeto). */
export type FormatoDeFolha = { id: number; nome: string; larguraCm: number; alturaCm: number; existe: boolean };

/** Folha que já tem elevação de conjunto; outras: vistas e tabelas que não são elevação de conjunto (travam o Organizar). */
export type FolhaDetectada = { id: number; rotulo: string; elevacoes: string[]; outras: string[] };

/**
 * As folhas de elevações como estão no modelo. Inicial: a escolhida pelo usuário (null = travado). Formatos: os incluídos,
 * do maior ao menor; carimbos: os tipos de carimbo do projeto; titulos: os tipos de vista na folha. Bloqueio: por que o Organizar ainda não pode rodar.
 */
export type Folhas = {
  inicial: number | null;
  opcoes: { id: number; rotulo: string }[];
  detectadas: FolhaDetectada[];
  foraDeFolha: string[];
  formatos: FormatoDeFolha[];
  carimbos: { id: number; nome: string }[];
  titulos: { id: number; nome: string }[];
  configuracao: ConfiguracaoDasFolhas;
  bloqueio: string | null;
};

/**
 * Categoria de parede (Estrutural, Vedação, Arrimo…): as paredes cujo tipo tem este comentário de tipo. Só as de
 * categorias incluídas entram na lista, em Criar todas e na renumeração. Padrão: de fábrica, não pode ser apagada.
 */
export type CategoriaDeParede = {
  id: string;
  nome: string;
  comentario: string;
  incluir: boolean;
  padrao: boolean;
  /** Paredes do projeto que esta categoria acha (incluída ou não). */
  paredes: number;
};

/** Elevação de parede sem vínculo (feita à mão ou antes do plugin); sugerida: a parede que ela parece mostrar. */
export type ElevacaoSemVinculo = {
  id: number;
  nome: string;
  sugerida: string | null;
  /** O passo Vincular liga sozinho: a parede sugerida ainda não tem elevação. Senão: Vincular parede ou Apagar. */
  vinculavel: boolean;
  /** Ainda não conferida: o usuário não disse se é de detalhe. As etapas travam até ele confirmar. */
  nova: boolean;
};

/** Elevação marcada como de detalhe (feita à mão para outro fim): fora das etapas e das folhas. */
/** O filtro vermelho dos marcadores de detalhe: se existe, em quantas vistas, e o que não deu para fazer nele. */
export type FiltroDeDetalhes = { ativo: boolean; vistas: number; problema: string | null };

export type ElevacaoDeDetalhe = {
  id: number;
  nome: string;
  /** O texto da regra de detalhe que o nome contém; null = marcada com "É detalhe". */
  regra: string | null;
  /** Ainda não conferida (mesmo sendo detalhe pelo nome, o usuário confirma que viu). */
  nova: boolean;
};

/** Um tipo de parede do projeto e o prefixo das elevações das paredes dele. */
export type TipoDeParede = {
  tipo: string;
  prefixo: string;
  prefixoDeFabrica: string;
  paredes: number;
  comElevacao: number;
  /** Nome da categoria do tipo (pelo comentário de tipo). */
  categoria: string;
};

/** Elevações vinculadas por prefixo: o que a renumeração vai produzir (PAR1…PARn). */
export type GrupoDeNumeracao = { prefixo: string; quantidade: number; tipos: string[] };

export type Bloqueios = { conferir: string | null; vincular: string | null; criarTodas: string | null; renumerar: string | null };

/** Revit → janela. */
export type MensagemDoRevit =
  | {
      tipo: "estado";
      margens: Margens;
      /** Por que Criar todas e Renumerar ainda não podem rodar (o passo anterior que falta); null = pode. */
      bloqueios: Bloqueios;
      categorias: CategoriaDeParede[];
      /** Paredes cujo comentário de tipo nenhuma categoria procura: ficam fora. */
      paredesSemCategoria: number;
      tipos: TipoDeParede[];
      elevacoesQueFaltam: number;
      marcadoresVazios: number;
      vinculosQuebrados: number;
      elevacoesSemVinculo: ElevacaoSemVinculo[];
      elevacoesDeDetalhe: ElevacaoDeDetalhe[];
      /** Textos que fazem uma elevação ser de detalhe pelo nome (sem diferença de maiúsculas e acentos). */
      regrasDeDetalhe: string[];
      /** O filtro vermelho dos marcadores de detalhe: existe, em quantas plantas/modelos, e por que não pode existir. */
      filtroDeDetalhes: FiltroDeDetalhes;
      folhas: Folhas;
      /** Paredes das categorias incluídas fora de qualquer conjunto (feitas depois ou à mão). */
      paredesSemElevacao: ParedeDoConjunto[];
      numeracao: GrupoDeNumeracao[];
      conjuntos: Conjunto[];
    }
  | { tipo: "resultado"; tom: "sucesso" | "erro" | "aviso"; titulo: string; detalhes: string[] }
  /** Anexar paredes que já têm elevação: uma linha por parede (o que acontece com a elevação dela). */
  | { tipo: "pergunta"; titulo: string; linhas: string[]; rotuloDeConfirmar: string }
  | { tipo: "erro"; mensagem: string };

/** Janela → Revit. Conjuntos vazio = todos. */
export type MensagemParaORevit =
  | { tipo: "carregar" }
  | { tipo: "criarTodas" }
  | { tipo: "limpar" }
  | { tipo: "renumerar" }
  | { tipo: "salvarPrefixos"; prefixos: Record<string, string> }
  | { tipo: "restaurarPadroes"; tela: TelaComPadroes }
  | { tipo: "salvarCategorias"; categorias: Pick<CategoriaDeParede, "id" | "nome" | "comentario" | "incluir">[] }
  | { tipo: "responder" }
  | { tipo: "cancelarPergunta" }
  | { tipo: "ajustarTodas" }
  | { tipo: "alternarCrop" }
  | { tipo: "renumerarLegado" }
  | { tipo: "novoConjunto"; criarElevacao: boolean }
  | { tipo: "adicionarParedes"; conjunto: string }
  | { tipo: "vincularParede"; elevacao: number }
  | { tipo: "abrirElevacao"; elevacao: number }
  | { tipo: "apagarElevacoes"; elevacoes: number[] }
  | { tipo: "apagarSemVinculo" }
  | { tipo: "marcarDetalhe"; elevacoes: number[] }
  | { tipo: "salvarRegrasDeDetalhe"; regras: string[] }
  | { tipo: "renomearElevacao"; elevacao: number; nome: string }
  /** Seleciona e mostra no Revit o marcador da elevação. */
  | { tipo: "mostrarElevacao"; elevacao: number }
  /** Parede sem elevação: criar a elevação dela, ligar uma elevação sem parede (escolhe o marcador) ou mostrar. */
  | { tipo: "criarElevacaoDaParede"; parede: number }
  | { tipo: "vincularElevacaoAParede"; parede: number }
  | { tipo: "mostrarParede"; parede: number }
  /** As que o usuário viu na lista e não marcou como detalhe são de parede: destrava as etapas. */
  | { tipo: "conferirElevacoes"; elevacoes: number[] }
  /** O contrário: todas as novas são de detalhe (as do nome só conferidas, as outras marcadas). */
  | { tipo: "conferirComoDetalhe"; elevacoes: number[] }
  | { tipo: "desmarcarDetalhe"; elevacoes: number[] }
  | { tipo: "removerParede"; conjunto: string; parede: number }
  | { tipo: "criarElevacao"; conjuntos: string[] }
  | { tipo: "vincularElevacao"; conjunto: string }
  | { tipo: "vincular" }
  | { tipo: "ajustarCrop"; conjuntos: string[] }
  | { tipo: "remover"; conjunto: string }
  | { tipo: "mostrar"; conjunto: string }
  | { tipo: "abrir"; conjunto: string }
  | { tipo: "salvarMargens"; margens: Margens }
  | { tipo: "escolherFolhaInicial"; folha: number }
  | { tipo: "incluirFormatoDeFolha"; formato: number }
  | { tipo: "excluirFormatoDeFolha"; formato: number }
  | { tipo: "salvarConfiguracaoDasFolhas"; configuracao: ConfiguracaoDasFolhas }
  /** Pede a prévia (volta como pergunta); confirmada, refaz as folhas. */
  | { tipo: "organizarFolhas" };
