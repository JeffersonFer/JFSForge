import { CabecalhoDeSecao, Grupo } from "../../../ui";
import { CampoDeTexto, useLinhaDeBlocos } from "../camposLigados";
import { useJanela } from "../contexto";

export function SecaoCatalogo() {
  const { configuracao } = useJanela();
  const [linha, abasDasLinhas] = useLinhaDeBlocos(Object.keys(configuracao.Catalogo.Tipos));
  const tipos = configuracao.Catalogo.Tipos[linha] ?? {};
  const comprimentos = Object.keys(tipos).sort((primeiro, segundo) => Number(segundo) - Number(primeiro));

  return (
    <>
      <CabecalhoDeSecao titulo="Catálogo de tipos" descricao="Nome do tipo de família de bloco usado para cada peça. Tipo que não existir no projeto gera aviso e a peça não é lançada." />
      {abasDasLinhas}
      <Grupo>
        {comprimentos.map((comprimento) => (
          <CampoDeTexto key={comprimento} caminho={["Catalogo", "Tipos", linha, comprimento]} rotulo={`Peça de ${comprimento} cm`} />
        ))}
      </Grupo>
    </>
  );
}
