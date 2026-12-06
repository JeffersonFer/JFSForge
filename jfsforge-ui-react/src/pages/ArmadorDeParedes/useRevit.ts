import { useEffect, useRef } from "react";
import { simularRevit } from "./simuladorDeDesenvolvimento";
import type { MensagemDoRevit, MensagemParaORevit } from "./tipos";

/** Quem recebe as respostas do simulador (fora do Revit). */
let ouvinteDoSimulador: ((mensagem: MensagemDoRevit) => void) | null = null;

/** Manda uma mensagem ao Revit (WebView2). Fora do Revit (npm run dev), o simulador responde no lugar dele. */
export function enviarAoRevit(mensagem: MensagemParaORevit) {
  if (window.chrome?.webview) window.chrome.webview.postMessage(mensagem);
  else if (import.meta.env.DEV) simularRevit(mensagem, (resposta) => ouvinteDoSimulador?.(resposta));
}

/** Chama `receber` a cada mensagem do Revit e avisa "pronto" ao montar. */
export function useRespostasDoRevit(receber: (mensagem: MensagemDoRevit) => void) {
  // O ouvinte é registrado uma vez só; ele chama a versão mais recente de "receber" (com o estado atual).
  const receberRef = useRef(receber);
  useEffect(() => { receberRef.current = receber; });

  useEffect(() => {
    const aoReceber = (evento: MessageEvent) => receberRef.current(evento.data as MensagemDoRevit);
    window.chrome?.webview?.addEventListener("message", aoReceber);
    ouvinteDoSimulador = (mensagem) => receberRef.current(mensagem);
    enviarAoRevit({ tipo: "pronto" });
    return () => {
      window.chrome?.webview?.removeEventListener("message", aoReceber);
      ouvinteDoSimulador = null;
    };
  }, []);
}
