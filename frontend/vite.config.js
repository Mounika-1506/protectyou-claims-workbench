import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

export default defineConfig({
  plugins: [react()],
  server: { port: 5173, strictPort: true }, // the API's CORS policy allows this port
  test: { environment: "jsdom", globals: true, setupFiles: "./src/setupTests.js" },
});
