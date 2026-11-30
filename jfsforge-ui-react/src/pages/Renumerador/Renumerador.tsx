import { useCallback, useEffect, useId, useState } from "react";
import {
  Botao, Campo, EntradaDeTexto, EntradaNumerica, Grupo, JanelaDeConfiguracao, Notificacao, Selo,
  type DadosDaNotificacao, type EstadoDoRodape,
} from "../../ui";
import styles from "./Renumerador.module.css";

/** Revit → janela. */
type MensagemDoRevit =
  | { tipo: "selecaoConcluida"; quantidade: number }
  | { tipo: "selecaoCancelada" }
  | { tipo: "concluido"; totalRenumerado: number }
  | { tipo: "erro"; mensagem: string };

/** Janela → Revit. */
type MensagemParaORevit = { tipo: "selecionar" } | { tipo: "processar"; prefixo: string; valorInicial: string };

const enviarParaORevit = (mensagem: MensagemParaORevit) => window.chrome?.webview?.postMessage(mensagem);

/** Renumerador de elevações: escolher as elevações no Revit, definir prefixo e número inicial, renumerar. */
export function Renumerador() {
  const [prefixo, setPrefixo] = useState("PAR");
  const [valorInicial, setValorInicial] = useState(1);
  const [quantidadeSelecionada, setQuantidadeSelecionada] = useState(0);
  const [selecionando, setSelecionando] = useState(false);
  const [renumerando, setRenumerando] = useState(false);
  const [notificacao, setNotificacao] = useState<DadosDaNotificacao | null>(null);
  const idDoPrefixo = useId();
  const idDoValor = useId();

  useEffect(() => {
    const aoReceber = (evento: MessageEvent) => {
      const mensagem = evento.data as MensagemDoRevit;
      if (mensagem.tipo === "selecaoConcluida") {
        setSelecionando(false);
        setQuantidadeSelecionada(mensagem.quantidade);
      } else if (mensagem.tipo === "selecaoCancelada") {
        setSelecionando(false);
      } else if (mensagem.tipo === "concluido") {
        setRenumerando(false);
        setQuantidadeSelecionada(0);
        setNotificacao({ tom: "sucesso", titulo: `${mensagem.totalRenumerado} elevação(ões) renumerada(s)` });
      } else if (mensagem.tipo === "erro") {
        setRenumerando(false);
        setSelecionando(false);
        setNotificacao({ tom: "erro", titulo: "Não foi possível renumerar", detalhes: [mensagem.mensagem] });
      }
    };

    window.chrome?.webview?.addEventListener("message", aoReceber);
    return () => window.chrome?.webview?.removeEventListener("message", aoReceber);
  }, []);

  const fecharNotificacao = useCallback(() => setNotificacao(null), []);

  const prefixoValido = prefixo.trim() !== "";
  const valorValido = Number.isInteger(valorInicial) && valorInicial >= 0;
  const podeRenumerar = quantidadeSelecionada > 0 && prefixoValido && valorValido && !renumerando;

  const estado: EstadoDoRodape =
    quantidadeSelecionada === 0 ? { tom: "naoSalvo", texto: "Selecione as elevações no Revit" }
    : !prefixoValido || !valorValido ? { tom: "erro", texto: "Confira o prefixo e o número inicial" }
    : { tom: "salvo", texto: `${quantidadeSelecionada} elevação(ões) prontas para renumerar` };

  const exemplo = prefixoValido && valorValido
    ? [0, 1, 2].map((passo) => `${prefixo.trim()}${valorInicial + passo}`).join(", ") + "…"
    : "—";

  return (
    <JanelaDeConfiguracao
      titulo="Renumerador de elevações"
      subtitulo="JFS Forge · Alvenaria estrutural"
      selo={<Selo tom={quantidadeSelecionada > 0 ? "destaque" : "neutro"}>{quantidadeSelecionada} selecionada(s)</Selo>}
      estado={estado}
      acoes={
        <Botao variante="primario" disabled={!podeRenumerar}
          onClick={() => { setRenumerando(true); enviarParaORevit({ tipo: "processar", prefixo: prefixo.trim(), valorInicial: String(valorInicial) }); }}>
          {renumerando ? "Renumerando…" : "Renumerar"}
        </Botao>
      }
      sobreposicao={notificacao && <Notificacao notificacao={notificacao} aoFechar={fecharNotificacao} />}
    >
      <Grupo titulo="1. Elevações">
        <Campo rotulo="Seleção" ajuda="As elevações são escolhidas no Revit; a janela fica aberta enquanto isso.">
          <Botao variante="secundario" disabled={selecionando}
            onClick={() => { setNotificacao(null); setSelecionando(true); enviarParaORevit({ tipo: "selecionar" }); }}>
            {selecionando ? "Selecionando no Revit…" : quantidadeSelecionada > 0 ? "Selecionar de novo" : "Selecionar elevações"}
          </Botao>
        </Campo>
      </Grupo>

      <Grupo titulo="2. Numeração">
        <Campo rotulo="Prefixo" idDoControle={idDoPrefixo} erro={prefixoValido ? undefined : "Informe um prefixo."}>
          <EntradaDeTexto id={idDoPrefixo} valor={prefixo} aoMudar={setPrefixo} invalida={!prefixoValido} />
        </Campo>
        <Campo rotulo="Número inicial" idDoControle={idDoValor} erro={valorValido ? undefined : "Inteiro de 0 para cima."}
          dica={<>Ficam assim: <span className={styles.exemplo}>{exemplo}</span></>}>
          <EntradaNumerica id={idDoValor} valor={valorInicial} aoMudar={setValorInicial} inteiro invalida={!valorValido} />
        </Campo>
      </Grupo>
    </JanelaDeConfiguracao>
  );
}
