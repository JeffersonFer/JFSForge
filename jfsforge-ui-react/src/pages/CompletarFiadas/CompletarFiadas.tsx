import { useCallback, useEffect, useId, useState } from "react";
import {
  Aviso, Botao, CabecalhoDeSecao, Campo, Grupo, JanelaCarregando, JanelaDeConfiguracao, Notificacao, Selecao, Selo,
  type DadosDaNotificacao, type EstadoDoRodape,
} from "../../ui";
import { enviarParaORevit, type CardDeAltura, type MensagemDoRevit } from "./tipos";
import styles from "./CompletarFiadas.module.css";

type Estado = { nomeDoProjeto: string; alturaDaFiadaCm: number; cards: CardDeAltura[]; avisos: string[] };

const formatar = (numero: number) => numero.toLocaleString("pt-BR", { maximumFractionDigits: 1 });

/** Janela do comando Completar fiadas (D19): um card por altura de parede; o usuário escolhe onde entra a fiada especial. */
export function CompletarFiadas() {
  const [estado, setEstado] = useState<Estado | null>(null);
  const [escolhas, setEscolhas] = useState<Record<string, number | null>>({});
  const [notificacao, setNotificacao] = useState<DadosDaNotificacao | null>(null);
  const [enviando, setEnviando] = useState(false);

  useEffect(() => {
    const aoReceber = (evento: MessageEvent) => {
      const mensagem = evento.data as MensagemDoRevit;
      if (mensagem.tipo === "carregar") {
        setEstado({ nomeDoProjeto: mensagem.nomeDoProjeto, alturaDaFiadaCm: mensagem.alturaDaFiadaCm, cards: mensagem.cards, avisos: mensagem.avisos });
        setEscolhas(Object.fromEntries(mensagem.cards.map((card) => [card.Id, card.PosicaoSugerida])));
      } else if (mensagem.tipo === "erro") {
        setEnviando(false);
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

  if (!estado) return <JanelaCarregando texto="Lendo as paredes do Revit…" />;

  const quantidadeDeParedes = estado.cards.reduce((soma, card) => soma + card.Paredes.length, 0);
  const cardsComErro = estado.cards.filter((card) => card.Problema != null).length;
  const estadoDoRodape: EstadoDoRodape = cardsComErro > 0
    ? { tom: "erro", texto: `${cardsComErro} altura(s) com o topo sem bloco — veja os cards em vermelho` }
    : { tom: "salvo", texto: `Pronto para completar ${quantidadeDeParedes} parede(s)` };

  return (
    <JanelaDeConfiguracao
      titulo="Completar fiadas"
      subtitulo={`JFS Forge · Alvenaria estrutural${estado.nomeDoProjeto ? ` · ${estado.nomeDoProjeto}` : ""}`}
      selo={<Selo tom="neutro" dica="Altura da fiada normal (Configurações › Fiada)">Fiada de {formatar(estado.alturaDaFiadaCm)} cm</Selo>}
      estado={estadoDoRodape}
      acoes={
        <>
          <Botao variante="texto" onClick={() => enviarParaORevit({ tipo: "cancelar" })}>Cancelar</Botao>
          <Botao variante="primario" disabled={enviando || estado.cards.length === 0}
            onClick={() => { setEnviando(true); enviarParaORevit({ tipo: "confirmar", escolhas }); }}>
            {enviando ? "Completando…" : "Completar fiadas"}
          </Botao>
        </>
      }
      sobreposicao={notificacao && <Notificacao notificacao={notificacao} aoFechar={fecharNotificacao} />}
    >
      <CabecalhoDeSecao
        titulo="Fiadas por altura de parede"
        descricao="As fiadas acima da 2ª são apagadas e refeitas, sempre alternando a 1ª e a 2ª. A sobra no topo vira uma fiada especial, na posição que você escolher."
      />
      {estado.avisos.length > 0 && (
        <Aviso tom="atencao" titulo="Avisos da leitura">
          <ul className={styles.lista}>{estado.avisos.map((aviso) => <li key={aviso}>{aviso}</li>)}</ul>
        </Aviso>
      )}
      {estado.cards.length === 0 && (
        <Aviso tom="atencao" titulo="Nada para completar">Nenhuma parede selecionada tem a 1ª e a 2ª fiada no modelo.</Aviso>
      )}
      {estado.cards.map((card) => (
        <CardDeParedes
          key={card.Id}
          card={card}
          posicao={escolhas[card.Id] ?? null}
          aoEscolher={(posicao) => setEscolhas((anteriores) => ({ ...anteriores, [card.Id]: posicao }))}
        />
      ))}
    </JanelaDeConfiguracao>
  );
}

function CardDeParedes(props: { card: CardDeAltura; posicao: number | null; aoEscolher: (posicao: number) => void }) {
  const { card } = props;
  const idDaSelecao = useId();
  const total = card.FiadasInteiras + (card.Especial ? 1 : 0);
  const nomes = card.Paredes.map((parede) => parede.Nome).join(", ");

  return (
    <Grupo
      titulo={`Paredes de ${formatar(card.AlturaCm)} cm`}
      descricao={`${card.Paredes.length} parede(s): ${nomes}${card.TemAberturas ? " · tem portas ou janelas: rode o compatibilizador depois de completar" : ""}`}
    >
      <Campo rotulo="Fiadas" ajuda="Contando a 1ª e a 2ª, que já estão no modelo.">
        <span className={styles.valor}>
          {card.FiadasInteiras} inteira(s){card.Especial ? " + 1 especial" : ""} = {total}
        </span>
      </Campo>

      <Campo rotulo="Sobra no topo" erro={card.Problema ?? undefined}
        dica={card.Especial ? undefined : card.SobraCm < 0.5 ? "A parede fecha com fiadas inteiras." : undefined}>
        <span className={styles.valor}>{formatar(card.SobraCm)} cm</span>
      </Campo>

      {card.Especial && card.Posicoes.length > 0 && (
        <Campo
          rotulo="Fiada especial"
          idDoControle={idDaSelecao}
          ajuda={card.Especial.EhBlocoDe11
            ? "Bloco de 11: os blocos dessa fiada recebem BLOCO11 = sim."
            : `Bloco de ${formatar(card.Especial.AlturaDoBlocoCm)} cm: SP_H_BLOCO, SP_H_CANALETA e SP_H_CANALETA2 recebem essa altura.`}
          dica={`Bloco de ${formatar(card.Especial.AlturaDoBlocoCm)} cm + 1 cm de junta`}
        >
          <Selecao
            id={idDaSelecao}
            opcoes={card.Posicoes.map((posicao) => ({ valor: posicao, rotulo: `${posicao}ª fiada${posicao === card.PosicaoSugerida ? " (topo)" : ""}` }))}
            valor={props.posicao ?? card.PosicaoSugerida ?? card.Posicoes[0]}
            aoMudar={props.aoEscolher}
          />
        </Campo>
      )}
    </Grupo>
  );
}
