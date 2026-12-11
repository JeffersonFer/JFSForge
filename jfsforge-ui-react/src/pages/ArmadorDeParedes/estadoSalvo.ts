/**
 * Reabrir a janela como ela estava: ler o estado guardado no projeto e conferir as paredes com o modelo de agora
 * (o modelo pode ter mudado com a janela fechada). Funções puras.
 */
import { cabeNoCaso, casoVazio, corNova, idsEmCasos, tirarParedes, TOLERANCIA_DE_ALTURA_CM } from "./casos";
import { CONFIGURACOES_DE_FABRICA, REGRAS_DE_FABRICA, type Caso, type Configuracoes, type EstadoSalvo, type ParedeLida } from "./tipos";

/** Estado guardado → estado da janela, completando o que faltar com os padrões (versões antigas ou dados estragados). */
export function restaurarEstado(guardado: unknown): EstadoSalvo | null {
  if (!guardado || typeof guardado !== "object") return null;
  const estado = guardado as Partial<EstadoSalvo>;
  if (estado.versao !== 1 || !Array.isArray(estado.casos) || !Array.isArray(estado.paredes)) return null;

  const cores: string[] = [];
  const casos = estado.casos.map((salvo): Caso => {
    const cor = salvo.cor || corNova(cores);
    cores.push(cor);
    const base = casoVazio(salvo.nome ?? "Caso", salvo.origem ?? "personalizado", cor, salvo.chave ?? null);
    const processado = salvo.processado === true;
    return {
      ...base,
      ...salvo,
      cor,
      vergas: { ...base.vergas, ...salvo.vergas },
      cintas: (salvo.cintas ?? []).map((cota) => ({ ...cota, soNoTrechoExterno: cota.soNoTrechoExterno ?? true })),
      processado,
      assinaturaProcessada: processado ? salvo.assinaturaProcessada ?? null : null,
      resultado: processado ? salvo.resultado ?? null : null,
    };
  });

  return {
    versao: 1,
    config: restaurarConfiguracoes(estado.config),
    paredes: estado.paredes,
    paredesDoModelo: Array.isArray(estado.paredesDoModelo) ? estado.paredesDoModelo : [],
    casos,
    gerouCasos: estado.gerouCasos ?? casos.length > 0,
    selecaoMudou: estado.selecaoMudou ?? false,
    coresLigadas: estado.coresLigadas ?? true,
  };
}

function restaurarConfiguracoes(salvas: Partial<Configuracoes> | undefined): Configuracoes {
  return { ...CONFIGURACOES_DE_FABRICA, ...salvas, regras: { ...REGRAS_DE_FABRICA, ...salvas?.regras } };
}

/** Paredes que a janela conhece (seleção e casos): as que se conferem com o modelo ao reabrir. */
export const paredesConhecidas = (selecao: ParedeLida[], casos: Caso[]) => [...new Set([...selecao.map((p) => p.id), ...idsEmCasos(casos)])];

export type Conferencia = { atuais: ParedeLida[]; removidas: number[]; novas: ParedeLida[] };

/** Mudanças no modelo que esperam a decisão do usuário. */
export type Pendencias = {
  /** Paredes que mudaram de altura ou de posição e não combinam mais com o caso por altura em que estão. */
  deslocadas: ParedeLida[];
  /** Paredes novas no modelo (com o comentário de tipo). */
  novas: ParedeLida[];
};

export const semPendencias = (pendencias: Pendencias | null) => !pendencias || (pendencias.deslocadas.length === 0 && pendencias.novas.length === 0);

/**
 * Aplica o que não depende de decisão (paredes apagadas saem; altura, posição e aberturas são atualizadas) e devolve
 * o que depende: paredes que não combinam mais com o caso e paredes novas.
 */
export function aplicarConferencia(selecao: ParedeLida[], casos: Caso[], conferencia: Conferencia) {
  const atuais = new Map(conferencia.atuais.map((p) => [p.id, p]));
  const removidas = new Set(conferencia.removidas);
  const atualizar = (parede: ParedeLida) => atuais.get(parede.id) ?? parede;

  const conhecidas = new Map([...selecao, ...casos.flatMap((c) => c.paredes)].map((p) => [p.id, p]));
  const mudaram = [...conhecidas.values()].filter((antes) => {
    const agora = atuais.get(antes.id);
    return agora != null && (Math.abs(agora.alturaCm - antes.alturaCm) > TOLERANCIA_DE_ALTURA_CM || agora.posicao !== antes.posicao);
  }).length;

  const novaSelecao = selecao.filter((p) => !removidas.has(p.id)).map(atualizar);
  const novosCasos = tirarParedes(casos, removidas).map((caso) => ({ ...caso, paredes: caso.paredes.map(atualizar) }));
  const deslocadas = novosCasos.filter((c) => c.origem === "altura").flatMap((c) => c.paredes.filter((p) => !cabeNoCaso(p, c)));

  return {
    selecao: novaSelecao,
    casos: novosCasos,
    pendencias: { deslocadas, novas: conferencia.novas } satisfies Pendencias,
    resumo: { removidas: [...conhecidas.keys()].filter((id) => removidas.has(id)).length, mudaram },
  };
}
