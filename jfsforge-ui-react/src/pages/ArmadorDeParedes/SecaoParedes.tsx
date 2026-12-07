import type { ReactNode } from "react";
import { Aviso, Botao, CabecalhoDeSecao, Campo, Grupo, Interruptor, Segmentado } from "../../ui";
import { agruparPorAltura, contarPorPosicao, diferencaDaSelecao, gerarCasos } from "./casos";
import { contar, formatar, juntar } from "./textos";
import { CONFIGURACOES_DE_FABRICA, type BaseDoPerimetro, type Caso, type Ocupado, type ParedeLida } from "./tipos";
import styles from "./ArmadorDeParedes.module.css";

type Props = {
  paredes: ParedeLida[];
  casos: Caso[];
  gerouCasos: boolean;
  selecaoMudou: boolean;
  ocupado: Ocupado;
  comentario: string;
  comentarioInvalido: boolean;
  separar: boolean;
  alterarSeparar: (separar: boolean) => void;
  perimetro: BaseDoPerimetro;
  alterarPerimetro: (perimetro: BaseDoPerimetro) => void;
  selecionar: () => void;
  lerDoModelo: () => void;
  gerar: () => void;
  atualizarCasos: () => void;
  mostrar: () => void;
  irParaIdentificacao: () => void;
  /** Aviso de mudanças no modelo desde a última vez (ao reabrir). */
  avisoDoModelo: ReactNode;
};

