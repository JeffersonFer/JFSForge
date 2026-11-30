// Mensagens entre a janela "Completar fiadas" e o Revit (CompletarFiadasCommand; D19). Nomes como o C# envia.

export type FiadaEspecial = { AlturaDoBlocoCm: number; EhBlocoDe11: boolean };

export type ParedeDoCard = { Id: string; Nome: string };

/** Um card: paredes de mesma altura e a conta das fiadas (CalculoDasFiadas no Core). */
export type CardDeAltura = {
  Id: string;
  AlturaCm: number;
  Paredes: ParedeDoCard[];
  FiadasInteiras: number;
  SobraCm: number;
  Especial: FiadaEspecial | null;
  /** Sobra que fica sem bloco (pequena demais): mostrado como erro. */
  Problema: string | null;
  /** Fiadas em que a especial pode entrar (só acima da 2ª). */
  Posicoes: number[];
  PosicaoSugerida: number | null;
  /** Alguma parede do card tem porta ou janela (lembrar do compatibilizador depois). */
  TemAberturas: boolean;
};

/** Revit → janela. */
export type MensagemDoRevit =
  | { tipo: "carregar"; nomeDoProjeto: string; alturaDaFiadaCm: number; cards: CardDeAltura[]; avisos: string[] }
  | { tipo: "erro"; mensagem: string };

/** Janela → Revit. escolhas: card → fiada da especial (null = sem especial). */
export type MensagemParaORevit =
  | { tipo: "pronto" }
  | { tipo: "confirmar"; escolhas: Record<string, number | null> }
  | { tipo: "cancelar" };

export function enviarParaORevit(mensagem: MensagemParaORevit) {
  window.chrome?.webview?.postMessage(mensagem);
}
