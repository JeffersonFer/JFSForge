import { HashRouter, Routes, Route } from "react-router-dom";
import { Renumerador } from "./pages/Renumerador/Renumerador";
import { AplicadorDeTags } from "./pages/AplicadorDeTags/AplicadorDeTags";
import { ConfiguracoesPrimeiraFiada } from "./pages/ConfiguracoesPrimeiraFiada/ConfiguracoesPrimeiraFiada";

function App() {
  return (
    <HashRouter>
      <Routes>
        <Route path="/renumerador" element={<Renumerador />} />
        <Route path="/aplicador-de-tags" element={<AplicadorDeTags />} />
        <Route path="/configuracoes-primeira-fiada" element={<ConfiguracoesPrimeiraFiada />} />
      </Routes>
    </HashRouter>
  );
}

export default App;