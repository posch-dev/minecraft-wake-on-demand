import { StrictMode } from "react";
import { createRoot } from "react-dom/client";

import { App } from "./App";
import { trackViewport } from "./lib/viewport";
import "./index.css";

trackViewport();

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <App />
  </StrictMode>,
);
