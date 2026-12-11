# Camada 6 — ofuscação + anti-tamper (ConfuserEx2)

Ofusca a saída de Release do plugin e do ajudante de fim-de-teste. Tem **interruptor próprio**
(`Ofuscacao` em [`build/Seguranca.props`](../build/Seguranca.props)), **independente das travas**: Release
ofusca por padrão, inclusive com `-p:SemTravas=true` ("só ofuscação"); o **Debug nunca é ofuscado**. Sem a
ferramenta instalada, o build **não falha** — só avisa e deixa a saída sem ofuscar.

## 1. Instalar o ConfuserEx2

Baixe o ConfuserEx2 (gratuito) e localize o `Confuser.CLI.exe`. Aponte de uma das formas:

- Variável de ambiente (recomendado):
  ```powershell
  setx CONFUSEREX_CLI "C:\ferramentas\ConfuserEx2\Confuser.CLI.exe"
  ```
- Ou por build: `-p:ConfuserCli=C:\ferramentas\ConfuserEx2\Confuser.CLI.exe`

> Suporte a **net8/net10 no ConfuserEx2 é comunitário e pode ser instável**. Depois de ligar, **teste os
> três Revit (2025/2026/2027)** abrindo o plugin de verdade antes de publicar.

## 2. Compilar com ofuscação

```powershell
dotnet build src/JFSForge.Revit -c "Release R25" -p:Platform=x64
dotnet build src/JFSForge.Revit -c "Release R26" -p:Platform=x64
dotnet build src/JFSForge.Revit -c "Release R27" -p:Platform=x64
dotnet build src/JFSForge.Desinstalador -c "Release R25" -p:Platform=x64
```

O target `OfuscarSaida` roda após o build: gera o `.crproj` efetivo em `obj\` (trocando `__OUTDIR__` pela
pasta de saída), roda o Confuser, copia os binários ofuscados por cima dos originais e limpa o temporário.

Build **sem** ofuscação (emergência/diagnóstico), mesmo em Release:
```powershell
dotnet build src/JFSForge.Revit -c "Release R25" -p:Platform=x64 -p:SemOfuscacao=true
```

Build **só com ofuscação** (todas as travas desligadas):
```powershell
dotnet build src/JFSForge.Revit -c "Release R25" -p:Platform=x64 -p:SemTravas=true
```

## 3. O que é (e o que não é) ofuscado

| Módulo | Rename | Anti-tamper | Fluxo + strings |
|---|---|---|---|
| `JFSForge.Core.dll` | ✅ 100% | ✅ | ✅ |
| `JFSForgeDesinstalador.exe` + seu `Core.dll` | ✅ 100% | ✅ | ✅ |
| `JFSForge.Revit.dll` | ❌ | ❌ | ✅ |
| `JFSForge.UI.dll` | ❌ | ❌ | ✅ |

**Por que o Revit.dll não é renomeado nem anti-tamperizado:** o Revit carrega o assembly, a classe
`JFSForge.Revit.Application.App` (no `.addin`) e todos os `JFSForge.Revit.Commands.*` (passados como
**string** no `App.cs`) **por nome**; há ainda WPF/reflexão. Renomear ou reescrever o módulo quebraria o
carregamento. O **algoritmo de verdade mora no `JFSForge.Core.dll`**, esse sim protegido ao máximo. O Core
e o Revit/UI vão no **mesmo passo** do Confuser, então o rename do Core corrige as referências nos outros.

## 4. Assinar o ajudante

Depois de ofuscar, **assine** o `JFSForgeDesinstalador.exe` (certificado de code-signing) antes de
empacotar no instalador — evita alarme de antivírus (desinstalador ofuscado sem assinatura chama atenção).

## Arquivos

- `JFSForge.Revit.crproj` — regras do pacote `DLLs\{ano}` (Core + Revit + UI).
- `JFSForge.Desinstalador.crproj` — regras do ajudante.
- `Ofuscacao.targets` — integração no build (importado pelos dois `.csproj`).
