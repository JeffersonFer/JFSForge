import { useCallback, useEffect, useState } from "react";
import {
  Botao, Campo, Grupo, Interruptor, JanelaCarregando, JanelaDeConfiguracao, Notificacao, Selo,
  type DadosDaNotificacao, type EstadoDoRodape,
} from "../../ui";
import styles from "./AplicadorDeTags.module.css";

const TIPOS_DE_TAG = [
  { chave: "tagJanela", rotulo: "Janela" },
  { chave: "tagPorta", rotulo: "Porta" },
  { chave: "tagBarraHorizontal", rotulo: "Aço horizontal" },
  { chave: "tagViga", rotulo: "Viga" },
  { chave: "tagPilar", rotulo: "Pilar" },
] as const;

type ChaveDoTipoDeTag = (typeof TIPOS_DE_TAG)[number]["chave"];

const TIPOS_DE_VISTA = [
  { chave: "elevacoes", rotulo: "Elevações" },
  { chave: "cortes", rotulo: "Cortes" },
  { chave: "plantas", rotulo: "Plantas" },
] as const;

/** Janela → Revit (o Revit lê os campos tagJanela, tagPorta… direto da mensagem). */
type MensagemParaORevit = { tipo: "aplicar-tags"; tipoDeVista: string; apenasVistaAtiva: boolean } & Record<ChaveDoTipoDeTag, boolean>;

/** Revit → janela. */
type MensagemDoRevit = { tipo: "concluido" };

const enviarParaORevit = (mensagem: MensagemParaORevit) => window.chrome?.webview?.postMessage(mensagem);

/** Aplicador de tags: escolher os tipos de tag e aplicar na vista ativa ou em todas as vistas de um tipo. */
export function AplicadorDeTags() {
  const [ativos, setAtivos] = useState<Record<ChaveDoTipoDeTag, boolean>>({
    tagJanela: false,
    tagPorta: false,
    tagBarraHorizontal: false,
    tagViga: false,
    tagPilar: false,
  });
  const [aplicando, setAplicando] = useState<string | null>(null);
  const [notificacao, setNotificacao] = useState<DadosDaNotificacao | null>(null);
  // Janela sem dados iniciais: gate breve só para o abrir ficar igual às outras (some no 1º contato ou após um tempinho).
  const [conectando, setConectando] = useState(true);

  useEffect(() => {
    const aoReceber = (evento: MessageEvent) => {
      setConectando(false);
      if ((evento.data as MensagemDoRevit).tipo === "concluido") {
        setAplicando(null);
        setNotificacao({ tom: "sucesso", titulo: "Tags aplicadas" });
      }
    };

    window.chrome?.webview?.addEventListener("message", aoReceber);
    const fimDoGate = setTimeout(() => setConectando(false), 700);
    return () => {
      window.chrome?.webview?.removeEventListener("message", aoReceber);
      clearTimeout(fimDoGate);
    };
  }, []);

  const fecharNotificacao = useCallback(() => setNotificacao(null), []);

  const quantidadeAtiva = Object.values(ativos).filter(Boolean).length;
  const nenhumaLigada = quantidadeAtiva === 0;
  const definirTodas = (valor: boolean) =>
    setAtivos(Object.fromEntries(TIPOS_DE_TAG.map((tipo) => [tipo.chave, valor])) as Record<ChaveDoTipoDeTag, boolean>);
  const estado: EstadoDoRodape = aplicando
    ? { tom: "naoSalvo", texto: `Aplicando tags em ${aplicando}…` }
    : quantidadeAtiva === 0
      ? { tom: "naoSalvo", texto: "Ligue ao menos um tipo de tag" }
      : { tom: "salvo", texto: `${quantidadeAtiva} tipo(s) de tag escolhido(s)` };

  const aplicar = (tipoDeVista: string, rotulo: string, apenasVistaAtiva: boolean) => {
    setNotificacao(null);
    setAplicando(apenasVistaAtiva ? "a vista ativa" : `todas as ${rotulo.toLowerCase()}`);
    enviarParaORevit({ tipo: "aplicar-tags", tipoDeVista, apenasVistaAtiva, ...ativos });
  };

  if (conectando) return <JanelaCarregando texto="Conectando ao Revit…" />;

  return (
    <JanelaDeConfiguracao
      titulo="Aplicador de tags"
      subtitulo="JFS Forge · Alvenaria estrutural"
      selo={<Selo tom={quantidadeAtiva > 0 ? "destaque" : "neutro"}>{quantidadeAtiva} tipo(s) de tag</Selo>}
      estado={estado}
      ocupado={aplicando ? `Aplicando tags em ${aplicando}…` : undefined}
      acoes={
        <Botao variante="texto" onClick={() => definirTodas(nenhumaLigada)}>
          {nenhumaLigada ? "Ligar todas" : "Desligar todas"}
        </Botao>
      }
      sobreposicao={notificacao && <Notificacao notificacao={notificacao} aoFechar={fecharNotificacao} />}
    >
      <div className={styles.colunas}>
        <Grupo titulo="1. Tipos de tag">
          {TIPOS_DE_TAG.map(({ chave, rotulo }) => (
            <Campo key={chave} rotulo={rotulo}>
              <Interruptor ligado={ativos[chave]} rotuloAcessivel={`Tag de ${rotulo}`}
                aoMudar={(ligado) => setAtivos((anteriores) => ({ ...anteriores, [chave]: ligado }))} />
            </Campo>
          ))}
        </Grupo>

        <Grupo titulo="2. Aplicar em">
          {TIPOS_DE_VISTA.map(({ chave, rotulo }) => (
            <Campo key={chave} rotulo={rotulo}>
              <div className={styles.botoes}>
                <Botao variante="secundario" disabled={quantidadeAtiva === 0 || aplicando != null} onClick={() => aplicar(chave, rotulo, true)}>
                  Vista ativa
                </Botao>
                <Botao variante="secundario" disabled={quantidadeAtiva === 0 || aplicando != null} onClick={() => aplicar(chave, rotulo, false)}>
                  Todas
                </Botao>
              </div>
            </Campo>
          ))}
        </Grupo>
      </div>
    </JanelaDeConfiguracao>
  );
}
