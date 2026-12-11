# Autocompletar — spec (regras definidas em 10/12, ainda não implementado)

> **10/12/2026: em desenvolvimento.** Desligado por `AutocompletarFiadas.EmDesenvolvimento` (o interruptor do Completar fica travado). Veja docs/completar-variacoes.md.

## Princípio

> **10/12/2026: em desenvolvimento.** Desligado por `AutocompletarFiadas.EmDesenvolvimento` (o interruptor do Completar fica travado). Veja docs/completar-variacoes.md.
- O **Completar continua desacoplado** e fora da cadeia do agrupador. Quem organiza os nós é a 1ª e a 2ª fiada; as regras
  delas vão sendo refinadas até a modulação sair o mais perfeita possível.
- No fluxo da parede, a etapa **fiadas (1ª + 2ª, com nós)** se resolve antes do completar, porque pode exigir intervenção
  manual.
- O autocompletar é só uma **ligação opcional**: com ele ligado, depois que a 1ª/2ª fiada muda, o completar roda sozinho
  nas paredes que não precisam de decisão.

## Configuração
- Fica no **rodapé da janela do Completar**, com dois estados:
  - **Sem autocompletar** (padrão);
  - **Autocompletar só paredes que batem todas as fiadas**.
- É gravada no projeto, junto das outras opções do completar.

## Quando dispara
Sempre que **a 1ª ou a 2ª fiada de uma parede mudou** e ela tem as duas:
- lançamento da 1ª + 2ª fiada;
- 2ª fiada;
- edição de nós;
- editar parede (quando refaz a 2ª);
- cadeia do agrupador no OK (pela mesma regra geral: refez a 1ª/2ª).

## Quais paredes completa
- Só as paredes em que **o detector do completar não dá alerta** (nada a decidir: sem laje, patamar ou outra interferência
  entrando na parede).
- Usa a **pilha semeada**: a mesma que a janela do Completar mostraria para aquela altura, sem edição.
- **Parede já completada antes** (tinha fiadas acima da 2ª): **refaz sem perguntar**. Se a 1ª ou a 2ª mudou, as de cima já
  não valem.
- Grava a etapa **completar** no fluxo da parede (G16).

## Paredes que não completou
- Sinalizadas **na colmeia, de forma bem visível e pulsante**. O balão diz o motivo (ex.: "laje entrando a 280 cm —
  complete à mão") e o duplo clique abre a elevação.
- **Agrupador desligado:** a colmeia abre mesmo assim, para dar acesso rápido às elevações, deixando **claro que o
  agrupador está desligado**.
  - Proposta: núcleo com o selo "agrupador desligado", sem OK nem Cancelar (não há rodada para replicar), só o Sair.
  - As células somem quando a parede é completada.

## Decisões de visual (10/12)
- Célula "não completou": **cor de alerta própria** (vermelho-coral, diferente de todas as etapas), pulso forte.
- Agrupador ligado: as paredes autocompletadas **entram na rodada** como células âmbar de completar. O OK replica nas
  outras instâncias e o Cancelar desfaz junto com as fiadas.
- O aviso de parede pulada fica **até a parede ser completada** (à mão ou por outro autocompletar). O OK e o Cancelar da
  rodada não o apagam.

## Implementação (10/12) — falta validar no Revit
- **Core:** `DecisaoDoAutocompletar.Avaliar` (Core/PrimeiraFiada/Completar) decide se completa ou pula, e por quê
  (interferência, problema do cálculo, nada acima da 2ª, pilha que não bate). Testes em `AutocompletarTests`.
- **Opção:** `CompletarFiadas.Autocompletar` (desligada por padrão), salva no projeto pelo interruptor do rodapé do
  Completar (mensagem `configAutocompletar`).
- **Serviço:** `AutocompletarFiadas.Rodar` (Revit/Services/PrimeiraFiada). Só entram as paredes que já têm a 1ª e a 2ª.
  Ele apaga o que está acima da 2ª nas paredes que completam, copia a pilha semeada e conclui a etapa Completar no fluxo.
  Tudo numa transação própria, "Autocompletar fiadas", que a colmeia lê como domínio Completar (célula âmbar na rodada).
- **Gatilhos** (`FiadasMudaram.PrimeiraESegunda`, por último, depois da revisão de substituições; as ferramentas só
  dizem o que mudou, e o `FiadasMudaram` decide: limpa o aço e roda o autocompletar):
  - 2ª fiada;
  - 1ª + 2ª (todas juntas e em sequência);
  - edição de nós;
  - cadeia do editor de grupos, antes de replicar.

  Um erro vira só um aviso, e a ferramenta segue.
- **Avisos:** `AvisosDasParedes`, em memória por projeto (esquecidos ao fechar o projeto). O Completar à mão
  resolve os avisos das paredes que completou.
  - **Com o editor aberto:** ele mostra os avisos como células de alerta (coral #FF6B3D, pulso forte). Os alertas não
    contam como edição e são remostrados a cada rodada.
  - **Sem o editor:** `QuadroDeAvisos`, uma colmeia só de avisos. Não tem OK nem Cancelar; o selo diz "agrupador
    desligado" ou "editor fechado". O duplo clique abre a elevação, e a colmeia fecha quando não sobra aviso.
  - **Passagem entre os dois:** o editor, ao abrir, fecha o quadro; ao sair com avisos pendentes, reabre o quadro.
- **Protótipo:** `PrototipoColmeia --png <arquivo> --avisos`.
- **Pendente:**
  - validar no Revit;
  - o toggle "não considerar interferências" por parede (ideia, não implementado).
