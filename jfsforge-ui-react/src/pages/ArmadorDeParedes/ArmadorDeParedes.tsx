import { useCallback, useEffect, useRef, useState } from "react";
import {
  Aviso, Botao, DialogoDeConfirmacao, JanelaCarregando, JanelaErro, JanelaDeConfiguracao, Notificacao, Selo,
  type DadosDaNotificacao, type EstadoDoRodape, type GrupoDeNavegacao,
} from "../../ui";
import { AvisoDoModelo } from "./AvisoDoModelo";
import { CardDoCaso } from "./CardDoCaso";
import {
  assinatura, atualizarComSelecao, cintasDaSelecao, corNova, faltasDoCaso, gerarCasos, idsEmCasos, novoCasoPersonalizado, paraProcessar, recortar, redistribuir,
  situacaoDoCaso,
} from "./casos";
import { aplicarConferencia, paredesConhecidas, restaurarEstado, semPendencias, type Pendencias } from "./estadoSalvo";
import { SecaoCasos } from "./SecaoCasos";
import { SecaoParedes } from "./SecaoParedes";
import { CAMPOS_DA_IDENTIFICACAO, contarRegrasInvalidas, identificacaoDeFabrica, regrasAlteradas, regrasNumericasDeFabrica } from "./regras";
import { SecaoIdentificacao, SecaoRegras, SecaoSelecao } from "./SecoesDeConfiguracao";
import { contar, juntar } from "./textos";
import {
  CONFIGURACOES_DE_FABRICA, MODULO_PADRAO_CM, REGRAS_DE_FABRICA,
  type BaseDoPerimetro, type Caso, type Configuracoes, type MensagemDoRevit, type Ocupado, type ParedeLida, type ResultadoDoCaso,
} from "./tipos";
import { enviarAoRevit as enviar, useRespostasDoRevit } from "./useRevit";

type Secao = "paredes" | "casos" | "identificacao" | "selecao" | "regras";

type Confirmacao = { titulo: string; texto: string; rotulo: string; aoConfirmar: () => void } | null;

/** Espera entre mudanças nos casos e a pintura no Revit (cada pintura é uma transação). */
const ESPERA_DAS_CORES_MS = 300;

/**
 * Armador de Paredes: escolhe as paredes, gera um caso por altura (ou personalizado) e, em cada caso, as cintas,
 * vergas/contravergas e a referência do detalhamento. Processa e reprocessa por caso ou todos (processar limpa as
 * paredes e arma de novo). O estado fica guardado no projeto: ao reabrir, a janela volta como estava e confere as
 * paredes com o modelo.
 *
 * Modo Seleção (botão "Aço Horizontal Seleção"): só as paredes escolhidas no Revit, nos casos do Geral em que estão
 * (recortados nelas). Mudar cintas e vergas muda o caso do Geral; processar arma só as paredes escolhidas.
 */
