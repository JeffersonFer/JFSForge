import { CabecalhoDeSecao, Grupo } from "../../../ui";
import { CampoEscolha, CampoNumerico } from "../camposLigados";
import { useJanela } from "../contexto";

export function SecaoForaDoModulo() {
  const { configuracao } = useJanela();
  const comportamento = configuracao.ForaDoModulo.Comportamento;

  return (
    <>
      <CabecalhoDeSecao titulo="Fora do módulo" descricao="O que fazer quando a medida de um trecho não fecha com as peças (medidas de eixo a eixo que não são múltiplas de 5 cm)." />
      <Grupo>
        <CampoEscolha
          caminho={["ForaDoModulo", "Comportamento"]}
          rotulo="Comportamento"
          opcoes={[
            { valor: "DistribuirNasJuntas", rotulo: "Juntas variáveis", recomendada: true, detalhe: "Nunca deixa trecho sem bloco: a diferença vai para as juntas e a parede fica vermelha." },
            { valor: "FolgaNaPontaLivre", rotulo: "Folga na ponta livre", detalhe: "Deixa uma sobra no fim da parede (só em ponta livre)." },
            { valor: "NaoLancar", rotulo: "Não lançar", detalhe: "O trecho fica sem blocos, com aviso." },
          ]}
        />
      </Grupo>

      {comportamento === "DistribuirNasJuntas" && (
        <Grupo titulo="Espessura das juntas">
          <CampoNumerico caminho={["ForaDoModulo", "JuntaMinimaIdealCm"]} rotulo="Mínima ideal" />
          <CampoNumerico caminho={["ForaDoModulo", "JuntaMaximaIdealCm"]} rotulo="Máxima ideal" />
          <CampoNumerico caminho={["ForaDoModulo", "JuntaMinimaAceitaCm"]} rotulo="Mínima aceita" ajuda="Abaixo disso o trecho não é lançado. Entre a aceita e a ideal, só em último caso." />
          <CampoNumerico caminho={["ForaDoModulo", "JuntaMaximaAceitaCm"]} rotulo="Máxima aceita" ajuda="Acima disso o trecho não é lançado. Entre a ideal e a aceita, só em último caso." />
        </Grupo>
      )}

      {comportamento === "FolgaNaPontaLivre" && (
        <Grupo>
          <CampoNumerico caminho={["ForaDoModulo", "FolgaMaximaCm"]} rotulo="Folga máxima" />
        </Grupo>
      )}
    </>
  );
}
