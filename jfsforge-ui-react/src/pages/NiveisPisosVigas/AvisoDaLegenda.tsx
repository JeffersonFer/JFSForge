import { Aviso } from "../../ui";
import type { SituacaoDaLegenda } from "./tipos";

/** Enquanto a legenda não existe no projeto, nada é aplicado: diz o que fazer. Some quando ela existe. */
export function AvisoDaLegenda({ situacao }: { situacao: SituacaoDaLegenda }) {
  if (situacao.existe) return null;
  return (
    <Aviso tom="atencao" titulo={`Crie a legenda "${situacao.nome}" para aplicar`}>
      {situacao.problema ?? `Crie no projeto uma legenda vazia chamada "${situacao.nome}" e clique em Reler modelo.`}
    </Aviso>
  );
}
