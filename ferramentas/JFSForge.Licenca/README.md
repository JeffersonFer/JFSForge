# jfsforge-licenca — emissão de licenças (Camada 5)

Ferramenta de linha de comando para **emitir licenças offline** do JFS Forge. Usa a **chave privada**
(segredo do autor, nunca entra no plugin) e reusa `JFSForge.Core`, então o formato do `.lic` nunca
diverge do verificador embutido no plugin.

Fica **fora** do `JFSForge.sln` de propósito — não afeta os 4 builds do plugin.

## 1. Gerar o par de chaves (uma vez)

```
dotnet run --project ferramentas/JFSForge.Licenca -c Debug -- gerar-chaves --saida-privada C:\chaves\jfsforge-privada.b64
```

- Guarde o arquivo da **privada** em local seguro. **Nunca** commite.
- Copie a **pública** impressa e cole em `src/JFSForge.Core/Seguranca/ChavePublicaLicenca.cs`
  (`public const string Base64 = "...";`). Enquanto estiver vazia, nenhuma licença autoriza
  (o plugin fica só no trial) — isso é o padrão seguro.

## 2. Pegar a impressão da máquina do cliente

O `.lic` é amarrado a uma máquina. O cliente informa o "código de máquina" dele (a impressão da
Camada 3 — hash de 64 caracteres). *(A telinha que mostra esse código no plugin ainda será feita;
por ora o valor pode ser obtido pela mesma lógica de `ImpressaoDaMaquina`/`ColetorDeImpressao`.)*

## 3. Assinar a licença

```
dotnet run --project ferramentas/JFSForge.Licenca -c Debug -- assinar ^
    --privada C:\chaves\jfsforge-privada.b64 ^
    --impressao <hash-de-64-chars-do-cliente> ^
    --validade 2027-12-31 ^
    --cliente "Construtora Fulano" ^
    --saida licenca.lic
```

`--validade yyyy-MM-dd` vale **até o fim desse dia** (23:59:59 UTC). Envie o `licenca.lic` por e-mail;
o cliente instala em `%ProgramData%\JFSForge\licenca.lic`.

## 4. Conferir antes de enviar (opcional)

```
dotnet run --project ferramentas/JFSForge.Licenca -c Debug -- conferir --impressao <hash> --lic licenca.lic --publica <base64-da-publica>
```

Mostra `Valida | Expirada | OutraMaquina | Invalida | Ausente`, como o plugin faria.

## Outros

- `publica --privada <arq>` reimprime a chave pública a partir da privada (se você perder a pública).
