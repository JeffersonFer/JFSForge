# Pendências da modulação (resumo de 11/12/2026)

Resumo do que falta, recuperado das specs e da memória. Ao retomar, **começar pelas perguntas em aberto**.

## Respostas do usuário (11/12)
- **Limite da defasagem da 2ª = sempre meio módulo** (14x39: 20 cm). Já existe: a regra "amarração menor que meio bloco"
  usa o módulo da linha ÷ 2 (`AmarracaoMenorQueMeioBloco`, módulo da linha nas configurações); não precisa de campo novo.
  Ainda falta dizer: a troca para "ignorar as aberturas" vale por trecho ou pela parede inteira.
- **PAR5/PAR26 não tinham blocos antigos**: a 1ª saiu do algoritmo e rodar de novo dá o mesmo resultado. Padrão notado
  pelo usuário: numa das paredes onde elas amarram **não cabe o T com o bloco de 54**. Ele vai mandar duas leituras de
  várias paredes (com as paredes que elas amarram, só 1ª e 2ª, portas e janelas ligadas) para investigar esse caso
  especial. A hipótese dos blocos antigos fica descartada.

## Perguntas em aberto (fazer ao retomar)
- (respondida 11/12) **A 1ª manda na 2ª**: se a 1ª não acertou os batentes, a 2ª não se esforça para acertá-los — só
  defasa a 1ª (meio módulo). O acerto fino nos batentes fica para o compatibilizador (futuro: trocar blocos vizinhos dos
  batentes até a modulação ficar boa).
2. Analisar as duas leituras de várias paredes da PAR5/PAR26 (caso do T sem espaço para o 54).

## 1. Modulação (prioridade)
1. **Controle da defasagem da 2ª**: a 2ª tem que defasar; tenta sempre acertar os batentes, mas só mantém se não estragar
   a defasagem; se não der, ignora as aberturas no trecho. O gerador da 1ª **não** muda (decisão do usuário).
2. **T sem espaço para o 54** perto da PAR5/PAR26: investigar com as leituras (hipótese dos blocos antigos descartada).
3. **Edição de nós propagando pelos grupos** (novo, 11/12): a edição de um nó numa parede de grupo vale para todas as
   cópias; os nós das cópias mudam as vizinhas delas, e assim por diante. A propagação segue, grupo por grupo, até chegar
   em paredes que não precisam mudar, garantindo que todas as amarrações fiquem corretas no fim.
4. **Verificador de qualidade das amarrações** (novo, 11/12): ferramenta desacoplada (Core) que avalia as amarrações
   (juntas a prumo, amarração fraca, nós desencontrados, cópias diferentes do representante). Usada pelo projetista (um
   botão / relatório) e por outras classes na tomada de decisão (ex.: a 2ª escolher entre aberturas e defasagem, a
   propagação saber onde parar, o lote avisar no hexágono).
5. **Nós gêmeos** (`nos-gemeos.md`, decidido 10/12, não codado): nós que a replicação deixa iguais têm a mesma
   amarração (1ª fiada, Edição de nós, cadeia); a Edição de nós trata o conjunto de gêmeos inteiro. Começar por um teste
   da PAR4.
6. **Simetria da parede** (mesma spec, não codada): metade + espelho.
7. **Orientação do 34**: confirmar no Revit que a "esquerda" da família é o −X em planta.
8. **34 nas pontas**: ficou preferência forte; explicar melhor a pergunta "obrigatória × preferência".

## 2. Fluxo por lote (`fluxo-por-lote.md`)
9. Validar no Revit: botão pulsando, indicador de processamento, blocos visíveis no Editar 1ª, 2ª de todas juntas.
10. Começar o lote pelo editor de grupos (botão de lançar fiadas na colmeia do editor).
11. Edição fora do "Editar 1ª": detectar e mostrar "edição ignorada" no hexágono.
12. Sair durante a edição: desfazer a edição (hoje fica como está).
13. Blocos de canto de vizinha fora do lote podem ficar escondidos no Editar 1ª.
14. Concluir a edição recria a 2ª do lote inteiro (só mais lento).

## 3. Implementado, falta validar no Revit
15. Aço no agrupador (`aco-no-agrupador.md`).
16. "Pela parede inicial" e "pela ordem" com a lógica do automático.
17. Cadeia do OK que só avisa.
18. Botão "2ª Fiada" recriando sempre a 2ª a partir da 1ª.
19. Completar e Compatibilizar chamados pelo lote.
20. Editor de grupos revisto em 09/12 (`agrupador.md`, fase 3).

