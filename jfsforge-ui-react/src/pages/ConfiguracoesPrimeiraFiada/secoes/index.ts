// Mapa das seções da janela. Para criar uma seção: escreva o componente nesta pasta e acrescente-o aqui.
// "caminhos" diz que partes da configuração a seção mostra (para marcar "alterado" e "erro" na navegação).
import type { ReactNode } from "react";
import type { Caminho } from "../caminhos";
import type { Configuracao } from "../tipos";
import { SecaoAberturas } from "./Aberturas";
import { SecaoBlocosEmUso } from "./BlocosEmUso";
import { SecaoCatalogo } from "./Catalogo";
import { SecaoEncontros } from "./Encontros";
import { SecaoFiada } from "./Fiada";
import { SecaoForaDoModulo } from "./ForaDoModulo";
import { SecaoLimites } from "./Limites";
import { SecaoOtimizacao } from "./Otimizacao";
import { SecaoPesos } from "./Pesos";
import { SecaoRegras } from "./Regras";
import { SecaoSubstituicoes } from "./Substituicoes";
import { SecaoTabelaDePecas } from "./TabelaDePecas";
import { SecaoTolerancias } from "./Tolerancias";

export type IdDaSecao =
  | "encontros" | "blocosEmUso" | "foraDoModulo" | "aberturas" | "otimizacao" | "fiada"
  | "substituicoes"
  | "catalogo"
  | "regras" | "pecas" | "pesos" | "limites" | "tolerancias";

export type DefinicaoDaSecao = {
  id: IdDaSecao;
  titulo: string;
  caminhos: (configuracao: Configuracao) => Caminho[];
  componente: () => ReactNode;
};

const fixo = (...caminhos: Caminho[]) => () => caminhos;
/** Mesma parte em todas as linhas de blocos (ex.: Linhas.14x39.Pesos e Linhas.19x39.Pesos). */
const emCadaLinha = (parte: string) => (configuracao: Configuracao) =>
  Object.keys(configuracao.Linhas).map((linha): Caminho => ["Linhas", linha, parte]);

/** Um campo de cada peça de cada linha (ex.: Linhas.14x39.Pecas.54.UsarEntreOsNos). */
const emCadaPeca = (campo: string) => (configuracao: Configuracao) =>
  Object.entries(configuracao.Linhas).flatMap(([linha, ajustes]) =>
    Object.keys(ajustes.Pecas).map((comprimento): Caminho => ["Linhas", linha, "Pecas", comprimento, campo]));

export const GRUPOS_DE_SECOES: { titulo: string; avancado?: boolean; secoes: DefinicaoDaSecao[] }[] = [
  {
    titulo: "Geral",
    secoes: [
      { id: "encontros", titulo: "Encontros", caminhos: fixo(["QuemPassa"]), componente: SecaoEncontros },
      { id: "blocosEmUso", titulo: "Blocos em uso", caminhos: emCadaPeca("UsarEntreOsNos"), componente: SecaoBlocosEmUso },
      { id: "foraDoModulo", titulo: "Fora do módulo", caminhos: fixo(["ForaDoModulo"]), componente: SecaoForaDoModulo },
      { id: "aberturas", titulo: "Portas e janelas", caminhos: fixo(["Aberturas"]), componente: SecaoAberturas },
      { id: "otimizacao", titulo: "Otimização do L", caminhos: fixo(["Otimizacao"]), componente: SecaoOtimizacao },
      { id: "fiada", titulo: "Fiada", caminhos: fixo(["AlturaDaFiadaCm"], ["SegundaFiada"], ["CompletarFiadas"]), componente: SecaoFiada },
      { id: "substituicoes", titulo: "Substituições", caminhos: fixo(["Substituicoes"]), componente: SecaoSubstituicoes },
    ],
  },
  {
    titulo: "Projeto",
    secoes: [{ id: "catalogo", titulo: "Catálogo de tipos", caminhos: fixo(["Catalogo"]), componente: SecaoCatalogo }],
  },
  {
    titulo: "Avançado",
    avancado: true,
    secoes: [
      { id: "regras", titulo: "Regras", caminhos: fixo(["Regras"]), componente: SecaoRegras },
      { id: "pecas", titulo: "Tabela de peças", caminhos: emCadaLinha("Pecas"), componente: SecaoTabelaDePecas },
      { id: "pesos", titulo: "Pesos", caminhos: emCadaLinha("Pesos"), componente: SecaoPesos },
      { id: "limites", titulo: "Limites do gerador", caminhos: emCadaLinha("Limites"), componente: SecaoLimites },
      { id: "tolerancias", titulo: "Tolerâncias", caminhos: fixo(["Tolerancias"]), componente: SecaoTolerancias },
    ],
  },
];

export const TODAS_AS_SECOES = GRUPOS_DE_SECOES.flatMap((grupo) => grupo.secoes);
