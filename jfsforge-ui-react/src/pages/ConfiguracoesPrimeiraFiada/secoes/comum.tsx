import { Aviso } from "../../../ui";

/** Aviso padrão das seções avançadas. O complemento entra depois do texto (ex.: a escala de custos). */
export function AvisoAvancado({ complemento }: { complemento?: string }) {
  return (
    <Aviso tom="atencao" titulo="Avançado">
      Estes valores mudam a modulação. Foram calibrados em plantas de referência; se algo sair estranho, use “Voltar à
      fábrica” no campo ou “Restaurar fábrica”.{complemento ? " " + complemento : ""}
    </Aviso>
  );
}
