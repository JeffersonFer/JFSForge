import { useEffect } from "react";
import { HashRouter, Routes, Route } from "react-router-dom";
import { QuantitativoPilaretes } from "./pages/QuantitativoPilaretes/QuantitativoPilaretes";
import { AplicadorDeTags } from "./pages/AplicadorDeTags/AplicadorDeTags";
import { ConfiguracoesPrimeiraFiada } from "./pages/ConfiguracoesPrimeiraFiada/ConfiguracoesPrimeiraFiada";
import { CompletarFiadas } from "./pages/CompletarFiadas/CompletarFiadas";
import { Acompanhar } from "./pages/Acompanhar/Acompanhar";
import { ArmadorDeParedes } from "./pages/ArmadorDeParedes/ArmadorDeParedes";
import { GerenciadorDeElevacoes } from "./pages/GerenciadorDeElevacoes/GerenciadorDeElevacoes";
import { NiveisPisosVigas } from "./pages/NiveisPisosVigas/NiveisPisosVigas";

function App() {
  // Avisa o host WPF que a interface já pintou, para ele esconder o overlay de carregamento nativo.
  // Tipo próprio ("interface-pronta"), NÃO "pronto": "pronto" é mensagem de negócio de várias
  // ferramentas (CompletarFiadas/ConfiguracoesPrimeiraFiada/ArmadorDeParedes pedem os dados com ele).
  // Único lugar, desacoplado das páginas.
  useEffect(() => {
    const id = requestAnimationFrame(() => {
      window.chrome?.webview?.postMessage({ tipo: "interface-pronta" });
    });
    return () => cancelAnimationFrame(id);
  }, []);

  return (
    <HashRouter>
      <Routes>
        <Route path="/quantitativo-pilaretes" element={<QuantitativoPilaretes />} />
        <Route path="/aplicador-de-tags" element={<AplicadorDeTags />} />
        <Route path="/configuracoes-primeira-fiada" element={<ConfiguracoesPrimeiraFiada />} />
        <Route path="/completar-fiadas" element={<CompletarFiadas />} />
        <Route path="/acompanhar" element={<Acompanhar />} />
        <Route path="/armador-de-paredes" element={<ArmadorDeParedes />} />
        <Route path="/gerenciador-de-elevacoes" element={<GerenciadorDeElevacoes />} />
        <Route path="/niveis-pisos-vigas" element={<NiveisPisosVigas />} />
      </Routes>
    </HashRouter>
  );
}

export default App;