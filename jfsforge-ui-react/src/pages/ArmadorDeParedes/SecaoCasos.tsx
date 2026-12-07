import type { ReactNode } from "react";
import { Aviso, Botao, CabecalhoDeSecao, Campo, EntradaNumerica, Grupo, Interruptor } from "../../ui";
import { formatar } from "./textos";
import { CONFIGURACOES_DE_FABRICA, type Ocupado } from "./tipos";
import styles from "./ArmadorDeParedes.module.css";

type Props = {
  referenciaPadraoCm: number;
  alterarReferenciaPadrao: (cm: number) => void;
  coresLigadas: boolean;
  alterarCores: (ligadas: boolean) => void;
  pintarDeNovo: () => void;
  ocupado: Ocupado;
  semCasos: boolean;
  /** Sem ele (modo Seleção), não há "+ Novo caso". */
  novoCaso?: () => void;
  /** Limpa as paredes de todos os casos mostrados; desligado se não há paredes. */
  limparTodas: () => void;
  podeLimpar: boolean;
  /** Modo Seleção: quais paredes e como os casos se ligam ao Geral. */
  avisoDaSelecao?: ReactNode;
  /** Aviso de mudanças no modelo desde a última vez (ao reabrir). */
  avisoDoModelo: ReactNode;
  /** Os cards. */
  children: ReactNode;
};

/** Padrões de todos os casos, os cards e o "+ Novo caso". */
export function SecaoCasos(props: Props) {
  const referenciaValida = Number.isFinite(props.referenciaPadraoCm);

  return (
    <>
      <CabecalhoDeSecao
        titulo="Casos"
        descricao="Cada caso arma suas paredes com as mesmas cintas, vergas e referência de detalhamento. As cotas são medidas da base de cada parede: um caso serve para vários pavimentos."
      />

      {props.avisoDaSelecao}
      {props.avisoDoModelo}

      <Grupo titulo="Para todos os casos">
        <Campo
          rotulo="Referência do detalhamento"
          explicacao="O H_DETALHE das barras parte desta cota, medida da base da parede. 0 cm = base da parede, onde fica a 1ª fiada. Cada caso pode usar outro valor."
          alterado={props.referenciaPadraoCm !== CONFIGURACOES_DE_FABRICA.referenciaPadraoCm}
          erro={referenciaValida ? undefined : "Informe um número."}
          dica={`Padrão: ${formatar(CONFIGURACOES_DE_FABRICA.referenciaPadraoCm)} cm`}
        >
          <EntradaNumerica valor={props.referenciaPadraoCm} unidade="cm" invalida={!referenciaValida} aoMudar={props.alterarReferenciaPadrao} rotuloAcessivel="Cota de referência padrão" />
        </Campo>
        <Campo
          rotulo="Cores no Revit"
          explicacao={<>
            <p>Pinta as paredes de cada caso com a cor do card, na vista ativa, para conferir os casos no modelo. Clique na cor de um card para sortear outra.</p>
            <p>As cores saem quando a janela fecha. Trocou de vista? Use “Pintar na vista ativa”.</p>
          </>}
          apagado={!props.coresLigadas}
        >
          {props.coresLigadas && <Botao variante="texto" disabled={!!props.ocupado} onClick={props.pintarDeNovo}>Pintar na vista ativa</Botao>}
          <Interruptor ligado={props.coresLigadas} aoMudar={props.alterarCores} rotuloAcessivel="Cores dos casos no Revit" />
        </Campo>
        <Campo
          rotulo="Limpar armações"
          explicacao={<>
            <p>Apaga todo o aço horizontal dentro das paredes dos casos (tipos com Comentário de tipo “Graute Horizontal”, inclusive o feito à mão) e põe SP_CANALETA = 0 em todos os blocos delas. Os casos e as configurações ficam.</p>
            <p>Processar já limpa as paredes antes de armar: use isto para tirar o aço sem armar de novo. Parede com aço em grupo é pulada. Ctrl+Z no Revit desfaz.</p>
          </>}
        >
          <Botao variante="secundario" disabled={!!props.ocupado || !props.podeLimpar} onClick={props.limparTodas}>
            {props.ocupado?.acao === "limpar" && props.ocupado.casoId == null ? "Limpando…" : "Limpar todas"}
          </Botao>
        </Campo>
      </Grupo>

      {props.semCasos && props.novoCaso && <Aviso tom="informacao" titulo="Nenhum caso">Crie um caso personalizado abaixo ou gere os casos em Paredes.</Aviso>}
      {props.children}

      {props.novoCaso && (
        <div className={styles.barraDeCasos}>
          <Botao variante="secundario" disabled={!!props.ocupado} onClick={props.novoCaso}>+ Novo caso personalizado</Botao>
          <span className={styles.dicaDaBarra}>Para paredes que precisam de cintas diferentes das outras da mesma altura.</span>
        </div>
      )}
    </>
  );
}
