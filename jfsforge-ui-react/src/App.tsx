import { HashRouter, Routes, Route } from "react-router-dom";
import { QuantitativoPilaretes } from "./pages/QuantitativoPilaretes/QuantitativoPilaretes";
import { AplicadorDeTags } from "./pages/AplicadorDeTags/AplicadorDeTags";
import { ConfiguracoesPrimeiraFiada } from "./pages/ConfiguracoesPrimeiraFiada/ConfiguracoesPrimeiraFiada";
import { CompletarFiadas } from "./pages/CompletarFiadas/CompletarFiadas";
import { Acompanhar } from "./pages/Acompanhar/Acompanhar";
import { ArmadorDeParedes } from "./pages/ArmadorDeParedes/ArmadorDeParedes";
import { GerenciadorDeElevacoes } from "./pages/GerenciadorDeElevacoes/GerenciadorDeElevacoes";

function App() {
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
      </Routes>
    </HashRouter>
  );
}

export default App;