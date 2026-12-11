// Mensagens entre a janela "Completar fiadas" e o Revit (CompletarFiadasCommand; D19). Nomes como o C# envia.

/** Tipo de cada fiada da pilha: normal (altura da fiada), bloco de 11 (altura fixa) ou altura personalizada. */
export type TipoDeFiada = "normal" | "bloco11" | "custom";

/** Uma fiada planejada na pilha. alturaBlocoCm só vale para "custom". */
export type FiadaPlanejada = { tipo: TipoDeFiada; alturaBlocoCm: number };

/** O que fazer quando uma laje/patamar atravessa a parede. */
export type ModoInterferencia = "cortar" | "nascer";

/** Uma laje ou patamar que cruza a faixa vertical da parede. Todas as medidas em cm. */
export type Interferencia = {
  Id: string;
  Tipo: "Laje" | "Patamar";
  /** Espessura do elemento (o "H" do rótulo, ex.: Laje H12). */
  EspessuraCm: number;
  /** Cota da base e do topo da interferência, acima da base da parede. */
  BaseCm: number;
  TopoCm: number;
  /** A interferência não cobre todo o comprimento da parede. */
  TrechoParcial: boolean;
  /** Quanto a interferência cobre no comprimento e o comprimento total da parede. */
  TrechoCobreCm: number;
  TrechoTotalCm: number;
  /** Tratamento do card: o gravado para esta variação ou, sem gravação, o sugerido pelo motor (o usuário pode mudar). */
  Modo: ModoInterferencia;
  /** Tratamento sugerido pelo motor ("Voltar à sugestão"). */
  ModoSugerido: ModoInterferencia;
};

export type ParedeDoCard = { Id: string; Nome: string };

/** Um card: paredes de mesma altura, a pilha semeada pelo motor e as interferências detectadas. */
export type CardDeAltura = {
  Id: string;
  AlturaCm: number;
  Paredes: ParedeDoCard[];
  /** Alguma parede do card tem porta ou janela (lembrar do compatibilizador depois). */
  TemAberturas: boolean;
  /** Altura da fiada normal (bloco + junta) e a junta, da configuração. */
  AlturaDaFiadaCm: number;
  JuntaCm: number;
  /** Altura do bloco de 11 da indústria (para a opção "bloco de 11"). */
  BlocoDe11Cm: number;
  /** Menor bloco especial aceito (mínimo para a altura personalizada). */
  MenorBlocoCm: number;
  /** O projeto usa o bloco de 11 da indústria; quando false, a opção "bloco de 11" some (tudo vira cortado). */
  ConsiderarBlocoDe11: boolean;
  /** Pilha inicial (a gravada para esta variação ou a sugerida), de baixo (índice 0 = 1ª fiada) para cima; a 1ª e a 2ª vêm travadas. */
  Fiadas: FiadaPlanejada[];
  Interferencias: Interferencia[];
  /** A pilha e o cortar/nascer vieram do que foi feito antes na mesma variação (altura + lajes), gravado no projeto. */
  Gravada: boolean;
  /** Pilha sugerida pelo motor ("Voltar à sugestão"). */
  FiadasSugeridas: FiadaPlanejada[];
};

/** O que o usuário decidiu num card, enviado ao confirmar. */
export type EscolhaDoCard = {
  fiadas: FiadaPlanejada[];
  /** Interferencia.Id → modo escolhido. */
  modos: Record<string, ModoInterferencia>;
  /** Destravar os limites: deixa confirmar mesmo sem bater com a altura (não recomendado). */
  destravar: boolean;
  /** Não considerar NENHUMA interferência desta parede (laje e patamar). */
  ignorar: boolean;
  /** Não considerar as lajes desta parede. */
  ignorarLaje: boolean;
  /** Não considerar os patamares desta parede (em desenvolvimento: travado e ligado por padrão). */
  ignorarPatamar: boolean;
};

/** Revit → janela. */
export type MensagemDoRevit =
  | { tipo: "carregar"; nomeDoProjeto: string; cards: CardDeAltura[]; avisos: string[]; autocompletar?: boolean; autocompletarEmDesenvolvimento?: boolean }
  | { tipo: "erro"; mensagem: string };

/** Janela → Revit. */
export type MensagemParaORevit =
  | { tipo: "pronto" }
  | { tipo: "confirmar"; escolhas: Record<string, EscolhaDoCard> }
  | { tipo: "cancelar" }
  /** Liga/desliga "usar o bloco de 11" e grava no projeto (storage do documento), na hora. */
  | { tipo: "configBloco11"; considerar: boolean }
  /** Liga/desliga o autocompletar (depois da 1ª/2ª fiada, completa sozinho as paredes que batem) e grava no projeto. */
  | { tipo: "configAutocompletar"; ligado: boolean };

export function enviarParaORevit(mensagem: MensagemParaORevit) {
  window.chrome?.webview?.postMessage(mensagem);
}
