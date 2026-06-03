import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// Proxy API + SignalR hubs to the ASP.NET Core backend during development.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      "/api": { target: "http://localhost:5080", changeOrigin: true },
      "/hubs": { target: "http://localhost:5080", changeOrigin: true, ws: true },
    },
  },
});
