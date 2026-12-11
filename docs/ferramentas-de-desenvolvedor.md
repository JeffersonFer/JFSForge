# Ferramentas de desenvolvedor (Acompanhar › Desenvolvedor)

Ferramentas de debug para a fase de testes em projeto real. Só leem o modelo e gravam um arquivo para levar à
conversa de desenvolvimento.

## Ler parede

- Usa a parede selecionada (se for uma só); sem seleção, pede um clique numa parede (Esc cancela).
- Grava `Documentos\JFSForge\Leituras\parede-<elevação>-<data-hora>.json`. A janela lista as leituras da sessão, com
  "Copiar caminho" e "Mostrar na pasta".
- Conteúdo:
  - parede: Id, elevação, tipo, grupo, eixo como a modulação vê (início/fim, comprimento, espessura, base, altura,
    linha de blocos), aberturas como a modulação vê, avisos da leitura e parâmetros;
  - fluxo (etapas feitas e pendentes), avisos da colmeia, quantas barras têm a marca de dono desta parede;
  - configuração usada (altura da fiada, portas e janelas);
  - elementos de modelo cuja caixa cruza a caixa da parede + 30 cm: classe (bloco, aço horizontal, graute horizontal,
    porta, janela, parede vizinha, outro), família/tipo/comentário de tipo, fiada (blocos), se está na faixa da parede,
    posição e extensão no sistema da parede, ângulo com a parede, espelhado, dono do aço, grupo, hospedeiro e
    parâmetros com valor;
  - `tipos`: parâmetros de cada tipo, uma vez só.
- Sistema da parede, em cm: **s** ao longo do eixo (0 no início), **d** afastamento do eixo (positivo à esquerda de
  quem anda do início para o fim), **z** acima da base.
- Código: `Services/Desenvolvedor/LeituraDaParede.cs`; ações `lerParede`/`abrirLeitura` no `AcompanharHandler`;
  React `pages/Acompanhar/SecaoDesenvolvedor.tsx`.
