import { HashRouter, Routes, Route } from "react-router-dom";
import { Renumerador } from "./pages/Renumerador/Renumerador";
import { QuantitativoPilaretes } from "./pages/QuantitativoPilaretes/QuantitativoPilaretes";
import { AplicadorDeTags } from "./pages/AplicadorDeTags/AplicadorDeTags";
import { ConfiguracoesPrimeiraFiada } from "./pages/ConfiguracoesPrimeiraFiada/ConfiguracoesPrimeiraFiada";
import { CompletarFiadas } from "./pages/CompletarFiadas/CompletarFiadas";
import { Acompanhar } from "./pages/Acompanhar/Acompanhar";
import { ArmadorDeParedes } from "./pages/ArmadorDeParedes/ArmadorDeParedes";

function App() {
  return (
    <HashRouter>
      <Routes>
        <Route path="/renumerador" element={<Renumerador />} />
        <Route path="/quantitativo-pilaretes" element={<QuantitativoPilaretes />} />
        <Route path="/aplicador-de-tags" element={<AplicadorDeTags />} />
        <Route path="/configuracoes-primeira-fiada" element={<ConfiguracoesPrimeiraFiada />} />
        <Route path="/completar-fiadas" element={<CompletarFiadas />} />
        <Route path="/acompanhar" element={<Acompanhar />} />
        <Route path="/armador-de-paredes" element={<ArmadorDeParedes />} />
      </Routes>
    </HashRouter>
  );
}

export default App;