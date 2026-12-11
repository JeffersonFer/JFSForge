/** Regras dos casos (funções puras): criar, distribuir paredes por altura, cores, o que falta e o que vai para o Revit. */
import { formatar } from "./textos";
import type { Caso, CasoParaProcessar, CotaDeCinta, ChaveDoCaso, ParedeLida, PosicaoDaParede, Regras } from "./tipos";

/** Paredes com diferença de altura até isso contam como a mesma altura (arredondamentos). */
export const TOLERANCIA_DE_ALTURA_CM = 0.5;

let contador = 0;
const novoId = () => `caso-${Date.now().toString(36)}-${++contador}`;

// ---------- Cores ----------

/** Cores bem distintas entre si, que aparecem tanto no tema escuro da janela quanto nas vistas do Revit. */
const PALETA = ["#e6194b", "#3cb44b", "#4363d8", "#f58231", "#911eb4", "#42d4f4", "#f032e6", "#bfef45", "#469990", "#9a6324", "#ffe119", "#aaffc3", "#808000", "#fabed4", "#e6beff"];

/** Cor sorteada entre as da paleta que nenhum outro caso usa (acabando a paleta, uma cor qualquer). */
export function corNova(emUso: string[], atual?: string): string {
  const livres = PALETA.filter((cor) => !emUso.includes(cor) && cor !== atual);
  if (livres.length > 0) return livres[Math.floor(Math.random() * livres.length)];
  const canal = () => Math.floor(64 + Math.random() * 160).toString(16).padStart(2, "0");
  return `#${canal()}${canal()}${canal()}`;
}

// ---------- Criar ----------

export function casoVazio(nome: string, origem: Caso["origem"], cor: string, chave: ChaveDoCaso | null = null, paredes: ParedeLida[] = []): Caso {
  return {
    id: novoId(),
    nome,
    origem,
    chave,
    cor,
    paredes,
    cintas: [],
    blocosForaDoCaso: 0,
    referenciaCm: null,
    vergas: { ligado: true, portas: true, janelas: true, contravergas: true },
    marcarCanaleta: true,
    processado: false,
    assinaturaProcessada: null,
    resultado: null,
  };
}

export function novoCasoPersonalizado(casos: Caso[]): Caso {
  const numero = casos.filter((c) => c.origem === "personalizado").length + 1;
  return casoVazio(`Caso personalizado ${numero}`, "personalizado", corNova(casos.map((c) => c.cor)));
}

// ---------- Paredes por altura ----------

/** Paredes agrupadas por altura, da mais baixa para a mais alta. */
export function agruparPorAltura(paredes: ParedeLida[]): { alturaCm: number; paredes: ParedeLida[] }[] {
  const grupos: { alturaCm: number; paredes: ParedeLida[] }[] = [];
  for (const parede of [...paredes].sort((a, b) => a.alturaCm - b.alturaCm)) {
    const grupo = grupos.find((g) => Math.abs(g.alturaCm - parede.alturaCm) <= TOLERANCIA_DE_ALTURA_CM);
    if (grupo) grupo.paredes.push(parede);
    else grupos.push({ alturaCm: parede.alturaCm, paredes: [parede] });
  }
  return grupos;
}

export const contarPorPosicao = (paredes: ParedeLida[]) => ({
  externas: paredes.filter((p) => p.posicao === "externa").length,
  internas: paredes.filter((p) => p.posicao === "interna").length,
  indefinidas: paredes.filter((p) => p.posicao === "indefinida").length,
});

const ORDEM_DA_POSICAO: Record<PosicaoDaParede, number> = { externa: 0, interna: 1, indefinida: 2 };
const NOME_DA_POSICAO: Record<PosicaoDaParede, string> = { externa: "Externas", interna: "Internas", indefinida: "Sem posição" };

function nomeDaChave(chave: ChaveDoCaso): string {
  const altura = `${formatar(chave.alturaCm)} cm`;
  return chave.posicao ? `${NOME_DA_POSICAO[chave.posicao]} de ${altura}` : `Paredes de ${altura}`;
}

/** A parede é da altura (e da posição, se o caso separa) de um caso gerado por altura. */
export function cabeNoCaso(parede: ParedeLida, caso: Caso): boolean {
  if (caso.chave == null) return false;
  return Math.abs(parede.alturaCm - caso.chave.alturaCm) <= TOLERANCIA_DE_ALTURA_CM
    && (caso.chave.posicao == null || caso.chave.posicao === parede.posicao);
}

/**
 * Põe cada parede no caso por altura que combina com ela; sem caso que combine, cria um (no fim da lista, com cor
 * nova). Com `separar`, os casos novos são por altura e posição (externas, internas, sem posição).
 */
function distribuir(casos: Caso[], paredes: ParedeLida[], separar: boolean): { casos: Caso[]; criados: number } {
  const resultado = casos.map((caso) => ({ ...caso, paredes: [...caso.paredes] }));
  let criados = 0;

  const ordenadas = [...paredes].sort((a, b) => a.alturaCm - b.alturaCm || ORDEM_DA_POSICAO[a.posicao] - ORDEM_DA_POSICAO[b.posicao]);
  for (const parede of ordenadas) {
    let caso = resultado.find((c) => cabeNoCaso(parede, c));
    if (!caso) {
      const chave: ChaveDoCaso = { alturaCm: parede.alturaCm, posicao: separar ? parede.posicao : null };
      caso = casoVazio(nomeDaChave(chave), "altura", corNova(resultado.map((c) => c.cor)), chave);
      resultado.push(caso);
      criados++;
    }
    caso.paredes.push(parede);
  }

  return { casos: resultado, criados };
}

