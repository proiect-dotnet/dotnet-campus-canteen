import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// Proxy-ul trimite /api către API-ul .NET, deci browserul vede o singură origine
// și backend-ul nu are nevoie de CORS.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      "/api": { target: "http://localhost:5119", changeOrigin: true },
    },
  },
});
