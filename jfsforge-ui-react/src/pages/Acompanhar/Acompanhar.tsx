import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import {
  Abas, Botao, Celula, DialogoDeConfirmacao, EntradaNumerica, Grupo, Interruptor, JanelaCarregando, JanelaDeConfiguracao, Notificacao, Selo, Tabela,
  TituloDeColuna, TituloDeLinha, type Aba, type DadosDaNotificacao, type EstadoDoRodape,
} from "../../ui";
import styles from "./Acompanhar.module.css";
import { SecaoDesenvolvedor } from "./SecaoDesenvolvedor";
import { SecaoTaxas } from "./SecaoTaxas";
import type { LeituraDeParede, LinhaData, MensagemDoRevit, MensagemParaORevit, OpcoesDeAberturas, Peca, Registro } from "./tipos";

/* ---------------------------------------------------------------------------
 * Janela "Acompanhar" (modeless). Os dados vêm do Revit: os interruptores de
 * blocos em uso (gravados na configuração do projeto) e o histórico de
 * quantitativo (gravado no projeto via Extensible Storage): blocos por peça e,
 * por pavimento, área de parede, aço e graute (seção "Taxas de alvenaria").
 * ------------------------------------------------------------------------- */

type Secao = "blocos" | "taxas" | "desenvolvedor";
const grupos = [{
  titulo: "Acompanhar",
  itens: [
    { id: "blocos" as Secao, titulo: "Blocos" },
    { id: "taxas" as Secao, titulo: "Taxas de alvenaria" },
  ],
}, {
  titulo: "Desenvolvedor",
  itens: [
    { id: "desenvolvedor" as Secao, titulo: "Ferramentas de debug" },
  ],
}];

const enviarParaORevit = (mensagem: MensagemParaORevit) => window.chrome?.webview?.postMessage(mensagem);

/** Tendência de uma peça entre dois instantâneos, já com a cor certa (simétrica). */
function tendencia(ehModulo: boolean, atual: number, anterior: number | undefined) {
  if (anterior === undefined) return null;
  const delta = atual - anterior;
  if (delta === 0) return { seta: "—", classe: styles.neutro };
  const subiu = delta > 0;
  // Módulo subir é bom (economia); peça especial subir é ruim. Simétrico.
  const bom = ehModulo ? subiu : !subiu;
  return { seta: subiu ? "↑" : "↓", classe: bom ? styles.bom : styles.ruim };
}

