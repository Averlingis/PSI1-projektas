import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// In production the API serves the built client, so both share one address and
// the client calls relative URLs like /api/... . In development the client runs
// on the Vite dev server (port 5173), so these proxies forward the same relative
// URLs to the API and the client code does not change between the two setups.
const apiTarget = "http://localhost:5158";

export default defineConfig({
  plugins: [react()],
  server: {
    proxy: {
      "/api": apiTarget,
      "/hubs": { target: apiTarget, ws: true },
    },
  },
});