/** Passo 1 e 2: escolher as paredes e gerar os casos. */
export function SecaoParedes(props: Props) {
  const { paredes } = props;
  const selecionou = paredes.length > 0;
  const selecionando = props.ocupado?.acao === "paredes" && props.ocupado.casoId == null;
  const alturas = agruparPorAltura(paredes);
  const quantosCasos = gerarCasos(paredes, props.separar).length;
  const posicoes = contarPorPosicao(paredes);
  const diferenca = diferencaDaSelecao(props.casos, paredes);
  const mudancas = [
    diferenca.semCaso > 0 ? `${contar(diferenca.semCaso, "parede")} sem caso` : "",
    diferenca.foraDaSelecao > 0 ? `${contar(diferenca.foraDaSelecao, "parede")} saíram da seleção` : "",
  ].filter(Boolean);

  return (
    <>
      <CabecalhoDeSecao
        titulo="Paredes"
        descricao="As paredes do modelo já entram sozinhas. Gere os casos: um card por altura (e por posição), em que você define as cintas e as vergas."
      />

      {props.avisoDoModelo}

      <Grupo titulo="1. Paredes do modelo">
        <Campo
          rotulo={`${selecionou ? "✓" : "1."} Paredes`}
          ajuda={selecionando ? "Lendo o modelo…" : <>{contar(paredes.length, "parede")} com comentário de tipo “{props.comentario}”</>}
          explicacao={<>
            <p>Entram todas as paredes do modelo cujo tipo tem <strong>Comentário de tipo = “{props.comentario}”</strong>. Para usar outro, vá em <button type="button" className={styles.link} onClick={props.irParaIdentificacao}>Configurações › Identificação</button> e clique em “Ler de novo”.</p>
            <p>“Escolher à mão” deixa só as paredes que você selecionar no Revit (termine com Concluir, na barra de opções).</p>
          </>}
          erro={props.comentarioInvalido ? "Informe o comentário de tipo das paredes em Configurações." : undefined}
        >
          {selecionou && <Botao variante="texto" disabled={!!props.ocupado} onClick={props.mostrar}>Mostrar</Botao>}
          <Botao variante="texto" disabled={!!props.ocupado || props.comentarioInvalido} onClick={props.lerDoModelo}>Ler de novo</Botao>
          <Botao variante="secundario" disabled={!!props.ocupado || props.comentarioInvalido} onClick={props.selecionar}>Escolher à mão</Botao>
        </Campo>
        {selecionou && (
          <Campo rotulo="Alturas" explicacao="Paredes com até 0,5 cm de diferença contam como a mesma altura.">
            <span className={styles.chips}>
              {alturas.map((grupo) => (
                <span key={grupo.alturaCm} className={styles.chip}>{formatar(grupo.alturaCm)} cm <span className={styles.chipFraco}>· {grupo.paredes.length}</span></span>
              ))}
            </span>
          </Campo>
        )}
        {selecionou && (
          <Campo
            rotulo="Perímetro"
            explicacao={<>
              <p><strong>Externas</strong>: no contorno externo do pavimento. <strong>Internas</strong>: as demais.</p>
              <p>A conta usa as paredes do pavimento com o mesmo comentário de tipo, não só as escolhidas: de todas as alturas (padrão) ou só da mesma altura, conforme “Perímetro com”. Paredes curvas ou empilhadas ficam “sem posição”, num caso à parte.</p>
            </>}
            dica={posicoes.indefinidas > 0 ? `${contar(posicoes.indefinidas, "parede")} sem posição` : undefined}
          >
            <span className={styles.chips}>
              <span className={styles.chip}>Externas <span className={styles.chipFraco}>· {posicoes.externas}</span></span>
              <span className={styles.chip}>Internas <span className={styles.chipFraco}>· {posicoes.internas}</span></span>
            </span>
          </Campo>
        )}
        {selecionou && (
          <Campo
            rotulo="Perímetro com"
            explicacao={<>
              <p><strong>Todas as paredes</strong>: o contorno do pavimento sai de todas as paredes dele, de qualquer altura. Uma parede mais baixa por dentro do contorno é interna.</p>
              <p><strong>Só a mesma altura</strong>: cada altura tem o seu contorno. Uma parede de 120 cm no meio da planta, por exemplo, pode sair externa.</p>
            </>}
            alterado={props.perimetro !== CONFIGURACOES_DE_FABRICA.perimetro}
          >
            <Segmentado
              opcoes={[{ valor: "todasAsParedes", rotulo: "Todas as paredes" }, { valor: "mesmaAltura", rotulo: "Só a mesma altura" }]}
              valor={props.perimetro}
              aoMudar={(perimetro: BaseDoPerimetro) => { if (!props.ocupado) props.alterarPerimetro(perimetro); }}
              rotuloAcessivel="Paredes que formam o perímetro"
            />
          </Campo>
        )}
      </Grupo>

      <Grupo titulo="2. Gerar os casos">
        <Campo
          rotulo="Separar externas e internas"
          explicacao="Ligado: um caso para as paredes externas e outro para as internas de cada altura (ex.: cintas diferentes no perímetro). Desligado: um caso por altura."
          apagado={!props.separar}
        >
          <Interruptor ligado={props.separar} aoMudar={props.alterarSeparar} rotuloAcessivel="Separar externas e internas" />
        </Campo>
        <Campo
          rotulo={`${props.gerouCasos && !props.selecaoMudou ? "✓" : "2."} Gerar casos`}
          ajuda={!selecionou ? "Faça o passo 1 primeiro." : `${contar(quantosCasos, "caso")}, ${props.separar ? "por altura e posição" : "por altura"}`}
          explicacao="Cria um card por altura. Depois você pode criar casos personalizados (para paredes que precisam de outras cintas) ou excluir os que não quiser."
          apagado={!selecionou}
        >
          <Botao variante="primario" disabled={!selecionou || !!props.ocupado} title={!selecionou ? "Selecione as paredes (passo 1)." : undefined} onClick={props.gerar}>
            {props.gerouCasos ? "Gerar do zero" : "Gerar casos"}
          </Botao>
        </Campo>
      </Grupo>

      {props.gerouCasos && props.selecaoMudou && mudancas.length > 0 && (
        <Aviso tom="atencao" titulo="A seleção mudou depois de gerar os casos">
          <p className={styles.paragrafo}>{juntar(mudancas)}. “Atualizar casos” leva a seleção para os casos sem perder o que foi configurado: as paredes novas vão para o caso da altura delas (ou para um caso novo).</p>
          <div className={styles.acoesDoAviso}>
            <Botao variante="secundario" disabled={!!props.ocupado} onClick={props.atualizarCasos}>Atualizar casos</Botao>
          </div>
        </Aviso>
      )}
    </>
  );
}