/** Um caso por altura (e por posição, com `separar`). */
export const gerarCasos = (paredes: ParedeLida[], separar: boolean) => distribuir([], paredes, separar).casos;

/** Caso por altura que ficou sem paredes e nunca foi processado não serve mais para nada. */
const descartavel = (caso: Caso) => caso.origem === "altura" && caso.paredes.length === 0 && !caso.processado;

export const idsEmCasos = (casos: Caso[]) => new Set(casos.flatMap((c) => c.paredes.map((p) => p.id)));

/** Tira as paredes dos casos (os casos por altura que esvaziarem somem, se não foram processados). */
export function tirarParedes(casos: Caso[], ids: Set<number>): Caso[] {
  return casos
    .map((caso) => (caso.paredes.some((p) => ids.has(p.id)) ? { ...caso, paredes: caso.paredes.filter((p) => !ids.has(p.id)) } : caso))
    .filter((caso) => !descartavel(caso));
}

/** Tira as paredes de onde estão e as redistribui pela altura/posição de agora. */
export function redistribuir(casos: Caso[], paredes: ParedeLida[], separar: boolean) {
  return distribuir(tirarParedes(casos, new Set(paredes.map((p) => p.id))), paredes, separar);
}

/**
 * Leva para os casos uma seleção nova sem perder o que foi configurado: paredes que saíram da seleção saem dos casos
 * por altura; as que entraram vão para o caso da altura delas (ou para um caso novo).
 */
export function atualizarComSelecao(casos: Caso[], selecao: ParedeLida[], separar: boolean) {
  const selecionadas = new Set(selecao.map((p) => p.id));
  const sairam = new Set(casos.filter((c) => c.origem === "altura").flatMap((c) => c.paredes).filter((p) => !selecionadas.has(p.id)).map((p) => p.id));
  const mantidos = tirarParedes(casos, sairam);
  const emCasos = idsEmCasos(mantidos);
  return distribuir(mantidos, selecao.filter((p) => !emCasos.has(p.id)), separar);
}

/** Diferenças entre a seleção e os casos (para avisar que a seleção mudou). */
export function diferencaDaSelecao(casos: Caso[], selecao: ParedeLida[]) {
  const selecionadas = new Set(selecao.map((p) => p.id));
  const emCasos = idsEmCasos(casos);
  return {
    semCaso: selecao.filter((p) => !emCasos.has(p.id)).length,
    foraDaSelecao: casos.filter((c) => c.origem === "altura").flatMap((c) => c.paredes).filter((p) => !selecionadas.has(p.id)).length,
  };
}

// ---------- Estado do caso ----------

/** O que falta para o caso poder ser processado (vazio = pronto). */
export function faltasDoCaso(caso: Caso): string[] {
  const faltas: string[] = [];
  if (caso.paredes.length === 0) faltas.push("paredes");
  if (caso.cintas.length === 0) faltas.push("cintas");
  if (caso.referenciaCm != null && !Number.isFinite(caso.referenciaCm)) faltas.push("cota de referência");
  if (caso.vergas.ligado && !caso.vergas.portas && !caso.vergas.janelas && !caso.vergas.contravergas) faltas.push("o que armar nas aberturas");
  return faltas;
}

/** Cotas novas de uma seleção de blocos: a que já existia mantém o "só no trecho externo"; a nova começa ligada. */
export const cintasDaSelecao = (novas: Omit<CotaDeCinta, "soNoTrechoExterno">[], anteriores: CotaDeCinta[]): CotaDeCinta[] =>
  novas.map((cota) => ({ ...cota, soNoTrechoExterno: anteriores.find((a) => a.cm === cota.cm)?.soNoTrechoExterno ?? true }));

export function paraProcessar(caso: Caso, referenciaPadraoCm: number): CasoParaProcessar {
  return {
    id: caso.id,
    nome: caso.nome,
    paredes: caso.paredes.map((p) => p.id),
    cintasCm: caso.cintas.map((c) => c.cm),
    cintasSoNoTrechoExternoCm: caso.cintas.filter((c) => c.soNoTrechoExterno).map((c) => c.cm),
    referenciaCm: caso.referenciaCm ?? referenciaPadraoCm,
    vergas: {
      portas: caso.vergas.ligado && caso.vergas.portas,
      janelas: caso.vergas.ligado && caso.vergas.janelas,
      contravergas: caso.vergas.ligado && caso.vergas.contravergas,
    },
    marcarCanaleta: caso.marcarCanaleta,
  };
}

/** Tudo o que muda o aço criado pelo caso (o nome não entra). */
export function assinatura(caso: Caso, referenciaPadraoCm: number, regras: Regras): string {
  const dados = paraProcessar(caso, referenciaPadraoCm);
  return JSON.stringify({ ...dados, nome: undefined, paredes: [...dados.paredes].sort((a, b) => a - b), regras });
}

export type SituacaoDoCaso = "falta" | "pronto" | "processado" | "alterado";

export function situacaoDoCaso(caso: Caso, assinaturaAtual: string): SituacaoDoCaso {
  if (caso.processado) return caso.assinaturaProcessada != null && caso.assinaturaProcessada !== assinaturaAtual ? "alterado" : "processado";
  return faltasDoCaso(caso).length > 0 ? "falta" : "pronto";
}

/**
 * Modo Seleção: os casos que têm paredes selecionadas, cada um só com elas. O id é o do caso do Geral: mudar cintas,
 * vergas ou referência no recorte muda o caso de verdade.
 */
export function recortar(casos: Caso[], selecao: ReadonlySet<number>): Caso[] {
  return casos
    .map((caso) => ({ ...caso, paredes: caso.paredes.filter((p) => selecao.has(p.id)) }))
    .filter((caso) => caso.paredes.length > 0);
}
