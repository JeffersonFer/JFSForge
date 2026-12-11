# Aço no agrupador: marca de dono e replicador (regras de 10/12)

Pré-requisito G2.2 do agrupador (`docs/agrupador.md`). Regras levantadas com o usuário; ainda não codado.

## Escopo
- Replica **só o aço horizontal do Armador**:
  - os Framing "Graute Horizontal" (cintas, vergas e contravergas);
  - a marca `SP_CANALETA` dos blocos.
- **Fica de fora** (cada instância tem o seu, como hoje):
  - os grautes verticais (Grauteador, Grautear pelo CAD);
  - as tags das elevações.

## Marca de dono
- O Armador grava em cada barra (Extensible Storage) a parede dona, pelo `UniqueId`.
- A barra que atravessa um nó fica com a parede onde nasceu (decidido em 09/12).
- **Projeto antigo:** rodar o Armador de novo marca as barras.
- **Barra desenhada à mão, sem marca, numa parede de grupo:** o editor marca como dona a parede que a contém, pela
  posição, e a barra entra na rodada como as outras.

## Replicação
- **Espelhadas:** só espelham a posição, como os blocos. Nenhuma regra de lado é refeita.
- **No OK do editor:** o aço da instância editada substitui o das outras instâncias. Apaga as barras com dono naquela
  parede e copia/transforma as da instância editada, junto com `SP_CANALETA`.
- **Edição à mão** (mover ou apagar uma barra numa instância): entra na rodada como célula do domínio Armar. O OK
  replica e o Cancelar desfaz.

## Fiadas mudaram → aço limpo
- **Quando:** a 1ª/2ª fiada de uma parede armada muda, por qualquer ferramenta ou pela cadeia do editor. Refazer as
  fiadas de cima (Completar à mão ou autocompletar) também conta: as canaletas mudam de fiada.
- **O que acontece:**
  - o aço da parede é **limpo** (`LimpadorDeParedes`);
  - a parede volta para a etapa armar no fluxo;
  - ganha um **alerta coral na colmeia**, "aço limpo, armar de novo", que fica até a parede ser armada. É o mesmo
    mecanismo dos avisos do autocompletar: duplo clique abre a elevação; com o agrupador desligado, abre a colmeia só de
    avisos.
- **Paredes de grupo:** a limpeza vale para todas as instâncias. Elas têm o mesmo aço, e o OK replica as fiadas.

## Decidido na implementação
- **Ordem no mesmo gatilho:** limpa o aço primeiro, depois autocompleta.
- **Aço dentro de grupo do Revit:** o Limpador continua recusando. Com o agrupador, o aço fica fora do grupo (o grupo só tem a
  parede); se aparecer, a limpeza avisa e a parede fica como estava.

## Implementação (10/12) — falta validar no Revit
- **Marca:** `DonoDoAco` (Revit/Services/ArmadorDeParedes), Extensible Storage com o UniqueId da parede.
  - O motor do Armador marca as barras de cada parede depois de detalhar.
  - `LimpadorDeParedes.AcosDaParede` passa a devolver as barras marcadas com a parede, mais as sem marca que estão
    dentro dela. Barra marcada com outra parede nunca entra.
- **Replicação:** `ReplicadorDeFamilia` faz assim:
  1. marca as barras sem dono da referência;
  2. apaga o aço de cada membro junto com os blocos;
  3. copia o aço pelo mesmo caminho dos blocos (espelha nas espelhadas);
  4. marca as cópias com o membro.

  Quando a referência está armada, os alertas "aço limpo" das instâncias saem.
- **Rodada:** a `FotoDosGrupos` inclui o aço das paredes de grupo. O Cancelar devolve o aço, e mexer numa barra conta
  como edição da parede dona.
  - Barra nova: o dono vem da marca; sem marca, da parede mais perto.
  - Transação que só mexeu em aço (mover, apagar…) vira célula de Armar.
- **Limpeza:** `AcoPelasFiadas.Limpar` (chamado só pelo `FiadasMudaram`) limpa só as paredes que têm aço, com o `LimpadorDeParedes`. A parede volta à
  etapa armar e ganha o alerta "Aço limpo". Gatilhos:
  - todos os do autocompletar (antes dele);
  - 1ª fiada sozinha (todas juntas e em sequência);
  - Completar à mão;
  - cadeia do editor.

  O alerta sai quando o Armador arma a parede (depois do commit) ou quando o OK replica uma referência armada.
- **Avisos:** `AvisosDoAutocompletar` virou `AvisosDasParedes`, com o tipo (`Completar` ou `Armar`); cada parede pode
  ter os dois.
