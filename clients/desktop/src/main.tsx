import React from "react";
import ReactDOM from "react-dom/client";
import App from "@/app/app";
import { tauriPlatform } from "@/platform/tauri";
import { createServices, ServicesProvider } from "@/services/services";
import "@/styles/index.css";

const services = await createServices(tauriPlatform);

ReactDOM.createRoot(document.getElementById("root") as HTMLElement).render(
  <React.StrictMode>
    <ServicesProvider services={services}>
      <App />
    </ServicesProvider>
  </React.StrictMode>,
);
