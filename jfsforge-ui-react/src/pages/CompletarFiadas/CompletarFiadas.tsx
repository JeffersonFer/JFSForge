import { useCallback, useEffect, useState } from "react";
import {
  Aviso, Botao, EntradaNumerica, Grupo, Interruptor, JanelaCarregando, JanelaErro, JanelaDeConfiguracao,
  Notificacao, Segmentado, Selecao, Selo, SeparadorDeAcoes, TituloDeBloco, type DadosDaNotificacao, type EstadoDoRodape,
} from "../../ui";
import {
  enviarParaORevit, type CardDeAltura, type EscolhaDoCard, type FiadaPlanejada,
  type MensagemDoRevit, type ModoInterferencia, type TipoDeFiada,
} from "./tipos";
import { alturaDaFiada, basesDasFiadas, customInvalida, reconciliar } from "./reconciliacao";
import styles from "./CompletarFiadas.module.css";

type Estado = { nomeDoProjeto: string; cards: CardDeAltura[]; avisos: string[] };

/** O que o usuário mexeu num card (espelha EscolhaDoCard). */
type EstadoDoCard = {
  fiadas: FiadaPlanejada[];
  modos: Record<string, ModoInterferencia>;
  destravar: boolean;
  ignorar: boolean;
  ignorarLaje: boolean;
  ignorarPatamar: boolean;
};

const formatar = (numero: number) => numero.toLocaleString("pt-BR", { maximumFractionDigits: 1 });

const OPCOES_DE_TIPO: { valor: TipoDeFiada; rotulo: string }[] = [
  { valor: "normal", rotulo: "Normal" },
  { valor: "bloco11", rotulo: "Bloco de 11" },
  { valor: "custom", rotulo: "Altura personalizada" },
];

/** Opções de tipo de fiada; some o "bloco de 11" nos projetos que não usam esse bloco (tudo vira cortado). */
const opcoesDeTipo = (considerarBloco11: boolean) =>
  considerarBloco11 ? OPCOES_DE_TIPO : OPCOES_DE_TIPO.filter((opcao) => opcao.valor !== "bloco11");

/** Estado do card; com sugestao, a pilha e os modos que o motor sugere (em vez dos gravados). */
function estadoInicial(card: CardDeAltura, sugestao = false): EstadoDoCard {
  return {
    fiadas: (sugestao ? card.FiadasSugeridas : card.Fiadas).map((fiada) => ({ ...fiada })),
    modos: Object.fromEntries(card.Interferencias.map((i) => [i.Id, sugestao ? i.ModoSugerido : i.Modo])),
    destravar: false,
    ignorar: false,
    ignorarLaje: false,
    ignorarPatamar: true, // patamar em desenvolvimento: ignorado por padrão (travado)
  };
}

/** Uma interferência é ignorada pelo geral ou pelo toggle do seu tipo. */
function interferenciaIgnorada(tipo: "Laje" | "Patamar", estado: EstadoDoCard): boolean {
  if (estado.ignorar) return true;
  return tipo === "Laje" ? estado.ignorarLaje : estado.ignorarPatamar;
}

/** Interferências que entram na conta deste card (tira as ignoradas pelo geral ou pelo tipo). */
function interferenciasDoCard(card: CardDeAltura, estado: EstadoDoCard) {
  return card.Interferencias.filter((i) => !interferenciaIgnorada(i.Tipo, estado));
}

/** Um card está pronto quando as alturas personalizadas são válidas e a pilha bate (ou os limites foram destravados). */
function cardPronto(card: CardDeAltura, estado: EstadoDoCard): boolean {
  if (estado.fiadas.some((fiada) => customInvalida(fiada, card))) return false;
  return reconciliar(estado.fiadas, card, interferenciasDoCard(card, estado), estado.modos).estado === "bate" || estado.destravar;
}

