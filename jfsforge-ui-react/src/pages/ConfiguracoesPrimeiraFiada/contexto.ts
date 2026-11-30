import { createContext, useContext } from "react";
import type { Caminho } from "./caminhos";
import type { Configuracao, MetadadosDaJanela } from "./tipos";
import type { Erros } from "./validacao";

/** O que toda seção precisa: valores atuais, valores de fábrica, faixas, erros e como alterar. */
export type ContextoDaJanela = {
  configuracao: Configuracao;
  fabrica: Configuracao;
  metadados: MetadadosDaJanela;
  erros: Erros;
  alterar: (caminho: Caminho, valor: unknown) => void;
};

export const Contexto = createContext<ContextoDaJanela | null>(null);

export function useJanela(): ContextoDaJanela {
  const contexto = useContext(Contexto);
  if (!contexto) throw new Error("useJanela fora da janela de configurações.");
  return contexto;
}
