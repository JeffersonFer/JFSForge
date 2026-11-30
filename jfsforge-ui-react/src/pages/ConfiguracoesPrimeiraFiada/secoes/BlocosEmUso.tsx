import { CabecalhoDeSecao, Celula, Grupo, Tabela, TituloDeColuna, TituloDeLinha } from "../../../ui";
import { descricaoDaLinha, InterruptorLigado, useLinhaDeBlocos } from "../camposLigados";
import { useJanela } from "../contexto";

/**
 * Peças em uso por linha de blocos, em dois lugares independentes: entre os nós (trechos entre dois nós) e nas pontas
 * soltas (trechos com extremidade livre). Desligada num lugar, a peça nunca aparece ali; a peça fixa do nó (54 do T/cruz)
 * continua e o inteiro nunca é desligado.
 */
export function SecaoBlocosEmUso() {
  const { configuracao, metadados } = useJanela();
  const [linha, abasDasLinhas] = useLinhaDeBlocos(Object.keys(configuracao.Linhas));
  const pecas = configuracao.Linhas[linha]?.Pecas ?? {};
  const comprimentos = Object.keys(pecas).sort((primeiro, segundo) => Number(segundo) - Number(primeiro));
  const inteiro = descricaoDaLinha(metadados, linha)?.ComprimentoDoInteiroCm;

  return (
    <>
      <CabecalhoDeSecao
        titulo="Blocos em uso"
        descricao="Desligue as peças que nunca devem aparecer — separadamente entre os nós e nas pontas soltas (extremidade livre). Sem elas, a sobra vai para as outras peças ou para as juntas, conforme “Fora do módulo”."
      />
      {abasDasLinhas}
      <Grupo>
        <Tabela>
          <thead>
            <tr>
              <TituloDeColuna>Peça</TituloDeColuna>
              <TituloDeColuna centro ajuda="Pode aparecer nos trechos entre dois nós.">Entre nós</TituloDeColuna>
              <TituloDeColuna centro ajuda="Pode aparecer nas pontas soltas (parede sem nó na extremidade).">Pontas soltas</TituloDeColuna>
            </tr>
          </thead>
          <tbody>
            {comprimentos.map((comprimento) => {
              const ehOInteiro = Number(comprimento) === inteiro;
              const caminhoEntreNos = ["Linhas", linha, "Pecas", comprimento, "UsarEntreOsNos"];
              const caminhoPontasSoltas = ["Linhas", linha, "Pecas", comprimento, "UsarNasPontasSoltas"];
              return (
                <tr key={comprimento}>
                  <TituloDeLinha>{comprimento} cm</TituloDeLinha>
                  <Celula centro>
                    {ehOInteiro ? <span>sempre</span> : <InterruptorLigado caminho={caminhoEntreNos} rotuloAcessivel={`Usar a peça de ${comprimento} cm entre os nós`} />}
                  </Celula>
                  <Celula centro>
                    {ehOInteiro ? <span>sempre</span> : <InterruptorLigado caminho={caminhoPontasSoltas} rotuloAcessivel={`Usar a peça de ${comprimento} cm nas pontas soltas`} />}
                  </Celula>
                </tr>
              );
            })}
          </tbody>
        </Tabela>
      </Grupo>
    </>
  );
}
