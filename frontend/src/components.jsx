import { humanize } from "./format.js";

export const Badge = ({ value, kind }) => <span className={`badge ${kind}-${value}`}>{humanize(value)}</span>;

export function ErrorBanner({ message, onRetry }) {
  return (
    <div className="banner" role="alert">
      <span>{message}</span>
      {onRetry && <button onClick={onRetry}>Retry</button>}
    </div>
  );
}
