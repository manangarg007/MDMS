import axios from "axios";

const baseURL = import.meta.env.VITE_API_BASE_URL || "http://localhost:3000";

/**
 * Shared Axios instance configured with the API base URL.
 * Feature services should import this client instead of calling Axios in JSX.
 */
export const http = axios.create({
  baseURL,
  timeout: 10000,
  headers: {
    "Content-Type": "application/json",
  },
});

// Phase 1 is a read-only demo. Block mutations at the shared transport layer
// so a future UI handler cannot accidentally persist data to JSON Server.
http.interceptors.request.use((config) => {
  const method = (config.method ?? 'get').toLowerCase();
  if (!['get', 'head', 'options'].includes(method)) {
    return Promise.reject(new Error('Phase 1 is read-only. Changes are not saved.'));
  }
  return config;
});

export default http;
