// Componentes do design system (src/ui) ligados à configuração por caminho: leem o valor, mostram erro, marca de
// alterado e o botão de voltar à fábrica sozinhos. As seções só dizem o caminho e os textos.
import { useId, useState, type ReactNode } from "react";
import {
  Abas, BotaoIcone, Campo, EntradaDeTexto, EntradaNumerica, EspacoDeBotaoIcone, Interruptor, Segmentado, type OpcaoDoSegmentado,
} from "../../ui";
import { formatar, iguais, obter, type Caminho } from "./caminhos";
import { useJanela } from "./contexto";
import type { DescricaoDaLinha, MetadadosDaJanela } from "./tipos";
import { descricaoDoCampo } from "./validacao";

function useValorLigado<T>(caminho: Caminho) {
  const { configuracao, fabrica, erros, alterar } = useJanela();
  const valor = obter(configuracao, caminho) as T;
  const valorDeFabrica = obter(fabrica, caminho) as T;
  return {
    valor,
    valorDeFabrica,
    alterado: !iguais(valor, valorDeFabrica),
    erro: erros[caminho.join(".")] as string | undefined,
    alterar: (novo: T) => alterar(caminho, novo),
  };
}

function descreverValor(valor: unknown): string {
  if (typeof valor === "number") return formatar(valor);
  if (typeof valor === "boolean") return valor ? "ligado" : "desligado";
  if (valor === null) return "proibida";
  if (typeof valor === "object") return "os valores de fábrica";
  return String(valor);
}

/** Botão ↺ que aparece quando o valor difere do de fábrica (senão, um espaço do mesmo tamanho, para alinhar). */
export function VoltarAFabrica({ caminho }: { caminho: Caminho }) {
  const { alterado, valorDeFabrica, alterar } = useValorLigado<unknown>(caminho);
  if (!alterado) return <EspacoDeBotaoIcone />;
  return (
    <BotaoIcone tom="destaque" rotulo={`Voltar ao valor de fábrica: ${descreverValor(valorDeFabrica)}`} onClick={() => alterar(structuredClone(valorDeFabrica))}>
      ↺
    </BotaoIcone>
  );
}

type PropsDoCampo = { caminho: Caminho; rotulo: string; ajuda?: ReactNode };

/** Campo com qualquer controle dentro, ligado a um caminho (marca de alterado, erro e voltar à fábrica). */
export function CampoLigado(props: PropsDoCampo & { dica?: ReactNode; idDoControle?: string; apagado?: boolean; children: ReactNode }) {
  const { alterado, erro } = useValorLigado<unknown>(props.caminho);
  return (
    <Campo
      rotulo={props.rotulo}
      ajuda={props.ajuda}
      dica={props.dica}
      erro={erro}
      alterado={alterado}
      idDoControle={props.idDoControle}
      apagado={props.apagado}
      acao={<VoltarAFabrica caminho={props.caminho} />}
    >
      {props.children}
    </Campo>
  );
}

/** Entrada numérica ligada a um caminho. Unidade e "inteiro" vêm da faixa do Core quando não informados. */
export function EntradaLigada(props: { caminho: Caminho; compacta?: boolean; unidade?: string; inteiro?: boolean; id?: string; rotuloAcessivel?: string }) {
  const { metadados } = useJanela();
  const { valor, alterado, erro, alterar } = useValorLigado<number>(props.caminho);
  const descricao = descricaoDoCampo(metadados, props.caminho);
  return (
    <EntradaNumerica
      valor={valor}
      aoMudar={alterar}
      unidade={props.unidade ?? (props.compacta ? undefined : descricao?.Unidade)}
      inteiro={props.inteiro ?? descricao?.Inteiro}
      compacta={props.compacta}
      invalida={Boolean(erro)}
      destacada={props.compacta && alterado}
      dica={props.compacta ? erro : undefined}
      id={props.id}
      rotuloAcessivel={props.rotuloAcessivel}
    />
  );
}

/** Campo numérico completo: ajuda, unidade e faixa vêm do Core; a fábrica vem da configuração de fábrica. */
export function CampoNumerico(props: PropsDoCampo & { unidade?: string }) {
  const { metadados } = useJanela();
  const { valorDeFabrica } = useValorLigado<number>(props.caminho);
  const id = useId();
  const descricao = descricaoDoCampo(metadados, props.caminho);
  const unidade = props.unidade ?? descricao?.Unidade ?? "";
  const comUnidade = (numero: number) => `${formatar(numero)}${unidade ? " " + unidade : ""}`;
  const dica = descricao
    ? `De ${formatar(descricao.Minimo)} a ${comUnidade(descricao.Maximo)} · fábrica ${formatar(valorDeFabrica)}`
    : `Fábrica ${comUnidade(valorDeFabrica)}`;

  return (
    <CampoLigado caminho={props.caminho} rotulo={props.rotulo} ajuda={props.ajuda ?? descricao?.Descricao} dica={dica} idDoControle={id}>
      <EntradaLigada caminho={props.caminho} unidade={unidade} id={id} />
    </CampoLigado>
  );
}

export type Opcao<T extends string> = OpcaoDoSegmentado<T> & { detalhe?: string };

/** Escolha entre poucas opções; o detalhe da opção escolhida aparece embaixo. */
export function CampoEscolha<T extends string>(props: PropsDoCampo & { opcoes: Opcao<T>[] }) {
  const { valor, alterar } = useValorLigado<T>(props.caminho);
  const detalhe = props.opcoes.find((opcao) => opcao.valor === valor)?.detalhe;
  return (
    <CampoLigado caminho={props.caminho} rotulo={props.rotulo} ajuda={props.ajuda} dica={detalhe}>
      <Segmentado opcoes={props.opcoes} valor={valor} aoMudar={alterar} rotuloAcessivel={props.rotulo} />
    </CampoLigado>
  );
}

export function CampoDeTexto(props: PropsDoCampo) {
  const { valor, alterar } = useValorLigado<string>(props.caminho);
  const id = useId();
  return (
    <CampoLigado caminho={props.caminho} rotulo={props.rotulo} ajuda={props.ajuda} idDoControle={id}>
      <EntradaDeTexto valor={valor} aoMudar={alterar} id={id} />
    </CampoLigado>
  );
}

export function InterruptorLigado(props: { caminho: Caminho; rotuloAcessivel: string }) {
  const { valor, alterar } = useValorLigado<boolean>(props.caminho);
  return <Interruptor ligado={Boolean(valor)} aoMudar={alterar} rotuloAcessivel={props.rotuloAcessivel} />;
}

/** Descrição de uma linha de blocos (nome, inteiro) pelo Id da configuração (ex.: "14x39"). */
export function descricaoDaLinha(metadados: MetadadosDaJanela, id: string): DescricaoDaLinha | undefined {
  return metadados.LinhasDeBlocos.find((descricao) => descricao.Id === id);
}

/** Abas "Linha 14 × 39 / Linha 19 × 39" e a linha escolhida, para as seções que variam por linha de blocos. */
export function useLinhaDeBlocos(linhas: string[]): [string, ReactNode] {
  const { metadados } = useJanela();
  const [linha, setLinha] = useState(linhas[0]);
  const nome = (id: string) => descricaoDaLinha(metadados, id)?.Nome ?? `Linha ${id}`;
  const abas = (
    <Abas
      abas={linhas.map((valor) => ({ valor, rotulo: nome(valor) }))}
      atual={linha}
      aoEscolher={setLinha}
      rotuloAcessivel="Linha de blocos"
    />
  );
  return [linha, abas];
}