/** Janela do comando Completar fiadas (D19): um card por altura; o usuário compõe a pilha e trata as interferências. */
export function CompletarFiadas() {
  const [estado, setEstado] = useState<Estado | null>(null);
  const [porCard, setPorCard] = useState<Record<string, EstadoDoCard>>({});
  const [considerarBloco11, setConsiderarBloco11] = useState(true);
  const [autocompletar, setAutocompletar] = useState(false);
  const [autocompletarEmDesenvolvimento, setAutocompletarEmDesenvolvimento] = useState(false);
  const [notificacao, setNotificacao] = useState<DadosDaNotificacao | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [erroInicial, setErroInicial] = useState<string | null>(null);

  useEffect(() => {
    const aoReceber = (evento: MessageEvent) => {
      const mensagem = evento.data as MensagemDoRevit;
      if (mensagem.tipo === "carregar") {
        setEstado({ nomeDoProjeto: mensagem.nomeDoProjeto, cards: mensagem.cards, avisos: mensagem.avisos });
        setPorCard(Object.fromEntries(mensagem.cards.map((card) => [card.Id, estadoInicial(card)])));
        setConsiderarBloco11(mensagem.cards[0]?.ConsiderarBlocoDe11 ?? true);
        setAutocompletar(mensagem.autocompletar ?? false);
        setAutocompletarEmDesenvolvimento(mensagem.autocompletarEmDesenvolvimento ?? false);
      } else if (mensagem.tipo === "erro") {
        setEnviando(false);
        setErroInicial(mensagem.mensagem);
        setNotificacao({ tom: "erro", titulo: "Não foi possível completar", detalhes: [mensagem.mensagem] });
      }
    };

    window.chrome?.webview?.addEventListener("message", aoReceber);
    enviarParaORevit({ tipo: "pronto" });

    // Fora do Revit (npm run dev): exemplo para ver e ajustar o visual.
    if (import.meta.env.DEV && !window.chrome?.webview) {
      import("./exemploDeDesenvolvimento.json").then((exemplo) =>
        aoReceber(new MessageEvent("message", { data: exemplo.default as unknown as MensagemDoRevit })));
    }

    return () => window.chrome?.webview?.removeEventListener("message", aoReceber);
  }, []);

  const fecharNotificacao = useCallback(() => setNotificacao(null), []);
  const mudarCard = useCallback((id: string, novo: EstadoDoCard) => setPorCard((anterior) => ({ ...anterior, [id]: novo })), []);

  // Liga/desliga "usar o bloco de 11": grava no projeto na hora e, ao desligar, as fiadas de bloco de 11 viram cortadas.
  const mudarBloco11 = useCallback((considerar: boolean) => {
    setConsiderarBloco11(considerar);
    if (!considerar && estado) {
      setPorCard((anterior) => {
        const novo = { ...anterior };
        for (const card of estado.cards) {
          const e = novo[card.Id];
          if (!e) continue;
          novo[card.Id] = {
            ...e,
            fiadas: e.fiadas.map((fiada) => (fiada.tipo === "bloco11" ? { tipo: "custom", alturaBlocoCm: card.BlocoDe11Cm } : fiada)),
          };
        }
        return novo;
      });
    }
    enviarParaORevit({ tipo: "configBloco11", considerar });
  }, [estado]);

  // Autocompletar (docs/autocompletar.md): grava no projeto na hora. Ligado, a 1ª/2ª fiada chama o completar sozinho.
  const mudarAutocompletar = useCallback((ligado: boolean) => {
    setAutocompletar(ligado);
    enviarParaORevit({ tipo: "configAutocompletar", ligado });
  }, []);

  if (!estado) {
    if (erroInicial) return <JanelaErro titulo="Não foi possível ler as paredes" detalhe={erroInicial} />;
    return <JanelaCarregando texto="Lendo as paredes do Revit…" />;
  }

  const quantidadeDeParedes = estado.cards.reduce((soma, card) => soma + card.Paredes.length, 0);
  const cardsComProblema = estado.cards.filter((card) => porCard[card.Id] && !cardPronto(card, porCard[card.Id])).length;
  const tudoPronto = estado.cards.length > 0 && cardsComProblema === 0;
  const estadoDoRodape: EstadoDoRodape = tudoPronto
    ? { tom: "salvo", texto: `Pronto para completar ${quantidadeDeParedes} parede(s)` }
    : { tom: "erro", texto: `${cardsComProblema} altura(s) ainda não batem — ajuste a pilha ou destrave os limites` };

  const confirmar = () => {
    setEnviando(true);
    const escolhas: Record<string, EscolhaDoCard> = {};
    for (const card of estado.cards) {
      const e = porCard[card.Id];
      escolhas[card.Id] = { fiadas: e.fiadas, modos: e.modos, destravar: e.destravar, ignorar: e.ignorar, ignorarLaje: e.ignorarLaje, ignorarPatamar: e.ignorarPatamar };
    }
    enviarParaORevit({ tipo: "confirmar", escolhas });
  };

  return (
    <JanelaDeConfiguracao
      titulo="Completar fiadas"
      subtitulo={`JFS Forge · Alvenaria estrutural${estado.nomeDoProjeto ? ` · ${estado.nomeDoProjeto}` : ""}`}
      selo={<Selo tom="neutro" dica="Altura da fiada normal (Configurações › Fiada)">Fiada de {formatar(estado.cards[0]?.AlturaDaFiadaCm ?? 0)} cm</Selo>}
      estado={estadoDoRodape}
      ocupado={enviando ? "Completando fiadas no Revit…" : undefined}
      acoes={
        <>
          <label className={`${styles.bloco11Rodape} ${considerarBloco11 ? styles.bloco11Ligado : ""}`}>
            <Interruptor ligado={considerarBloco11} aoMudar={mudarBloco11} rotuloAcessivel="Usar o bloco de 11 da indústria neste projeto" />
            <span>Usar bloco de 11</span>
            <span className={styles.bloco11Dica}>{considerarBloco11 ? "desligue se o projeto não usa" : "sobra de 11 vira bloco cortado"}</span>
          </label>
          <label className={`${styles.bloco11Rodape} ${autocompletar ? styles.autocompletarLigado : ""}`}>
            <Interruptor ligado={autocompletar} aoMudar={mudarAutocompletar} desabilitado={autocompletarEmDesenvolvimento} rotuloAcessivel="Autocompletar as paredes que batem todas as fiadas" />
            <span>Autocompletar</span>
            <span className={styles.bloco11Dica}>{autocompletarEmDesenvolvimento ? "em desenvolvimento" : autocompletar ? "só paredes que batem todas as fiadas" : "sem autocompletar"}</span>
          </label>
          <SeparadorDeAcoes />
          <Botao variante="texto" onClick={() => enviarParaORevit({ tipo: "cancelar" })}>Cancelar</Botao>
          <Botao variante="primario" disabled={enviando || !tudoPronto} onClick={confirmar}>
            {enviando ? "Completando…" : "Completar fiadas"}
          </Botao>
        </>
      }
      sobreposicao={notificacao && <Notificacao notificacao={notificacao} aoFechar={fecharNotificacao} />}
    >
      {estado.avisos.length > 0 && (
        <Aviso tom="atencao" titulo="Avisos da leitura">
          <ul className={styles.lista}>{estado.avisos.map((aviso) => <li key={aviso}>{aviso}</li>)}</ul>
        </Aviso>
      )}
      {estado.cards.length === 0 && (
        <Aviso tom="atencao" titulo="Nada para completar">Nenhuma parede selecionada tem a 1ª e a 2ª fiada no modelo.</Aviso>
      )}
      {estado.cards.map((card) =>
        porCard[card.Id] ? (
          <CardDeParedes key={card.Id} card={card} estado={porCard[card.Id]} considerarBloco11={considerarBloco11} aoMudar={(novo) => mudarCard(card.Id, novo)} />
        ) : null,
      )}
    </JanelaDeConfiguracao>
  );
}

