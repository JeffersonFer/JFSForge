import { createContext, useContext } from "react";
import type { Caminho } from "./caminhos";
import type { Configuracao, DescricaoDeCampo, DescricaoDeRegra } from "./tipos";
import type { Erros } from "./validacao";

export type ContextoDaJanela = {
  configuracao: Configuracao;
  fabrica: Configuracao;
  campos: Record<string, DescricaoDeCampo>;
  regras: DescricaoDeRegra[];
  erros: Erros;
  alterar: (caminho: Caminho, valor: unknown) => void;
};

export const Contexto = createContext<ContextoDaJanela | null>(null);

export function useJanela(): ContextoDaJanela {
  const contexto = useContext(Contexto);
  if (!contexto) throw new Error("useJanela fora da janela de configurações.");
  return contexto;
}
