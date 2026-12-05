import { serve } from "bun";
import index from "./index.html";

const API_ORIGIN = "http://localhost:5107"; // <-- replace with your actual API's address/port

const server = serve({
  routes: {
    "/api/*": async (req) => {
      const url = new URL(req.url);
      const target = API_ORIGIN + url.pathname + url.search;

      const response = await fetch(target, {
        method: req.method,
        headers: req.headers,
        body: req.method === "GET" || req.method === "HEAD" ? undefined : await req.arrayBuffer(),
      });

      return new Response(response.body, {
        status: response.status,
        headers: response.headers,
      });
    },

    // Serve index.html for all unmatched routes.
    "/*": index,
  },

  development: process.env.NODE_ENV !== "production" && {
    hmr: true,
    console: true,
  },
});

console.log(`🚀 Server running at ${server.url}`);