function CardDeParedes(props: { card: CardDeAltura; estado: EstadoDoCard; considerarBloco11: boolean; aoMudar: (novo: EstadoDoCard) => void }) {
  const { card, estado } = props;
  const nomes = card.Paredes.map((parede) => parede.Nome).join(", ");
  const interferencias = interferenciasDoCard(card, estado);
  const rec = reconciliar(estado.fiadas, card, interferencias, estado.modos);
  const bases = basesDasFiadas(estado.fiadas, card, interferencias, estado.modos);
  const textoDoResultado = rec.estado === "bate" ? "✓ bate" : rec.estado === "falta" ? `✗ falta ${formatar(Math.abs(rec.diffCm))} cm` : `✗ passa ${formatar(rec.diffCm)} cm`;
  const sobreElemento = (tipo: "Laje" | "Patamar") => (tipo === "Laje" ? "a laje" : "o patamar");

  const mudarFiada = (indice: number, mudanca: Partial<FiadaPlanejada>) =>
    props.aoMudar({ ...estado, fiadas: estado.fiadas.map((fiada, i) => (i === indice ? { ...fiada, ...mudanca } : fiada)) });
  const removerFiada = (indice: number) => props.aoMudar({ ...estado, fiadas: estado.fiadas.filter((_, i) => i !== indice) });
  const adicionarFiada = () => props.aoMudar({ ...estado, fiadas: [...estado.fiadas, { tipo: "normal", alturaBlocoCm: card.MenorBlocoCm }] });

  /** Interferência (não ignorada) que cai nesta fiada, para o selo. */
  const interferenciaDaFiada = (indice: number) => {
    const base = bases[indice];
    const topo = base + alturaDaFiada(estado.fiadas[indice], card);
    return interferencias.find((i) => i.BaseCm >= base && i.BaseCm < topo) ?? null;
  };

  return (
    <Grupo>
      <div className={styles.corpoDoCard}>
      <header className={styles.cabecalhoDoCard}>
        <div>
          <span className={styles.rotuloAltura}>Altura da parede</span>
          <h3 className={styles.altura}>{formatar(card.AlturaCm)} cm</h3>
        </div>
        <div className={styles.metaDoCard}>
          <span className={styles.chip}>{card.Paredes.length} parede(s)</span>
          <span className={styles.nomesDasParedes}>{nomes}</span>
          {card.Gravada && (
            <span className={styles.chip} title="A pilha e o cortar/nascer vieram da última vez que esta variação (altura + lajes) foi completada">configuração gravada</span>
          )}
          {card.TemAberturas && (
            <span className={styles.chipAtencao} title="Rode o compatibilizador depois de completar">tem portas ou janelas</span>
          )}
        </div>
      </header>

      <div className={`${styles.reconciliacao} ${styles[rec.estado]}`}>
        <span>Parede <b>{formatar(card.AlturaCm)} cm</b></span>
        <span style={{ color: "var(--texto-fraco)" }}>·</span>
        <span>Pilha <b>{formatar(rec.totalCm)} cm</b></span>
        <span className={styles.resultado}>{textoDoResultado}</span>
      </div>

      <div className={styles.linhaEscape}>
        <Interruptor ligado={estado.destravar} aoMudar={(v) => props.aoMudar({ ...estado, destravar: v })} rotuloAcessivel="Destravar os limites da parede" />
        <span>Destravar os limites da parede</span>
        {estado.destravar && <span className={styles.ressalva}>não recomendado — pode causar erros de agrupamento</span>}
      </div>

      <TituloDeBloco>Pilha de fiadas (base no rodapé)</TituloDeBloco>
      <div className={styles.acoesDaPilha}>
        <Botao variante="texto" onClick={adicionarFiada}>+ fiada no topo</Botao>
        {card.Gravada && (
          <Botao variante="texto" onClick={() => { const sugestao = estadoInicial(card, true); props.aoMudar({ ...estado, fiadas: sugestao.fiadas, modos: sugestao.modos }); }}>
            Voltar à sugestão
          </Botao>
        )}
      </div>
      <div className={styles.pilha}>
        {estado.fiadas.map((_, i) => estado.fiadas.length - 1 - i).map((indice) => {
          const fiada = estado.fiadas[indice];
          const numero = indice + 1;
          const travada = numero <= 2;
          const interf = interferenciaDaFiada(indice);
          return (
            <div key={indice} className={`${styles.fiada} ${travada ? styles.fiadaTravada : ""}`}>
              <span className={styles.numero}>{numero}ª · {formatar(bases[indice])} cm</span>
              {travada ? (
                <span className={styles.noModelo}>no modelo ({numero === 1 ? "1ª" : "2ª"})</span>
              ) : (
                <>
                  <span className={styles.tipoFiada}>
                    <Selecao<TipoDeFiada>
                      opcoes={opcoesDeTipo(props.considerarBloco11)}
                      valor={fiada.tipo}
                      aoMudar={(tipo) => mudarFiada(indice, { tipo })}
                      rotuloAcessivel={`Tipo da ${numero}ª fiada`}
                    />
                  </span>
                  {fiada.tipo === "custom" ? (
                    <EntradaNumerica
                      valor={fiada.alturaBlocoCm}
                      aoMudar={(alturaBlocoCm) => mudarFiada(indice, { alturaBlocoCm })}
                      unidade="cm"
                      compacta
                      invalida={customInvalida(fiada, card)}
                      rotuloAcessivel={`Altura do bloco da ${numero}ª fiada`}
                      dica={`Entre ${formatar(card.MenorBlocoCm)} e 19 cm`}
                    />
                  ) : (
                    <span className={styles.rotuloBloco}>{fiada.tipo === "bloco11" ? "bloco de 11" : `${formatar(card.AlturaDaFiadaCm - card.JuntaCm)} cm`}</span>
                  )}
                </>
              )}
              {interf && (
                <span className={styles.selo}>{estado.modos[interf.Id] === "cortar" ? "bloco cortado" : `nasce sobre ${sobreElemento(interf.Tipo)}`}</span>
              )}
              {!travada && <Botao variante="texto" onClick={() => removerFiada(indice)}>remover</Botao>}
            </div>
          );
        })}
      </div>

      {card.Interferencias.length > 0 && (
        <>
          <div className={styles.cabecalhoInterf}>
            <TituloDeBloco>Interferências detectadas</TituloDeBloco>
            <div className={styles.linhaEscape}>
              <span>Não considerar nenhuma</span>
              <Interruptor ligado={estado.ignorar} aoMudar={(v) => props.aoMudar({ ...estado, ignorar: v })} rotuloAcessivel="Não considerar nenhuma interferência desta parede" />
            </div>
          </div>
          {!estado.ignorar && (
            <div className={styles.togglesPorTipo}>
              {card.Interferencias.some((i) => i.Tipo === "Laje") && (
                <div className={styles.linhaEscape}>
                  <Interruptor ligado={estado.ignorarLaje} aoMudar={(v) => props.aoMudar({ ...estado, ignorarLaje: v })} rotuloAcessivel="Não considerar as lajes desta parede" />
                  <span>Não considerar lajes</span>
                </div>
              )}
              {card.Interferencias.some((i) => i.Tipo === "Patamar") && (
                <div className={styles.linhaEscape}>
                  <Interruptor ligado={estado.ignorarPatamar} aoMudar={(v) => props.aoMudar({ ...estado, ignorarPatamar: v })} rotuloAcessivel="Não considerar os patamares desta parede" desabilitado />
                  <span>Não considerar patamares</span>
                  <span className={styles.ressalva}>em desenvolvimento — travado por enquanto</span>
                </div>
              )}
            </div>
          )}
          {card.Interferencias.map((i) => {
            const ignorada = interferenciaIgnorada(i.Tipo, estado);
            return (
              <div key={i.Id} className={`${styles.interferencia} ${ignorada ? styles.interfIgnorada : ""}`}>
                <div className={styles.interfInfo}>
                  <div className={styles.interfTitulo}>{i.Tipo} H{formatar(i.EspessuraCm)} · {formatar(i.BaseCm)}→{formatar(i.TopoCm)} cm</div>
                  <div className={styles.trecho}>trecho {i.TrechoParcial ? `parcial (${formatar(i.TrechoCobreCm)} cm de ${formatar(i.TrechoTotalCm)} cm)` : "total"}</div>
                </div>
                {!ignorada && (
                  <Segmentado<ModoInterferencia>
                    opcoes={[{ valor: "cortar", rotulo: "Cortar bloco" }, { valor: "nascer", rotulo: `Nascer sobre ${sobreElemento(i.Tipo)}` }]}
                    valor={estado.modos[i.Id]}
                    aoMudar={(modo) => props.aoMudar({ ...estado, modos: { ...estado.modos, [i.Id]: modo } })}
                    rotuloAcessivel={`Tratamento da ${i.Tipo.toLowerCase()} em ${formatar(i.BaseCm)} cm`}
                  />
                )}
              </div>
            );
          })}
          {estado.ignorar && (
            <p className={styles.notaIgnorar}>Interferências ignoradas nesta parede — completa sem descontar lajes/patamares.</p>
          )}
        </>
      )}
      </div>
    </Grupo>
  );
}
