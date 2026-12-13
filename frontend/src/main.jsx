import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { BrowserRouter, Link, Route, Routes } from "react-router-dom";
import CaseloadPage from "./pages/CaseloadPage.jsx";
import ClaimPage from "./pages/ClaimPage.jsx";
import "./index.css";

createRoot(document.getElementById("root")).render(
  <StrictMode>
    <BrowserRouter>
      <header className="appbar">
        <Link to="/">ProtectYou Insurance</Link>
        <span>Claims Workbench</span>
      </header>
      <Routes>
        <Route path="/" element={<CaseloadPage />} />
        <Route path="/claims/:id" element={<ClaimPage />} />
      </Routes>
      <footer className="appfoot">&copy; 2026 ProtectYou Insurance. Assessment project with sample data.</footer>
    </BrowserRouter>
  </StrictMode>
);
