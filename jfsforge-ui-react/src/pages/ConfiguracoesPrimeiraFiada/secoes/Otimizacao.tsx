import { CabecalhoDeSecao, Grupo } from "../../../ui";
import { CampoEscolha, CampoNumerico } from "../camposLigados";
import { useJanela } from "../contexto";

export function SecaoOtimizacao() {
  const { configuracao } = useJanela();
  return (
    <>
      <CabecalhoDeSecao titulo="Otimização do L" descricao="Nos cantos em L sem blocos, o plugin pode desviar da regra de quem passa quando isso melhora bem a modulação." />
      <Grupo>
        <CampoEscolha
          caminho={["Otimizacao", "Modo"]}
          rotulo="Modo"
          opcoes={[
            { valor: "ComLimiar", rotulo: "Com limiar", recomendada: true, detalhe: "Segue a regra e só desvia se o ganho passar do limiar." },
            { valor: "Livre", rotulo: "Livre", detalhe: "Fica sempre com a combinação de menor custo." },
            { valor: "SoRegra", rotulo: "Só a regra", detalhe: "Nunca desvia." },
          ]}
        />
        {configuracao.Otimizacao.Modo === "ComLimiar" && (
          <CampoNumerico caminho={["Otimizacao", "Limiar"]} rotulo="Limiar" ajuda="Ganho mínimo, em pontos, para desviar num canto. Calibrado: 100 (ganhos pequenos ficam abaixo de 90, os que valem a pena acima de 160)." />
        )}
      </Grupo>
    </>
  );
}
