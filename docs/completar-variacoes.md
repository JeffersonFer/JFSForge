# Completar — variações gravadas

Decidido com o usuário em 10/12/2026.

- **Variação** = paredes com a mesma altura **e** as mesmas lajes/patamares (tipo, base e topo em relação à base da
  parede, a 0,1 cm). Chave: `VariacaoDoCompletar.Chave` (Core).
- **O que grava** (ao confirmar o Completar, na mesma transação: um Ctrl+Z desfaz junto): a pilha de fiadas e o
  cortar/nascer de cada laje/patamar, pela assinatura (não pelo Id do elemento). Os interruptores de "não considerar"
  laje/patamar **não** são gravados.
- **Onde:** no projeto, DataStorage próprio (`RepositorioDasVariacoes`, esquema `A41D7C3E-58F2-4B96-8E0D-2C61B9F4A753`).
- **Na volta:** o card da mesma variação abre com a pilha e os modos gravados e o selo "configuração gravada";
  "Voltar à sugestão" põe de volta a pilha e os modos do motor (`FiadasSugeridas`, `ModoSugerido`).
- A gravação deixa de valer se mudou a altura da fiada, a junta, ou se tem bloco de 11 e o projeto deixou de usar.
- **Autocompletar:** em desenvolvimento (`AutocompletarFiadas.EmDesenvolvimento = true`): não roda, e o interruptor do
  rodapé fica travado com "em desenvolvimento". Por isso a variação gravada ainda não é usada por ele.