## 4. Deixados para depois
21. Autocompletar desligado ("em desenvolvimento") até o usuário pedir.
22. Substituições da Fase 5: conferir se o revisor roda no fim de todos os lançamentos novos.
23. Agrupador em aberto: limite da cadeia, marca de dono das vergas, fontes plano B.
24. Ligar o portão do agrupador em todas as ferramentas numa passada só.
25. 1ª fiada em aberto (`primeira-fiada.md`): recalibrar pesos, 34/4 "equilibrados", linha 19, regras de amarração na
    janela de configurações.
26. Pontas soltas do Acompanhar: gravado, sem efeito no gerador (regra pendente).
27. Segurança offline (outra sessão; não commitada).

## Análise das leituras de 11/12 (PAR5/PAR26 com as vizinhas)
- **Padrão geométrico**: degrau de 20 cm na fachada (PAR7 y=1032 → PAR5 y=1052 → PAR8 y=1032; PAR23 y=7 → PAR26 y=−13 →
  PAR24 y=7). Cada degrau cria **dois nós a 20 cm um do outro** na parede de ligação: PAR46 (canto com PAR7 + T da PAR5
  a 20 cm), PAR48 (T da PAR8 e T da PAR5 a 20 cm, de lados opostos), PAR47 e PAR49 (iguais). O 54 do T não cabe.
- **Efeito**: na 1ª a PAR5 passa no início (T invertido, o 54 não cabe na PAR46) e **não** passa no fim (a PAR48 passa);
  na 2ª tudo inverte. A corrida da 1ª (−8..253) e a da 2ª (7..268) têm o mesmo tamanho e ficam **deslocadas 15 cm**: a 2ª
  igual à 1ª deslocada daria juntas a 15 cm (fraca), e para chegar a 20 entram 4 e 9 espalhados. Reproduzido no teste de
  rascunho (scratchpad `Par5Par26Rascunho.cs`, `ComoNoModelo`): com e sem aberturas sai ruim com essas decisões.
- No caso bom (leitura de 10/12) a PAR5 passava **nas duas pontas** na mesma fiada: a 1ª (−8..268) fica 30 cm maior que
  a 2ª (7..253), cada ponta absorve 15 e a defasagem de 20 fecha com 34/39 limpos.
- **Proposta (a discutir)**: regra de quem passa só para esse caso especial — quando um nó de uma ponta fica decidido
  porque o 54 não cabe (nós a 20 cm), a outra ponta da mesma parede acompanha, para a parede passar nas duas pontas na
  mesma fiada. Não mexe no gerador de peças.
- **APLICADO 11/12 para teste (não validado no Revit):**
  - Core `PlanejadorComPrevisao.PontasNaMesmaFiada`: parede com as duas pontas em encontros e um nó apertado (outro nó a
    menos de meio 54 + meia espessura) → a combinação que a faz passar numa ponta na 1ª e na outra só na 2ª leva
    penalidade de 1.000.000 (sai da disputa se houver alternativa; senão fica a melhor e o plano avisa "nós apertados").
    Paredes sem nó apertado: lista de combinações igual, resultado igual. Gerador de peças intocado.
  - Revit `PlanejamentoDasFiadas.PlanejarPrimeira`: a 1ª lê também a segunda camada de paredes (as que tocam as
    vizinhas) e os blocos da 1ª em volta das vizinhas, só para enxergar quem passa na outra ponta delas
    (`ParedesDoComando.SegundaCamada` / `BlocosDaPrimeiraNasVizinhas`).
  - 546 testes do Core verdes. Na simulação sequencial (scratchpad `EmSequencia`) as paredes de ligação passaram a
    decidir os nós apertados de forma coerente e PAR5/PAR26 saem com defasagem 20; mas a simulação não reproduziu o
    resultado ruim do modelo nem sem a regra — validar no Revit.
- **11/12 — a regra das pontas NÃO funcionou no Revit: desfeita** (PlanejadorComPrevisao e a leitura da segunda camada
  para decidir voltaram como estavam).
- **Decisão do usuário: nesse caso especial, lançar sem considerar as janelas** (dá bom resultado; configuração rara; a
  fiada pode ser editada à mão). APLICADO para teste:
  - Core `NosApertados`: parede com janela e as **duas** pontas em nós apertados (outro encontro a menos de meio 54 +
    meia espessura) → modulada sem as janelas, na 1ª e na 2ª. Portas continuam. Testes `NosApertadosTests` (550 verdes).
  - Revit `PlanejamentoDasFiadas.Eixos` (1ª, 2ª e Edição de nós): detecta com a segunda camada de paredes
    (`ParedesDoComando.SegundaCamada`, porque o outro encontro do degrau costuma estar numa parede que não é vizinha) e
    tira as janelas só das paredes processadas do caso especial. Falta validar no Revit.
