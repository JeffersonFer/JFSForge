/* Listas de opções da janela, usadas por mais de uma seção. */
import type { Referencia, VistasDosFiltros } from "./tipos";

export const referencias: { valor: Referencia; rotulo: string; recomendada?: boolean }[] = [
  { valor: "pontoBase", rotulo: "Ponto base", recomendada: true },
  { valor: "pontoDeLevantamento", rotulo: "Ponto de levantamento" },
  { valor: "origemInterna", rotulo: "Origem interna" },
];

export const tiposDeVista: { chave: keyof VistasDosFiltros; rotulo: string }[] = [
  { chave: "plantas", rotulo: "Plantas" },
  { chave: "elevacoes", rotulo: "Elevações" },
  { chave: "cortes", rotulo: "Cortes" },
  { chave: "vistas3D", rotulo: "Vistas 3D" },
];