export function Acompanhar() {
  const [linhas, setLinhas] = useState<LinhaData[]>([]);
  const [historico, setHistorico] = useState<Registro[]>([]);
  const [aberturas, setAberturas] = useState<OpcoesDeAberturas | null>(null);
  const [linhaAtual, setLinhaAtual] = useState<string>("");
  const [secao, setSecao] = useState<Secao>("blocos");
  const [carregando, setCarregando] = useState(true);
  const [atualizando, setAtualizando] = useState(false);
  const [confirmandoLimpar, setConfirmandoLimpar] = useState(false);
  const [notificacao, setNotificacao] = useState<DadosDaNotificacao | null>(null);
  const [leituras, setLeituras] = useState<LeituraDeParede[]>([]);
  const [lendo, setLendo] = useState(false);

  useEffect(() => {
    const aoReceber = (evento: MessageEvent) => {
      const mensagem = evento.data as MensagemDoRevit;
      if (mensagem.tipo === "estado") {
        setCarregando(false);
        setAtualizando(false);
        setLinhas(mensagem.linhas);
        setHistorico(mensagem.historico);
        setAberturas(mensagem.aberturas ?? null);
        setLinhaAtual((atual) => atual || mensagem.linhas[0]?.id || "");
      } else if (mensagem.tipo === "leitura") {
        setLendo(false);
        setLeituras((antes) => [{ arquivo: mensagem.arquivo, resumo: mensagem.resumo }, ...antes]);
      } else if (mensagem.tipo === "leituraCancelada") {
        setLendo(false);
      } else if (mensagem.tipo === "erro") {
        setCarregando(false);
        setAtualizando(false);
        setLendo(false);
        setNotificacao({ tom: "erro", titulo: "Não foi possível acompanhar", detalhes: [mensagem.mensagem] });
      }
    };

    window.chrome?.webview?.addEventListener("message", aoReceber);
    enviarParaORevit({ tipo: "carregar" });

    // Fora do Revit (npm run dev): exemplo para ver e ajustar o visual.
    if (import.meta.env.DEV && !window.chrome?.webview) {
      import("./exemploDeDesenvolvimento.json").then((exemplo) =>
        aoReceber(new MessageEvent("message", { data: exemplo.default as unknown as MensagemDoRevit })));
    }

    return () => window.chrome?.webview?.removeEventListener("message", aoReceber);
  }, []);

  const fecharNotificacao = useCallback(() => setNotificacao(null), []);

  const linha = linhas.find((item) => item.id === linhaAtual) ?? linhas[0];
  const pecas = linha?.pecas ?? [];
  const especiais = pecas.filter((peca) => !peca.modulo);
  const abas: Aba<string>[] = linhas.map((item) => ({ valor: item.id, rotulo: item.rotulo }));

  // Mais recente em cima; a seta compara com o instantâneo anterior.
  const linhasDaTabela = useMemo(
    () => historico.map((atual, indice) => ({ atual, anterior: historico[indice - 1] })).reverse(),
    [historico],
  );

  const contagem = (registro: Registro, comprimento: number): number | undefined =>
    registro.contagens[linhaAtual]?.[String(comprimento)];

  const alternar = (peca: Peca, campo: "entreNos" | "pontasSoltas", ligado: boolean) => {
    // Otimista: atualiza já; o Revit confirma reenviando o estado.
    setLinhas((antes) =>
      antes.map((item) =>
        item.id !== linhaAtual ? item
          : { ...item, pecas: item.pecas.map((p) => (p.comprimento === peca.comprimento ? { ...p, [campo]: ligado } : p)) }));
    enviarParaORevit({ tipo: "alternarUso", linha: linhaAtual, comprimento: peca.comprimento, campo, ligado });
  };

  const configurarAberturas = (campo: keyof OpcoesDeAberturas, ligado: boolean) => {
    // Otimista: atualiza já; o Revit grava na configuração do projeto e reenvia o estado.
    setAberturas((antes) => (antes ? { ...antes, [campo]: ligado } : antes));
    enviarParaORevit({ tipo: "configAberturas", campo, ligado });
  };

  // Limite da peça de T: grava quando o valor é válido, depois de uma pausa na digitação (não a cada tecla).
  const esperaDoT = useRef<number | undefined>(undefined);
  const mudarDeslocamentoDoT = (valor: number) => {
    if (!linha) return;
    const linhaDoValor = linha.id;
    setLinhas((antes) => antes.map((item) => (item.id !== linhaDoValor ? item : { ...item, deslocamentoMaximoDoTCm: valor })));
    window.clearTimeout(esperaDoT.current);
    if (Number.isNaN(valor) || valor < 0 || valor > 20) return;
    esperaDoT.current = window.setTimeout(
      () => enviarParaORevit({ tipo: "configDeslocamentoDoT", linha: linhaDoValor, valor }), 500);
  };

  const lerParede = () => {
    setLendo(true);
    enviarParaORevit({ tipo: "lerParede" });
  };

  const lerParedes = () => {
    setLendo(true);
    enviarParaORevit({ tipo: "lerParedes" });
  };

  const atualizar = () => {
    setAtualizando(true);
    enviarParaORevit({ tipo: "atualizar" });
  };

  const limparHistorico = () => {
    setConfirmandoLimpar(false);
    setHistorico([]); // otimista; o Revit confirma reenviando o estado
    enviarParaORevit({ tipo: "limpar" });
  };

  const estado: EstadoDoRodape =
    carregando ? { tom: "naoSalvo", texto: "Carregando…" }
    : historico.length === 0 ? { tom: "naoSalvo", texto: "Clique em Atualizar para registrar o primeiro quantitativo" }
    : { tom: "salvo", texto: `${historico.length} registro(s) · último em ${historico[historico.length - 1].momento}` };

  if (carregando) return <JanelaCarregando texto="Conectando ao Revit…" />;

  return (
    <JanelaDeConfiguracao
      titulo="Acompanhar"
      subtitulo="JFS Forge · Alvenaria estrutural"
      selo={<Selo tom="neutro">modelo inteiro</Selo>}
      grupos={grupos}
      itemAtual={secao}
      aoEscolher={setSecao}
      estado={estado}
      ocupado={atualizando ? "Atualizando quantitativo…" : undefined}
      acoes={
        <>
          {historico.length > 0 && (
            <Botao variante="texto" disabled={carregando || atualizando} onClick={() => setConfirmandoLimpar(true)}>
              Limpar histórico
            </Botao>
          )}
          <Botao variante="primario" disabled={carregando || atualizando} onClick={atualizar}>
            {atualizando ? "Atualizando…" : "Atualizar"}
          </Botao>
        </>
      }
      sobreposicao={
        notificacao ? <Notificacao notificacao={notificacao} aoFechar={fecharNotificacao} />
        : confirmandoLimpar ? (
          <DialogoDeConfirmacao
            titulo="Limpar histórico?"
            texto="Todos os registros de quantitativo deste projeto serão apagados. Os blocos em uso não mudam."
            rotuloDeConfirmar="Limpar"
            aoConfirmar={limparHistorico}
            aoCancelar={() => setConfirmandoLimpar(false)}
          />
        ) : null
      }
    >
      {secao === "desenvolvedor" ? (
        <SecaoDesenvolvedor
          leituras={leituras}
          lendo={lendo}
          aoLerParede={lerParede}
          aoLerParedes={lerParedes}
          aoAbrir={(arquivo) => enviarParaORevit({ tipo: "abrirLeitura", arquivo })}
        />
      ) : secao === "taxas" ? <SecaoTaxas historico={historico} carregando={carregando} /> : <>
      {aberturas && (
        <Grupo
          titulo="Portas e janelas"
          descricao="As mesmas opções das configurações das fiadas. Valem para os próximos lançamentos e edições."
        >
          <Tabela>
            <tbody>
              <tr>
                <TituloDeLinha>Considerar portas e janelas na modulação</TituloDeLinha>
                <Celula centro>
                  <Interruptor
                    ligado={aberturas.considerarNaModulacao}
                    aoMudar={(ligado) => configurarAberturas("considerarNaModulacao", ligado)}
                    rotuloAcessivel="Considerar portas e janelas na modulação"
                  />
                </Celula>
              </tr>
              <tr>
                <TituloDeLinha>Compensadores para baixo das janelas</TituloDeLinha>
                <Celula centro>
                  <Interruptor
                    ligado={aberturas.compensadoresSobJanelas}
                    aoMudar={(ligado) => configurarAberturas("compensadoresSobJanelas", ligado)}
                    rotuloAcessivel="Compensadores para baixo das janelas"
                    desabilitado={!aberturas.considerarNaModulacao}
                  />
                </Celula>
              </tr>
            </tbody>
          </Tabela>
        </Grupo>
      )}

      {linhas.length > 1 && (
        <div className={styles.cabecalhoDaLinha}>
          <Abas abas={abas} atual={linhaAtual} aoEscolher={setLinhaAtual} rotuloAcessivel="Linha de blocos" />
        </div>
      )}

      <Grupo
        titulo="Blocos em uso"
        descricao="Desligue as peças que não devem aparecer. Vale também nas configurações das fiadas."
      >
        {pecas.length === 0 ? (
          <p className={styles.vazio}>{carregando ? "Carregando…" : "Sem linhas de blocos."}</p>
        ) : (
          <Tabela>
            <thead>
              <tr>
                <TituloDeColuna>Peça</TituloDeColuna>
                <TituloDeColuna centro ajuda="Pode aparecer nos trechos entre dois nós.">Entre nós</TituloDeColuna>
                <TituloDeColuna centro ajuda="Pode aparecer nas pontas soltas (parede sem nó na extremidade).">Pontas soltas</TituloDeColuna>
              </tr>
            </thead>
            <tbody>
              <tr>
                <TituloDeLinha>{pecas[0].comprimento}</TituloDeLinha>
                <Celula centro><span className={styles.sempre}>módulo · sempre</span></Celula>
                <Celula centro><span className={styles.sempre}>sempre</span></Celula>
              </tr>
              {especiais.map((peca) => (
                <tr key={peca.comprimento}>
                  <TituloDeLinha>{peca.comprimento}</TituloDeLinha>
                  <Celula centro>
                    <Interruptor
                      ligado={peca.entreNos}
                      aoMudar={(ligado) => alternar(peca, "entreNos", ligado)}
                      rotuloAcessivel={`Peça ${peca.comprimento} entre nós`}
                    />
                  </Celula>
                  <Celula centro>
                    <Interruptor
                      ligado={peca.pontasSoltas}
                      aoMudar={(ligado) => alternar(peca, "pontasSoltas", ligado)}
                      rotuloAcessivel={`Peça ${peca.comprimento} em pontas soltas`}
                    />
                  </Celula>
                </tr>
              ))}
            </tbody>
          </Tabela>
        )}
      </Grupo>

      {linha?.deslocamentoMaximoDoTCm != null && (
        <Grupo
          titulo="Peça de T"
          descricao="Caso raro: se o trecho ao lado de um T ficaria vazio, o 54 sai do centro do T o mínimo para caber uma peça, até este limite. Vale também nas configurações das fiadas (Limites)."
        >
          <Tabela>
            <tbody>
              <tr>
                <TituloDeLinha>Deslocamento máximo do 54</TituloDeLinha>
                <Celula centro>
                  <EntradaNumerica
                    compacta
                    unidade="cm"
                    valor={linha.deslocamentoMaximoDoTCm}
                    aoMudar={mudarDeslocamentoDoT}
                    invalida={Number.isNaN(linha.deslocamentoMaximoDoTCm) || linha.deslocamentoMaximoDoTCm < 0 || linha.deslocamentoMaximoDoTCm > 20}
                    dica="De 0 a 20 cm (0 = sempre centrado)."
                    rotuloAcessivel="Deslocamento máximo da peça de T"
                  />
                </Celula>
              </tr>
            </tbody>
          </Tabela>
        </Grupo>
      )}

      <Grupo
        titulo="Quantitativo"
        selo={
          <span className={styles.legenda}>
            <span className={styles.legendaItem}><span className={styles.bom}>↑</span> módulo cresceu (economia)</span>
            <span className={styles.legendaItem}><span className={styles.ruim}>↑</span> especial cresceu</span>
          </span>
        }
      >
        {historico.length === 0 ? (
          <p className={styles.vazio}>Nenhum registro ainda.</p>
        ) : (
          <Tabela>
            <thead>
              <tr>
                <TituloDeColuna>Momento</TituloDeColuna>
                {pecas.map((peca) => (
                  <TituloDeColuna key={peca.comprimento} centro ajuda={peca.modulo ? "Módulo (inteiro)" : "Peça especial"}>
                    {peca.comprimento}
                  </TituloDeColuna>
                ))}
              </tr>
            </thead>
            <tbody>
              {linhasDaTabela.map(({ atual, anterior }) => (
                <tr key={atual.data}>
                  <TituloDeLinha><span className={styles.momento} title={atual.data}>{atual.momento}</span></TituloDeLinha>
                  {pecas.map((peca) => {
                    const valor = contagem(atual, peca.comprimento) ?? 0;
                    const t = tendencia(peca.modulo, valor, anterior && contagem(anterior, peca.comprimento));
                    return (
                      <Celula key={peca.comprimento} centro>
                        <span className={styles.contagem}>
                          <span className={styles.numero}>{valor}</span>
                          {t && <span className={`${styles.seta} ${t.classe}`}>{t.seta}</span>}
                        </span>
                      </Celula>
                    );
                  })}
                </tr>
              ))}
            </tbody>
          </Tabela>
        )}
      </Grupo>
      </>}
    </JanelaDeConfiguracao>
  );
}
