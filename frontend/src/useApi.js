import { useCallback, useEffect, useState } from "react";
import { request } from "./api.js";

// Loads data from the API. Keeps the last good data on screen while refreshing or after an error.
export function useApi(path) {
  const [state, setState] = useState({ data: null, error: null, loading: true, updatedAt: null });
  const [version, setVersion] = useState(0);
  const reload = useCallback(() => setVersion((v) => v + 1), []);
  const setData = useCallback((change) => setState((s) => ({ ...s, data: change(s.data) })), []);

  useEffect(() => {
    const controller = new AbortController(); // cancels the old request so a slow reply cannot win
    setState((s) => ({ ...s, loading: true }));
    request(path, { signal: controller.signal })
      .then((data) => setState({ data, error: null, loading: false, updatedAt: new Date() }))
      .catch((error) => {
        if (!controller.signal.aborted) setState((s) => ({ ...s, error, loading: false }));
      });
    return () => controller.abort();
  }, [path, version]);

  useEffect(() => {
    window.addEventListener("focus", reload); // refresh stale data when the adjuster returns
    return () => window.removeEventListener("focus", reload);
  }, [reload]);

  return { ...state, reload, setData };
}
