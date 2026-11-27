# Regras da 1ª fiada — onde mexer

Tudo o que decide **quais peças** entram e **quem passa** nos encontros está aqui ou na tabela de cada linha.
A lógica de geometria (grafo, segmentos, gerador de candidatos) não tem preferência nenhuma: só monta as opções.

## Mudanças mais comuns

| Quero… | Onde |
|---|---|
| Mudar a preferência de uma peça (ex.: 9 mais caro que dois 4) | `Linhas/Linha14.cs` → `CustoDasPecas` (só números) |
| Permitir ou proibir uma peça na quina do L ou na ponta livre | `Linhas/Linha14.cs` → colunas "na quina" e "na ponta livre" (`null` = proibida) |
| Proibir uma peça encostada (perpendicular) no 54 do T/cruz | `Linhas/Linha14.cs` → `PodeEncostarNo54: false` |
| Deixar um compensador ficar na amarração do L | `Linhas/Linha14.cs` → `PodeFicarNaAmarracaoDoL: true` |
| Custo extra de uma peça encostada na quina do L | `Linhas/Linha14.cs` → `EncostadaNaQuina` |
| Avisar o usuário quando uma peça for usada fora da ponta livre | `Linhas/Linha14.cs` → `AvisarNoTrecho: true` |
| Limitar quantas peças de um tipo cabem num trecho | `Linhas/Linha14.cs` → `MaximoPorTrecho` |
| Mudar o peso de uma regra de posição (compensador no meio da parede, ao lado do 54…) | `Regras/Preferencias/PosicaoEFolga.cs` → `PesoDeFabrica` |
| Ligar/desligar uma regra | `Regras/RegistroDeRegras.cs` (uma linha por regra) |
| Mudar a amarração entre a 1ª e a 2ª fiada | `Regras/Amarracao/RegrasDeAmarracao.cs` |
| Mudar quem passa no L (convenção) | `Regras/QuemPassa/DecisaoDeQuemPassa.cs` + configuração `RegrasDeQuemPassa` |
| Mudar como o T e a cruz são decididos | `Regras/QuemPassa/DecisaoDeQuemPassa.cs` → `DecidePeloEncaixe` |

## Pastas

- `Restricoes/` — eliminam o candidato (peça proibida no lugar, 9 encostado no 54, passou do comprimento, compensadores vizinhos).
- `Preferencias/` — somam custo; vence o menor. A principal é `CustoDasPecasNoTrecho`, que lê a tabela da linha.
- `Amarracao/` — custo entre a 1ª fiada e a 2ª prevista (junta a prumo, amarração fraca).
- `QuemPassa/` — quem passa em cada encontro na 1ª fiada; a 2ª é sempre o inverso.

## Como as decisões se combinam

1. Para cada trecho entre encontros, o gerador monta as formas de preencher; as restrições descartam as inválidas;
   as preferências somam custo (tabela das peças + posição + folga).
2. Quem passa: T e cruz **pelo encaixe** (a parede que passa leva o 54; testa as combinações);
   L pela convenção, podendo desviar se o ganho passar do limiar (D15).
3. Blocos que já existem nas vizinhas mandam no encontro (D5) — nada aqui é recalculado nesses encontros.

## Regra para criar uma regra nova

Uma classe pequena em `Restricoes/` ou `Preferencias/` implementando `IRegraDeModulacao`, com `Id` estável
(gravado nas configurações — não mudar depois de publicado), e uma linha em `RegistroDeRegras.Gerais`.
Antes de criar, veja se não é só um número na tabela da linha.
