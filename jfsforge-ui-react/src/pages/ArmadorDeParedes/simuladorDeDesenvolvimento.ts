import type { MensagemDoRevit, MensagemParaORevit, ParedeLida } from "./tipos";

/**
 * Só para `npm run dev` (fora do Revit): responde às mensagens como o Revit faria, com dados de exemplo, para ver e
 * ajustar a tela no navegador. O "projeto" fica no localStorage: recarregar a página é como fechar e reabrir a janela,
 * e ao reabrir o modelo "muda" (uma parede apagada, uma com outra altura, uma nova) para exercitar a conferência.
 * Com "?selecao" no endereço (#/armador-de-paredes?selecao), abre como o botão "Aço Horizontal Seleção".
 */
const PAREDES: ParedeLida[] = [
  ...Array.from({ length: 9 }, (_, i) => ({ id: 1001 + i, nome: `Bloco 14 · ${1001 + i}`, nivel: i < 5 ? "Térreo" : "Pav. 1", alturaCm: 280, portas: i % 3 === 0 ? 1 : 0, janelas: i % 2, posicao: i < 6 ? "externa" as const : "interna" as const })),
  ...Array.from({ length: 4 }, (_, i) => ({ id: 2001 + i, nome: `Bloco 14 · ${2001 + i}`, nivel: "Térreo", alturaCm: 300, portas: 0, janelas: 1, posicao: i < 2 ? "externa" as const : "interna" as const })),
  { id: 3001, nome: "Bloco 19 · 3001", nivel: "Cobertura", alturaCm: 120, portas: 0, janelas: 0, posicao: "indefinida" },
];

/** O modelo "depois": 2004 apagada, 1009 subiu para 300 cm, 4001 nova (250 cm). */
const PAREDES_DEPOIS: ParedeLida[] = [
  ...PAREDES.filter((p) => p.id !== 2004).map((p) => (p.id === 1009 ? { ...p, alturaCm: 300 } : p)),
  { id: 4001, nome: "Bloco 14 · 4001", nivel: "Pav. 1", alturaCm: 250, portas: 1, janelas: 0, posicao: "externa" },
];

const CHAVE_DO_ESTADO = "jfsforge.armador.estado";

/** Paredes "selecionadas no Revit" no modo Seleção: duas com caso (280 cm) e a nova (4001, sem caso). */
const SELECAO = [1001, 1002, 4001];

export function simularRevit(mensagem: MensagemParaORevit, responder: (resposta: MensagemDoRevit) => void) {
  const depois = (resposta: MensagemDoRevit, ms = 500) => window.setTimeout(() => responder(resposta), ms);

  switch (mensagem.tipo) {
    case "pronto": {
      const estado = localStorage.getItem(CHAVE_DO_ESTADO);
      const selecao = window.location.hash.includes("selecao") ? SELECAO : null;
      depois({ tipo: "inicio", nomeDoProjeto: "Residencial Exemplo", tiposDeAco: ["Ø 8", "Ø 10", "Ø 12.5"], estado: estado ? JSON.parse(estado) : null, selecao }, 300);
      break;
    }
    case "salvarEstado":
      localStorage.setItem(CHAVE_DO_ESTADO, JSON.stringify(mensagem.estado));
      break;
    case "lerParedesDoModelo":
      depois({ tipo: "paredes", casoId: null, paredes: PAREDES, doModelo: PAREDES.map((p) => p.id) });
      break;
    case "selecionarParedes":
      depois({ tipo: "paredes", casoId: mensagem.casoId, paredes: mensagem.casoId ? PAREDES.slice(9, 11) : PAREDES, doModelo: PAREDES.map((p) => p.id) });
      break;
    case "conferirParedes": {
      // Só a mesma altura: no exemplo, as paredes internas de 300 cm saem externas (contorno próprio).
      const reclassificar = (p: ParedeLida): ParedeLida => (mensagem.perimetro === "mesmaAltura" && p.alturaCm === 300 && p.posicao === "interna" ? { ...p, posicao: "externa" } : p);
      const conhecidas = new Set(mensagem.conhecidas);
      const existentes = new Map(PAREDES_DEPOIS.map((p) => [p.id, p]));
      depois({
        tipo: "paredesConferidas",
        atuais: mensagem.ids.filter((id) => existentes.has(id)).map((id) => reclassificar(existentes.get(id)!)),
        removidas: mensagem.ids.filter((id) => !existentes.has(id)),
        novas: PAREDES_DEPOIS.filter((p) => !conhecidas.has(p.id)),
        doModelo: PAREDES_DEPOIS.map((p) => p.id),
      }, 700);
      break;
    }
    case "descreverParedes": {
      const existentes = new Map(PAREDES_DEPOIS.map((p) => [p.id, p]));
      depois({ tipo: "paredesDescritas", paredes: mensagem.ids.filter((id) => existentes.has(id)).map((id) => existentes.get(id)!) });
      break;
    }
    case "limpar":
      depois({ tipo: "limpo", casoId: mensagem.casoId, paredes: mensagem.paredes, acosApagados: mensagem.paredes.length * 3, blocosDesmarcados: mensagem.paredes.length * 4, blocosEmGrupo: 0, erros: [] }, 700);
      break;
    case "selecionarCintas":
      depois({ tipo: "cintas", casoId: mensagem.casoId, cotas: [{ cm: 260, blocos: [9001, 9002] }, { cm: 120, blocos: [9003] }], foraDoCaso: 0 });
      break;
    case "processar": {
      depois({
        tipo: "processado",
        resultados: mensagem.casos.map((caso, i) => {
          return {
            casoId: caso.id, processado: true, impedido: false,
            cintas: 12 + i, vergas: caso.vergas.portas || caso.vergas.janelas ? 4 : 0, contravergas: caso.vergas.contravergas ? 3 : 0, linteis: i === 0 ? 2 : 0,
            blocosMarcados: 40, blocosEmGrupo: i === 0 ? 2 : 0, aberturasNaCotaDaCinta: 1, acosApagados: caso.paredes.length * 3, emendas: i === 0 ? 2 : 0,
            erros: i === 1 ? ["Parede 2002, cinta a 120 cm: Falha ao calcular diferença de sólidos."] : [],
          };
        }),
      }, 1200);
      break;
    }
    // mostrar e colorir: nada a simular.
  }
}
