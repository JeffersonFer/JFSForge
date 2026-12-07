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
};

export type Margens = { lateralCm: number; superiorCm: number; inferiorCm: number };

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

export type Bloqueios = { vincular: string | null; criarTodas: string | null; renumerar: string | null };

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
  | { tipo: "salvarCategorias"; categorias: Pick<CategoriaDeParede, "id" | "nome" | "comentario" | "incluir">[] }
  | { tipo: "responder" }
  | { tipo: "cancelarPergunta" }
  | { tipo: "ajustarSelecionadas" }
  | { tipo: "ocultarCrop" }
  | { tipo: "novoConjunto"; criarElevacao: boolean }
  | { tipo: "adicionarParedes"; conjunto: string }
  | { tipo: "vincularParede"; elevacao: number }
  | { tipo: "abrirElevacao"; elevacao: number }
  | { tipo: "apagarElevacoes"; elevacoes: number[] }
  | { tipo: "apagarSemVinculo" }
  | { tipo: "removerParede"; conjunto: string; parede: number }
  | { tipo: "criarElevacao"; conjuntos: string[] }
  | { tipo: "vincularElevacao"; conjunto: string }
  | { tipo: "vincular" }
  | { tipo: "ajustarCrop"; conjuntos: string[] }
  | { tipo: "remover"; conjunto: string }
  | { tipo: "mostrar"; conjunto: string }
  | { tipo: "abrir"; conjunto: string }
  | { tipo: "salvarMargens"; margens: Margens };