export function ArmadorDeParedes() {
  const [inicio, setInicio] = useState<{ nomeDoProjeto: string; tiposDeAco: string[]; moduloCm: number } | null>(null);
  const [erroInicial, setErroInicial] = useState<string | null>(null);
  const [config, setConfig] = useState<Configuracoes>(CONFIGURACOES_DE_FABRICA);
  const [secao, setSecao] = useState<Secao>("paredes");
  const [paredes, setParedes] = useState<ParedeLida[]>([]);
  const [paredesDoModelo, setParedesDoModelo] = useState<number[]>([]);
  const [casos, setCasos] = useState<Caso[]>([]);
  const [gerouCasos, setGerouCasos] = useState(false);
  const [selecaoMudou, setSelecaoMudou] = useState(false);
  const [coresLigadas, setCoresLigadas] = useState(true);
  const [pendencias, setPendencias] = useState<Pendencias | null>(null);
  const [entrouEmCasos, setEntrouEmCasos] = useState(false);
  const [ocupado, setOcupado] = useState<Ocupado>(null);
  const [notificacao, setNotificacao] = useState<DadosDaNotificacao | null>(null);
  const [confirmacao, setConfirmacao] = useState<Confirmacao>(null);
  /** Modo Seleção: as paredes escolhidas no Revit (null = Geral). */
  const [selecao, setSelecao] = useState<ReadonlySet<number> | null>(null);

  /** Os casos que a janela mostra e processa: todos, ou no modo Seleção o recorte nas paredes escolhidas. */
  const visiveis = selecao ? recortar(casos, selecao) : casos;

  /** Assinatura de cada caso enviado para processar (vira a "configuração processada" quando o Revit responde). */
  const assinaturasEnviadas = useRef(new Map<string, string>());

  /** Configuração atual do caso, sempre do caso inteiro (no modo Seleção, não do recorte: as paredes contam). */
  const assinaturaAtual = (caso: Caso) => assinatura(casos.find((c) => c.id === caso.id) ?? caso, config.referenciaPadraoCm, config.regras);

  function alterarCaso(id: string, patch: Partial<Caso>) {
    setCasos((anteriores) => anteriores.map((c) => (c.id === id ? { ...c, ...patch } : c)));
  }

  // ---------- Mensagens do Revit ----------

  function receber(mensagem: MensagemDoRevit) {
    switch (mensagem.tipo) {
      case "inicio": return receberInicio(mensagem);
      case "paredes": return receberParedes(mensagem.casoId, mensagem.paredes, mensagem.doModelo);
      case "paredesConferidas": return receberConferencia(mensagem);
      case "paredesDescritas": return receberSelecao(mensagem.paredes);
      case "cintas":
        setOcupado(null);
        setCasos((anteriores) => anteriores.map((c) => (c.id === mensagem.casoId
          ? { ...c, cintas: cintasDaSelecao(mensagem.cotas, c.cintas), blocosForaDoCaso: mensagem.foraDoCaso }
          : c)));
        if (mensagem.foraDoCaso > 0)
          setNotificacao({ tom: "aviso", titulo: `${contar(mensagem.foraDoCaso, "bloco")} fora das paredes do caso`, detalhes: ["Foram ignorados. Escolha blocos que estejam nas paredes deste caso."] });
        return;
      case "selecaoCancelada": return setOcupado(null);
      case "processado": return receberProcessado(mensagem.resultados);
      case "limpo": return receberLimpeza(mensagem);
      case "erro":
        setOcupado(null);
        setErroInicial(mensagem.mensagem);
        return setNotificacao({ tom: "erro", titulo: "O Revit não concluiu a ação", detalhes: [mensagem.mensagem] });
    }
  }

  function receberInicio(mensagem: Extract<MensagemDoRevit, { tipo: "inicio" }>) {
    setInicio({ nomeDoProjeto: mensagem.nomeDoProjeto, tiposDeAco: mensagem.tiposDeAco, moduloCm: mensagem.moduloCm ?? MODULO_PADRAO_CM });
    const estado = restaurarEstado(mensagem.estado);
    const configuracoes = estado?.config ?? CONFIGURACOES_DE_FABRICA;
    if (estado) {
      setConfig(estado.config);
      setParedes(estado.paredes);
      setParedesDoModelo(estado.paredesDoModelo);
      setCasos(estado.casos);
      setGerouCasos(estado.gerouCasos);
      setSelecaoMudou(estado.selecaoMudou);
      setCoresLigadas(estado.coresLigadas);
    }

    // Modo Seleção: descreve as paredes escolhidas; as que não têm caso entram nos casos do Geral pela altura.
    if (mensagem.selecao) {
      setSelecao(new Set(mensagem.selecao));
      setSecao("casos");
      setEntrouEmCasos(true);
      setOcupado({ acao: "conferir", casoId: null });
      enviar({ tipo: "descreverParedes", comentario: configuracoes.comentarioParedes, perimetro: configuracoes.perimetro, ids: mensagem.selecao });
      return;
    }

    // Primeira vez no projeto: começa com todas as paredes do comentário, sem o usuário selecionar.
    if (!estado || (estado.paredes.length === 0 && estado.casos.length === 0)) {
      lerParedesDoModelo(configuracoes);
      return;
    }

    if (estado.gerouCasos) {
      setSecao("casos");
      setEntrouEmCasos(true);
    }

    // O modelo pode ter mudado com a janela fechada: confere as paredes e procura paredes novas.
    const ids = paredesConhecidas(estado.paredes, estado.casos);
    if (ids.length > 0) {
      setOcupado({ acao: "conferir", casoId: null });
      conferirParedes(estado.config, ids, estado.paredesDoModelo);
    }
  }

  function receberParedes(casoId: string | null, escolhidas: ParedeLida[], doModelo: number[]) {
    setOcupado(null);
    setParedesDoModelo(doModelo);
    if (casoId != null) return receberParedesDoCaso(casoId, escolhidas);

    setParedes(escolhidas);
    if (gerouCasos) setSelecaoMudou(true);
    if (escolhidas.length === 0)
      setNotificacao({ tom: "aviso", titulo: "Nenhuma parede", detalhes: [`Só entram paredes com comentário de tipo "${config.comentarioParedes}" (muda em Configurações › Identificação).`] });
  }

  function lerParedesDoModelo({ comentarioParedes, perimetro }: Configuracoes) {
    setOcupado({ acao: "paredes", casoId: null });
    enviar({ tipo: "lerParedesDoModelo", comentario: comentarioParedes, perimetro });
  }

  /** Relê as paredes (existem? altura e posição de agora) e procura paredes novas do comentário. */
  function conferirParedes({ comentarioParedes, perimetro }: Configuracoes, ids: number[], doModelo: number[]) {
    setOcupado({ acao: "conferir", casoId: null });
    enviar({ tipo: "conferirParedes", comentario: comentarioParedes, perimetro, ids, conhecidas: [...new Set([...doModelo, ...ids])] });
  }

  /** Outra base do perímetro muda a posição das paredes: confere de novo, e "Atualizar casos" leva aos casos. */
  function alterarPerimetro(perimetro: BaseDoPerimetro) {
    const novas = { ...config, perimetro };
    setConfig(novas);
    const ids = paredesConhecidas(paredes, casos);
    if (ids.length > 0) conferirParedes(novas, ids, paredesDoModelo);
  }

  /** Paredes escolhidas para um caso saem dos outros casos (uma parede só pode ser armada uma vez). */
  function receberParedesDoCaso(casoId: string, escolhidas: ParedeLida[]) {
    const ids = new Set(escolhidas.map((p) => p.id));
    const movidas = casos
      .filter((c) => c.id !== casoId)
      .map((c) => ({ nome: c.nome, quantidade: c.paredes.filter((p) => ids.has(p.id)).length }))
      .filter((m) => m.quantidade > 0);

    setCasos((anteriores) => anteriores.map((c) =>
      c.id === casoId ? { ...c, paredes: escolhidas } : { ...c, paredes: c.paredes.filter((p) => !ids.has(p.id)) }));

    if (movidas.length > 0)
      setNotificacao({ tom: "aviso", titulo: "Paredes movidas para este caso", detalhes: movidas.map((m) => `${m.quantidade} saíram de "${m.nome}"`) });
  }

  /** Modo Seleção: paredes escolhidas descritas. As que não estão em nenhum caso vão para o caso da altura delas. */
  function receberSelecao(descritas: ParedeLida[]) {
    setOcupado(null);
    setSelecao(new Set(descritas.map((p) => p.id)));
    if (descritas.length === 0) {
      setNotificacao({ tom: "aviso", titulo: "Nenhuma parede da seleção", detalhes: [`Só entram paredes com comentário de tipo "${config.comentarioParedes}".`] });
      return;
    }

    const emCasos = idsEmCasos(casos);
    const semCaso = descritas.filter((p) => !emCasos.has(p.id));
    if (semCaso.length === 0) return;

    const conhecidas = new Set(paredes.map((p) => p.id));
    const { casos: atualizados, criados } = redistribuir(casos, semCaso, config.separarExternasEInternas);
    setCasos(atualizados);
    setParedes([...paredes, ...semCaso.filter((p) => !conhecidas.has(p.id))]);
    setGerouCasos(true);
    setNotificacao({
      tom: "aviso",
      titulo: `${contar(semCaso.length, "parede")} sem caso no Geral`,
      detalhes: [criados > 0 ? `Foram para o caso da altura delas; ${contar(criados, "caso novo", "casos novos")} no fim da lista: configure as cintas.` : "Foram para o caso da altura delas."],
    });
  }

  function receberLimpeza(limpeza: Extract<MensagemDoRevit, { tipo: "limpo" }>) {
    setOcupado(null);
    const limpas = new Set(limpeza.paredes);
    setCasos((anteriores) => anteriores.map((caso) =>
      caso.paredes.some((p) => limpas.has(p.id)) ? { ...caso, processado: false, assinaturaProcessada: null, resultado: null } : caso));

    setNotificacao({
      tom: limpeza.erros.length > 0 || limpeza.blocosEmGrupo > 0 ? "aviso" : "sucesso",
      titulo: `Armações limpas em ${contar(limpeza.paredes.length, "parede")}`,
      detalhes: [
        `${contar(limpeza.acosApagados, "barra")} apagada(s) · ${contar(limpeza.blocosDesmarcados, "bloco")} com SP_CANALETA = 0.`,
        limpeza.blocosEmGrupo > 0 ? `${contar(limpeza.blocosEmGrupo, "bloco")} em grupo ficou(aram) com canaleta: desmarque à mão.` : "",
        ...limpeza.erros,
        "Para desfazer: Ctrl+Z no Revit.",
      ].filter(Boolean),
    });
  }

  function receberConferencia(conferencia: Extract<MensagemDoRevit, { tipo: "paredesConferidas" }>) {
    setOcupado(null);
    const conferido = aplicarConferencia(paredes, casos, conferencia);
    setParedes(conferido.selecao);
    setCasos(conferido.casos);
    setParedesDoModelo(conferencia.doModelo);
    setPendencias(semPendencias(conferido.pendencias) ? null : conferido.pendencias);

    const { removidas, mudaram } = conferido.resumo;
    if (removidas > 0 || mudaram > 0)
      setNotificacao({
        tom: "aviso",
        titulo: "Paredes atualizadas com o modelo",
        detalhes: [
          removidas > 0 ? `${contar(removidas, "parede")} apagada(s) no modelo saiu(íram) dos casos.` : "",
          mudaram > 0 ? `${contar(mudaram, "parede")} com outra altura ou posição.` : "",
        ].filter(Boolean),
      });
  }

  function receberProcessado(resultados: ResultadoDoCaso[]) {
    setOcupado(null);
    const porId = new Map(resultados.map((r) => [r.casoId, r]));
    setCasos((anteriores) => anteriores.map((caso) => {
      const resultado = porId.get(caso.id);
      if (!resultado) return caso;
      const refeito = resultado.processado && !resultado.impedido;
      return {
        ...caso,
        resultado,
        processado: resultado.processado,
        assinaturaProcessada: refeito ? assinaturasEnviadas.current.get(caso.id) ?? null : caso.assinaturaProcessada,
      };
    }));

    const barras = resultados.reduce((soma, r) => soma + r.cintas + r.vergas + r.contravergas + r.linteis, 0);
    const impedidos = resultados.filter((r) => r.impedido).length;
    const comErro = resultados.filter((r) => !r.impedido && r.erros.length > 0).length;
    const detalhes = [
      impedidos > 0 ? `${contar(impedidos, "caso")} não armado(s): aço horizontal em grupo nas paredes.` : "",
      comErro > 0 ? `${contar(comErro, "caso")} com avisos: veja no card.` : "",
      "Para desfazer: Ctrl+Z no Revit.",
    ].filter(Boolean);
    setNotificacao({ tom: impedidos + comErro > 0 ? "aviso" : "sucesso", titulo: `${contar(barras, "barra")} criada(s) em ${contar(resultados.length - impedidos, "caso")}`, detalhes });
  }

  useRespostasDoRevit(receber);

  // ---------- Guardar no projeto e pintar no Revit ----------

  // O Revit guarda o último estado (grava no projeto ao processar e ao fechar a janela).
  useEffect(() => {
    if (!inicio) return;
    enviar({
      tipo: "salvarEstado",
      estado: { versao: 1, config, paredes, paredesDoModelo, casos, gerouCasos, selecaoMudou, coresLigadas },
    });
  }, [inicio, config, paredes, paredesDoModelo, casos, gerouCasos, selecaoMudou, coresLigadas]);

  const pintura = coresLigadas ? visiveis.map((c) => ({ cor: c.cor, paredes: c.paredes.map((p) => p.id) })).filter((c) => c.paredes.length > 0) : [];
  const chaveDaPintura = JSON.stringify(pintura);
  const ultimaPintura = useRef("[]");
  useEffect(() => {
    if (!inicio || chaveDaPintura === ultimaPintura.current) return;
    const espera = window.setTimeout(() => {
      ultimaPintura.current = chaveDaPintura;
      enviar({ tipo: "colorir", casos: JSON.parse(chaveDaPintura) });
    }, ESPERA_DAS_CORES_MS);
    return () => window.clearTimeout(espera);
  }, [inicio, chaveDaPintura]);

  const fecharNotificacao = useCallback(() => setNotificacao(null), []);

  if (!inicio) {
    if (erroInicial) return <JanelaErro titulo="Não foi possível conectar ao Revit" detalhe={erroInicial} />;
    return <JanelaCarregando texto="Conectando ao Revit…" />;
  }

  // ---------- Ações ----------

  const selecionarParedes = () => {
    setNotificacao(null);
    setOcupado({ acao: "paredes", casoId: null });
    enviar({ tipo: "selecionarParedes", casoId: null, comentario: config.comentarioParedes, perimetro: config.perimetro, preSelecionadas: paredes.map((p) => p.id), isolar: config.isolarParedes });
  };

  const gerarOsCasos = () => {
    const gerar = () => {
      setCasos(gerarCasos(paredes, config.separarExternasEInternas));
      setGerouCasos(true);
      setSelecaoMudou(false);
      setPendencias(null);
      setEntrouEmCasos(true);
      setSecao("casos");
      setConfirmacao(null);
    };
    const processados = casos.filter((c) => c.processado).length;
    if (casos.length > 0)
      setConfirmacao({
        titulo: "Gerar os casos do zero?",
        texto: `Os ${contar(casos.length, "caso")} atuais e o que foi configurado neles serão substituídos.${processados > 0 ? ` O aço já criado fica no modelo: processar de novo limpa e refaz cada parede.` : ""} Para manter os casos, use “Atualizar casos”.`,
        rotulo: "Gerar do zero",
        aoConfirmar: gerar,
      });
    else gerar();
  };

  const atualizarCasos = () => {
    const { casos: atualizados, criados } = atualizarComSelecao(casos, paredes, config.separarExternasEInternas);
    setCasos(atualizados);
    setSelecaoMudou(false);
    setNotificacao({ tom: "sucesso", titulo: "Casos atualizados com a seleção", detalhes: [criados > 0 ? `${contar(criados, "caso novo", "casos novos")} no fim da lista.` : "Nenhum caso novo."] });
  };

  const atualizarPendencias = () => {
    if (!pendencias) return;
    const idsSelecionados = new Set(paredes.map((p) => p.id));
    const { casos: atualizados, criados } = redistribuir(casos, [...pendencias.deslocadas, ...pendencias.novas], config.separarExternasEInternas);
    setParedes([...paredes, ...pendencias.novas.filter((p) => !idsSelecionados.has(p.id))]);
    setCasos(atualizados);
    setGerouCasos(true);
    setPendencias(null);
    setNotificacao({ tom: "sucesso", titulo: "Casos atualizados com o modelo", detalhes: [criados > 0 ? `${contar(criados, "caso novo", "casos novos")} no fim da lista.` : "As paredes foram para casos que já existiam."] });
  };

  const novoCaso = () => {
    setCasos((anteriores) => [...anteriores, novoCasoPersonalizado(anteriores)]);
    setNotificacao({ tom: "sucesso", titulo: "Caso criado no fim da lista", detalhes: ["Escolha as paredes dele: elas saem dos outros casos."] });
  };

  const excluirCaso = (caso: Caso) => {
    const excluir = () => { setCasos((anteriores) => anteriores.filter((c) => c.id !== caso.id)); setConfirmacao(null); };
    if (caso.processado || caso.cintas.length > 0)
      setConfirmacao({
        titulo: `Excluir "${caso.nome}"?`,
        texto: caso.processado
          ? `O aço deste caso fica no modelo (use “Limpar” antes, se quiser tirá-lo). As ${contar(caso.paredes.length, "parede")} dele não serão armadas de novo.`
          : `As ${contar(caso.paredes.length, "parede")} deste caso não serão armadas.`,
        rotulo: "Excluir caso",
        aoConfirmar: excluir,
      });
    else excluir();
  };

  const processar = (alvos: Caso[]) => {
    setConfirmacao(null);
    setNotificacao(null);
    setOcupado({ acao: "processar", casoId: alvos.length === 1 ? alvos[0].id : null });
    assinaturasEnviadas.current = new Map(alvos.map((caso) => [caso.id, assinaturaAtual(caso)]));
    enviar({
      tipo: "processar", regras: config.regras, casos: alvos.map((caso) => paraProcessar(caso, config.referenciaPadraoCm)),
      comentario: config.comentarioParedes, perimetro: config.perimetro,
    });
  };

  const processarCaso = (caso: Caso) => {
    if (!caso.processado) return processar([caso]);
    setConfirmacao({
      titulo: `Reprocessar "${caso.nome}"?`,
      texto: `As ${contar(caso.paredes.length, "parede")} do caso são limpas (todo o aço horizontal delas apagado, SP_CANALETA = 0 em todos os blocos) e armadas de novo com a configuração atual. Ctrl+Z no Revit desfaz tudo.`,
      rotulo: "Reprocessar",
      aoConfirmar: () => processar([caso]),
    });
  };

  /** Confirma e limpa as paredes (aço horizontal apagado, SP_CANALETA = 0). casoId null = todos os casos mostrados. */
  const limpar = (casoId: string | null, alvo: Caso[], titulo: string) => {
    const ids = [...new Set(alvo.flatMap((caso) => caso.paredes.map((p) => p.id)))];
    setConfirmacao({
      titulo,
      texto: `Todo o aço horizontal dentro de ${contar(ids.length, "parede")} é apagado (inclusive barras feitas à mão) e todos os blocos delas ficam com SP_CANALETA = 0. Os casos e as configurações ficam. Ctrl+Z no Revit desfaz.`,
      rotulo: "Limpar",
      aoConfirmar: () => {
        setConfirmacao(null);
        setNotificacao(null);
        setOcupado({ acao: "limpar", casoId });
        enviar({ tipo: "limpar", casoId, paredes: ids });
      },
    });
  };

  // ---------- Estado derivado ----------

  const regrasInvalidas = contarRegrasInvalidas(config.regras);
  const comentarioInvalido = config.comentarioParedes.trim() === "";
  const identificacaoAlterada = config.comentarioParedes !== CONFIGURACOES_DE_FABRICA.comentarioParedes || CAMPOS_DA_IDENTIFICACAO.some((c) => config.regras[c] !== REGRAS_DE_FABRICA[c]);
  const tipoDoAcoExiste = inicio.tiposDeAco.includes(config.regras.nomeDoTipoDoAco);
  const configuracaoOk = regrasInvalidas === 0 && tipoDoAcoExiste && Number.isFinite(config.referenciaPadraoCm);

  const porConfigurar = visiveis.filter((c) => faltasDoCaso(c).length > 0);
  const pendentes = visiveis.filter((c) => !c.processado);
  const processados = visiveis.length - pendentes.length;
  const alterados = visiveis.filter((c) => situacaoDoCaso(c, assinaturaAtual(c)) === "alterado").length;
  const podeProcessar = visiveis.length > 0 && porConfigurar.length === 0 && configuracaoOk && !ocupado;

  const motivoGeral =
    visiveis.length === 0 ? (selecao ? "Nenhuma parede selecionada." : "Gere os casos primeiro (em Paredes).")
    : porConfigurar.length > 0 ? `Configure todos os casos: falta em ${juntar(porConfigurar.map((c) => `"${c.nome}"`))}.`
    : !configuracaoOk ? "Corrija as Configurações (tipo do aço ou regras) ou a referência padrão (em Casos)."
    : undefined;

  const reprocessarTodos = () => setConfirmacao({
    titulo: `Reprocessar os ${contar(visiveis.length, "caso")}?`,
    texto: `As paredes de todos os casos${selecao ? " (só as selecionadas)" : ""} são limpas (todo o aço horizontal apagado, SP_CANALETA = 0 em todos os blocos) e armadas de novo com a configuração atual. Ctrl+Z no Revit desfaz tudo.`,
    rotulo: "Reprocessar todos",
    aoConfirmar: () => processar(visiveis),
  });

  const itemCasos = { id: "casos" as const, titulo: "Casos", bloqueado: !selecao && !gerouCasos && casos.length === 0, balao: gerouCasos && !entrouEmCasos ? "Próximo passo" : undefined, marca: porConfigurar.length > 0 ? ("erro" as const) : undefined };
  const nav: GrupoDeNavegacao<Secao>[] = [
    { titulo: selecao ? "Seleção" : "Geral", itens: selecao ? [itemCasos] : [
      { id: "paredes", titulo: "Paredes", balao: paredes.length === 0 ? "Comece por aqui" : undefined, marca: pendencias || (gerouCasos && selecaoMudou) ? "alterado" : undefined },
      itemCasos,
    ] },
    { titulo: "Configurações", avancado: true, itens: [
      { id: "identificacao", titulo: "Identificação", marca: comentarioInvalido || !tipoDoAcoExiste ? "erro" : identificacaoAlterada ? "alterado" : undefined },
      { id: "selecao", titulo: "Seleção no Revit", marca: config.isolarParedes !== CONFIGURACOES_DE_FABRICA.isolarParedes || config.isolamentoDasCintas !== CONFIGURACOES_DE_FABRICA.isolamentoDasCintas ? "alterado" : undefined },
      { id: "regras", titulo: "Regras", marca: regrasInvalidas > 0 ? "erro" : regrasAlteradas(config.regras) ? "alterado" : undefined },
    ] },
  ];

  const estado: EstadoDoRodape =
    ocupado?.acao === "conferir" ? { tom: "naoSalvo", texto: "Conferindo as paredes com o modelo…" }
    : selecao && visiveis.length === 0 ? { tom: "naoSalvo", texto: "Nenhuma parede selecionada para armar" }
    : paredes.length === 0 && casos.length === 0 ? { tom: "naoSalvo", texto: "Comece selecionando as paredes" }
    : visiveis.length === 0 ? { tom: "naoSalvo", texto: "Gere os casos para configurar cada altura" }
    : !configuracaoOk ? { tom: "erro", texto: "Corrija as Configurações antes de processar" }
    : porConfigurar.length > 0 ? { tom: "naoSalvo", texto: `${porConfigurar.length} de ${contar(visiveis.length, "caso")} por configurar` }
    : pendentes.length > 0 ? { tom: "salvo", texto: `Pronto · ${contar(pendentes.length, "caso")} para processar` }
    : alterados > 0 ? { tom: "naoSalvo", texto: `${contar(alterados, "caso alterado", "casos alterados")} depois de processar · reprocesse` }
    : { tom: "salvo", texto: "Todos os casos processados · Ctrl+Z no Revit desfaz" };

  // Só os processos de fundo mostram a parede; "paredes" aguarda a seleção do usuário no Revit.
  const ocupadoTexto = ocupado
    ? ({ conferir: "Conferindo as paredes com o modelo…", processar: "Processando os casos…", limpar: "Limpando o caso…" } as Record<string, string>)[ocupado.acao]
    : undefined;

  const paredesSelecionadas = visiveis.reduce((soma, c) => soma + c.paredes.length, 0);
  const avisoDaSelecao = selecao && (
    <Aviso tom="informacao" titulo={`Seleção: ${contar(paredesSelecionadas, "parede")} em ${contar(visiveis.length, "caso")}`}>
      Só as paredes selecionadas são armadas. Os casos são os do Aço Horizontal Geral: mudar cintas, vergas ou referência aqui muda o caso lá também.
    </Aviso>
  );

  const avisoDoModelo = pendencias && (
    <AvisoDoModelo pendencias={pendencias} desligado={!!ocupado} atualizar={atualizarPendencias} ignorar={() => setPendencias(null)} />
  );

  return (
    <JanelaDeConfiguracao
      titulo="Armador de Paredes"
      subtitulo={`JFS Forge · Aço horizontal ${selecao ? "da seleção" : "geral"}: cintas, vergas e contravergas${inicio.nomeDoProjeto ? ` · ${inicio.nomeDoProjeto}` : ""}`}
      selo={selecao
        ? <Selo tom="destaque">{contar(paredesSelecionadas, "parede selecionada", "paredes selecionadas")} · {contar(visiveis.length, "caso")}</Selo>
        : paredes.length > 0 ? <Selo tom={casos.length > 0 ? "destaque" : "forte"}>{contar(paredes.length, "parede")}{casos.length > 0 ? ` · ${contar(casos.length, "caso")}` : ""}</Selo> : undefined}
      grupos={nav}
      itemAtual={secao}
      aoEscolher={(id) => { if (id === "casos") setEntrouEmCasos(true); setSecao(id); }}
      legendaDoAlterado="Diferente do padrão ou com mudança"
      estado={estado}
      ocupado={ocupadoTexto || undefined}
      acoes={<>
        <Botao variante="refazer" disabled={!podeProcessar || processados === 0} title={motivoGeral ?? (processados === 0 ? "Nenhum caso processado ainda." : undefined)} onClick={reprocessarTodos}>
          Reprocessar todos
        </Botao>
        <Botao variante="primario" disabled={!podeProcessar || pendentes.length === 0} title={motivoGeral ?? (pendentes.length === 0 ? "Todos os casos já foram processados: use Reprocessar." : undefined)} onClick={() => processar(pendentes)}>
          {ocupado?.acao === "processar" && ocupado.casoId == null ? "Processando…" : `Processar todos${pendentes.length > 0 ? ` (${pendentes.length})` : ""}`}
        </Botao>
      </>}
      sobreposicao={<>
        {notificacao && <Notificacao notificacao={notificacao} aoFechar={fecharNotificacao} />}
        {confirmacao && (
          <DialogoDeConfirmacao titulo={confirmacao.titulo} texto={confirmacao.texto} rotuloDeConfirmar={confirmacao.rotulo}
            aoConfirmar={confirmacao.aoConfirmar} aoCancelar={() => setConfirmacao(null)} />
        )}
      </>}
    >
      {secao === "paredes" && (
        <SecaoParedes
          paredes={paredes} casos={casos} gerouCasos={gerouCasos} selecaoMudou={selecaoMudou} ocupado={ocupado}
          comentario={config.comentarioParedes} comentarioInvalido={comentarioInvalido}
          separar={config.separarExternasEInternas} alterarSeparar={(separarExternasEInternas) => setConfig((c) => ({ ...c, separarExternasEInternas }))}
          perimetro={config.perimetro} alterarPerimetro={alterarPerimetro}
          selecionar={selecionarParedes} lerDoModelo={() => lerParedesDoModelo(config)} gerar={gerarOsCasos} atualizarCasos={atualizarCasos}
          mostrar={() => enviar({ tipo: "mostrar", ids: paredes.map((p) => p.id) })}
          irParaIdentificacao={() => setSecao("identificacao")}
          avisoDoModelo={avisoDoModelo}
        />
      )}
      {secao === "casos" && (
        <SecaoCasos
          referenciaPadraoCm={config.referenciaPadraoCm} alterarReferenciaPadrao={(referenciaPadraoCm) => setConfig((c) => ({ ...c, referenciaPadraoCm }))}
          coresLigadas={coresLigadas} alterarCores={setCoresLigadas}
          pintarDeNovo={() => { ultimaPintura.current = chaveDaPintura; enviar({ tipo: "colorir", casos: pintura }); }}
          ocupado={ocupado} semCasos={visiveis.length === 0} novoCaso={selecao ? undefined : novoCaso}
          limparTodas={() => limpar(null, visiveis, selecao ? "Limpar as paredes selecionadas?" : "Limpar as paredes de todos os casos?")}
          podeLimpar={visiveis.some((c) => c.paredes.length > 0)}
          avisoDaSelecao={avisoDaSelecao} avisoDoModelo={selecao ? undefined : avisoDoModelo}
        >
          {visiveis.map((caso, indice) => (
            <CardDoCaso
              key={caso.id} caso={caso} numero={indice + 1} situacao={situacaoDoCaso(caso, assinaturaAtual(caso))}
              ocupado={ocupado} configuracaoOk={configuracaoOk} referenciaPadraoCm={config.referenciaPadraoCm} moduloCm={inicio.moduloCm}
              alterar={(patch) => alterarCaso(caso.id, patch)}
              trocarCor={() => alterarCaso(caso.id, { cor: corNova(casos.map((c) => c.cor), caso.cor) })}
              selecionarParedes={selecao ? undefined : () => { setOcupado({ acao: "paredes", casoId: caso.id }); enviar({ tipo: "selecionarParedes", casoId: caso.id, comentario: config.comentarioParedes, perimetro: config.perimetro, preSelecionadas: caso.paredes.map((p) => p.id), isolar: config.isolarParedes }); }}
              selecionarCintas={() => { setOcupado({ acao: "cintas", casoId: caso.id }); enviar({ tipo: "selecionarCintas", casoId: caso.id, paredes: caso.paredes.map((p) => p.id), preSelecionados: caso.cintas.flatMap((c) => c.blocos), isolamento: config.isolamentoDasCintas }); }}
              mostrar={(ids) => enviar({ tipo: "mostrar", ids })}
              processar={() => processarCaso(caso)}
              limpar={() => limpar(caso.id, [caso], `Limpar as armações de "${caso.nome}"?`)}
              excluir={selecao ? undefined : () => excluirCaso(caso)}
            />
          ))}
        </SecaoCasos>
      )}
      {secao === "identificacao" && (
        <SecaoIdentificacao
          config={config} tiposDeAco={inicio.tiposDeAco} tipoDoAcoExiste={tipoDoAcoExiste} comentarioInvalido={comentarioInvalido}
          alterar={(patch) => setConfig((c) => ({ ...c, ...patch, regras: { ...c.regras, ...(patch.regras ?? {}) } }))}
          restaurar={() => setConfig((c) => ({ ...c, comentarioParedes: CONFIGURACOES_DE_FABRICA.comentarioParedes, regras: { ...c.regras, ...identificacaoDeFabrica() } }))}
        />
      )}
      {secao === "selecao" && (
        <SecaoSelecao
          config={config}
          alterar={(patch) => setConfig((c) => ({ ...c, ...patch }))}
          restaurar={() => setConfig((c) => ({ ...c, isolarParedes: CONFIGURACOES_DE_FABRICA.isolarParedes, isolamentoDasCintas: CONFIGURACOES_DE_FABRICA.isolamentoDasCintas }))}
        />
      )}
      {secao === "regras" && (
        <SecaoRegras
          regras={config.regras}
          alterar={(patch) => setConfig((c) => ({ ...c, regras: { ...c.regras, ...patch } }))}
          restaurar={() => setConfig((c) => ({ ...c, regras: { ...c.regras, ...regrasNumericasDeFabrica() } }))}
        />
      )}
    </JanelaDeConfiguracao>
  );
}
