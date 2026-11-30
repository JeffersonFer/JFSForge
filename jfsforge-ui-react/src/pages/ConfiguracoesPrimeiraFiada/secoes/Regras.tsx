import { CabecalhoDeSecao, Campo, Grupo, Interruptor } from "../../../ui";
import { iguais } from "../caminhos";
import { EntradaLigada } from "../camposLigados";
import { useJanela } from "../contexto";
import type { AjusteDeRegra, DescricaoDeRegra } from "../tipos";
import { AvisoAvancado } from "./comum";
import styles from "../ConfiguracoesPrimeiraFiada.module.css";

const GRUPOS_DE_REGRAS: { tipo: DescricaoDeRegra["Tipo"]; titulo: string; descricao: string }[] = [
  { tipo: "Restricao", titulo: "Restrições", descricao: "Eliminam a solução que as viola." },
  { tipo: "Preferencia", titulo: "Preferências", descricao: "Somam custo; vence a solução mais barata. Os valores ficam na tabela de peças e nos pesos." },
  { tipo: "Amarracao", titulo: "Amarração entre fiadas", descricao: "Custo das juntas da 2ª fiada sobre as da 1ª." },
];

/** Regra sem ajuste gravado = ligada e como calibrada. */
const SEM_AJUSTE: AjusteDeRegra = { Ligada: true, Peso: 1 };

export function SecaoRegras() {
  const { configuracao, fabrica, metadados, alterar } = useJanela();

  return (
    <>
      <CabecalhoDeSecao titulo="Regras" descricao="Ligue ou desligue cada regra e ajuste o multiplicador do custo dela (1 = como calibrado)." />
      <AvisoAvancado />
      {GRUPOS_DE_REGRAS.map((grupo) => (
        <Grupo key={grupo.tipo} titulo={grupo.titulo} descricao={grupo.descricao}>
          {metadados.Regras.filter((regra) => regra.Tipo === grupo.tipo).map((regra) => {
            const atual = configuracao.Regras[regra.Id] ?? SEM_AJUSTE;
            return (
              <Campo
                key={regra.Id}
                rotulo={regra.Nome}
                ajuda={regra.Descricao}
                alterado={!iguais(atual, fabrica.Regras[regra.Id] ?? SEM_AJUSTE)}
                apagado={!atual.Ligada}
              >
                <div className={styles.controlesDaRegra}>
                  {grupo.tipo !== "Restricao" && <MultiplicadorDaRegra id={regra.Id} />}
                  <Interruptor
                    ligado={atual.Ligada}
                    aoMudar={(ligada) => alterar(["Regras", regra.Id], { ...atual, Ligada: ligada })}
                    rotuloAcessivel={`Ligar ou desligar ${regra.Nome}`}
                  />
                </div>
              </Campo>
            );
          })}
        </Grupo>
      ))}
    </>
  );
}

/** O multiplicador só existe na configuração depois que a regra é ajustada uma vez; antes disso, um botão "× 1". */
function MultiplicadorDaRegra({ id }: { id: string }) {
  const { configuracao, alterar } = useJanela();
  if (!configuracao.Regras[id]) {
    return (
      <button type="button" className={styles.botaoTracejado} onClick={() => alterar(["Regras", id], { ...SEM_AJUSTE })} title="Ajustar o multiplicador">
        × 1
      </button>
    );
  }
  return (
    <span title="Multiplicador do custo da regra">
      <EntradaLigada caminho={["Regras", id, "Peso"]} unidade="×" compacta rotuloAcessivel="Multiplicador" />
    </span>
  );
}
