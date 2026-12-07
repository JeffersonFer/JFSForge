import { useState } from "react";
import { Aviso, Botao, Grupo } from "../../ui";
import styles from "./GerenciadorDeElevacoes.module.css";
import type { MensagemParaORevit, TelaComPadroes } from "./tipos";

const telas: { tela: TelaComPadroes; titulo: string; volta: string }[] = [
  {
    tela: "numeracao",
    titulo: "Tipos e numeração",
    volta: "Os prefixos de todos os tipos de parede voltam aos de fábrica. As elevações só mudam de nome no próximo Renumerar.",
  },
  {
    tela: "crop",
    titulo: "Crop",
    volta: "As margens do crop voltam a 80 cm nas laterais e 100 cm em cima e embaixo. Os crops só mudam no próximo Ajustar crops.",
  },
  {
    tela: "folhas",
    titulo: "Folhas",
    volta: "Margens, espaços, carimbo, quantitativo, tipo e posição do título e alinhar pelo nível voltam aos de fábrica. A folha inicial e os formatos de folha ficam. As folhas só mudam no próximo Organizar.",
  },
  {
    tela: "categorias",
    titulo: "Categorias de parede",
    volta: "Ficam só Estrutural (incluída) e Vedação (fora), com os comentários de fábrica. As categorias criadas saem.",
  },
  {
    tela: "detalhes",
    titulo: "Elevações de detalhe",
    volta: "As regras pelo nome voltam a \"detalhe\". As elevações marcadas com \"É detalhe\" continuam marcadas.",
  },
];

/**
 * Restaurar padrões: volta as configurações de uma tela às de fábrica, com confirmação. Só as escolhas da tela:
 * conjuntos, elevações, marcas de detalhe, a folha inicial e os formatos de folha não mudam.
 */
export function SecaoDePadroes(props: { travado: boolean; pedir: (mensagem: MensagemParaORevit, rotulo: string) => void }) {
  const [aConfirmar, setAConfirmar] = useState<TelaComPadroes | null>(null);

  return (
    <>
      {telas.map(({ tela, titulo, volta }) => (
        <Grupo key={tela} titulo={titulo} descricao={volta}>
          {aConfirmar === tela ? (
            <>
              <Aviso tom="atencao">Restaurar os padrões de {titulo}? Desfazer no Revit volta.</Aviso>
              <div className={styles.barra}>
                <Botao variante="primario" disabled={props.travado}
                  onClick={() => {
                    setAConfirmar(null);
                    props.pedir({ tipo: "restaurarPadroes", tela }, `Restaurando os padrões de ${titulo}`);
                  }}>
                  Restaurar
                </Botao>
                <Botao variante="texto" onClick={() => setAConfirmar(null)}>Cancelar</Botao>
              </div>
            </>
          ) : (
            <div className={styles.barra}>
              <Botao disabled={props.travado} onClick={() => setAConfirmar(tela)}>Restaurar padrões</Botao>
            </div>
          )}
        </Grupo>
      ))}
    </>
  );
}
