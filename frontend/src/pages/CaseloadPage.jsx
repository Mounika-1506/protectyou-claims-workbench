import { useEffect, useState } from "react";
import { useNavigate, useSearchParams } from "react-router-dom";
import { useApi } from "../useApi.js";
import { Badge, ErrorBanner } from "../components.jsx";
import { PRIORITIES, STATUSES, humanize, money, slaLabel } from "../format.js";

function Tiles({ data }) {
  if (!data) return <div className="skeleton tall" />;
  const awaiting = data.byStatus.find((s) => s.status === "AwaitingDocuments")?.count ?? 0;
  return (
    <div className="strip">
      <div className="card">Open claims<strong>{data.openClaims}</strong></div>
      <div className="card">
        Outstanding exposure
        <div>{data.exposureByCurrency.map((e) => <b key={e.currency}>{money(e.outstandingExposure, e.currency)}</b>)}</div>
      </div>
      <div className={data.overdueClaims ? "card danger" : "card"}>Past SLA<strong>{data.overdueClaims}</strong></div>
      <div className="card">Awaiting documents<strong>{awaiting}</strong></div>
    </div>
  );
}

export default function CaseloadPage() {
  // Filters live in the URL, so a view can be bookmarked.
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const [search, setSearch] = useState(params.get("search") ?? "");
  const [showFilters, setShowFilters] = useState(false);

  const query = new URLSearchParams(params);
  query.set("pageSize", "10");
  const list = useApi(`/api/claims?${query}`);
  const summary = useApi("/api/dashboard/summary");
  const adjusters = useApi("/api/adjusters");
  const { data } = list;

  function setParam(name, value) {
    setParams((old) => {
      const next = new URLSearchParams(old);
      value ? next.set(name, value) : next.delete(name);
      if (name !== "page") next.delete("page");
      return next;
    });
  }

  useEffect(() => {
    if (search === (params.get("search") ?? "")) return;
    const timer = setTimeout(() => setParam("search", search), 300);
    return () => clearTimeout(timer);
  }, [search]);

  const refresh = () => { list.reload(); summary.reload(); };

  const select = (name, label, options) => (
    <select aria-label={label} value={params.get(name) ?? ""} onChange={(e) => setParam(name, e.target.value)}>
      <option value="">{label}</option>
      {options.map(([value, text]) => <option key={value} value={value}>{text}</option>)}
    </select>
  );

  const page = data?.page ?? 1;
  const pages = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1;

  return (
    <main>
      <header className="row between">
        <h1>Claims workbench</h1>
        <div className="row">
          <input type="search" aria-label="Search" placeholder="Search claim or claimant"
            value={search} onChange={(e) => setSearch(e.target.value)} />
          <button aria-expanded={showFilters} onClick={() => setShowFilters(!showFilters)}>Filter</button>
          <button onClick={refresh}>{list.loading ? "Refreshing..." : "Refresh"}</button><span className="muted">{list.updatedAt && `Updated ${list.updatedAt.toLocaleTimeString()}`}</span>
        </div>
      </header>
      {showFilters && (
        <div className="row">
          {select("status", "All statuses", STATUSES.map((s) => [s, humanize(s)]))}
          {select("priority", "All priorities", PRIORITIES.map((p) => [p, p]))}
          {select("adjusterId", "All adjusters", (adjusters.data ?? []).map((a) => [a.id, a.name]))}
          {select("sort", "Triage order", [["Sla", "Soonest SLA"], ["Exposure", "Highest exposure"], ["Reported", "Oldest reported"]])}
          <button onClick={() => { setSearch(""); setParams({}); }}>Clear</button>
        </div>
      )}
      {summary.error && !summary.data ? <ErrorBanner message={`Summary unavailable. ${summary.error.message}`} onRetry={summary.reload} /> : <Tiles data={summary.data} />}
      {list.error && <ErrorBanner message={list.error.message + (data ? " Showing older data." : "")} onRetry={refresh} />}
      {!data && list.loading && <div className="skeleton tall" />}
      {data && data.items.length === 0 && <p className="muted">No claims match.</p>}
      {data && data.items.length > 0 && (
        <div className="scroll">
          <table>
            <thead>
              <tr>{["Claim", "Claimant", "Type", "Status", "Priority", "Exposure", "Due"].map((h) => <th key={h}>{h}</th>)}</tr>
            </thead>
            <tbody>
              {data.items.map((c) => (
                <tr key={c.id} onClick={() => navigate(`/claims/${c.id}`)}>
                  <td><button className="linklike">{c.claimNumber}</button></td>
                  <td>{c.claimantName}</td>
                  <td>{c.type}</td>
                  <td><Badge kind="status" value={c.status} /></td>
                  <td><Badge kind="priority" value={c.priority} /></td>
                  <td>{c.outstandingExposure > 0 ? money(c.outstandingExposure, c.currency) : "–"}</td>
                  <td className={c.isOverdue ? "bad" : ""}>{slaLabel(c.slaDueDate, c.isOverdue, c.status)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {data && (
        <nav className="row">
          <button disabled={page <= 1} onClick={() => setParam("page", String(page - 1))}>Previous</button>
          <span>Page {page} of {pages} ({data.totalCount} claims)</span>
          <button disabled={page >= pages} onClick={() => setParam("page", String(page + 1))}>Next</button>
        </nav>
      )}
    </main>
  );
}


