import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { BrowserRouter, Route, Routes } from "react-router-dom";
import CaseloadPage from "./pages/CaseloadPage.jsx";
import ClaimPage from "./pages/ClaimPage.jsx";
import "./index.css";

createRoot(document.getElementById("root")).render(
  <StrictMode>
    <BrowserRouter>
      <Routes>
        <Route path="/" element={<CaseloadPage />} />
        <Route path="/claims/:id" element={<ClaimPage />} />
      </Routes>
    </BrowserRouter>
  </StrictMode>
);
