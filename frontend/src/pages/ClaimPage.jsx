import { useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import { useApi } from "../useApi.js";
import { BASE, request, sendJson } from "../api.js";
import { Badge, ErrorBanner } from "../components.jsx";
import { humanize, money, slaLabel, utc } from "../format.js";

const when = (value) => utc(value).toLocaleString();

export default function ClaimPage() {
  const { id } = useParams();
  return <Claim key={id} id={id} />; // fresh state for every claim
}

function Claim({ id }) {
  const [tab, setTab] = useState("status");
  const url = `/api/claims/${id}`;
  const { data: claim, error, reload, setData, updatedAt } = useApi(url);
  const [problem, setProblem] = useState(null);
  const [busy, setBusy] = useState(false);
  const [note, setNote] = useState("");
  const [message, setMessage] = useState({ repairerName: "", body: "" });

  // While a repairer message is pending, check again every 2 seconds.
  const pending = claim?.repairerMessages.some((m) => m.status === "Pending");
  useEffect(() => {
    if (!pending) return;
    const timer = setTimeout(reload, 2000);
    return () => clearTimeout(timer);
  }, [pending, updatedAt, error, reload]);

  // Runs a write, shows any failure, then reloads. Returns true on success.
  async function run(action) {
    setBusy(true);
    setProblem(null);
    try {
      await action();
      return true;
    } catch (e) {
      setProblem(e);
      return false;
    } finally {
      setBusy(false);
      reload();
    }
  }

  // Optimistic update: show the new status at once, roll back if the server refuses.
  const changeStatus = (status) => run(async () => {
    const before = claim;
    setData((c) => ({ ...c, status, allowedTransitions: [] }));
    try {
      await sendJson(`${url}/status`, "PATCH", { status }, { "If-Match": `"${before.version}"` });
    } catch (e) {
      setData(() => before);
      throw e;
    }
  });

  async function addNote(e) {
    e.preventDefault();
    if (await run(() => sendJson(`${url}/notes`, "POST", { text: note }))) setNote("");
  }

  async function sendMessage(e) {
    e.preventDefault();
    if (await run(() => sendJson(`${url}/repairer-messages`, "POST", message))) setMessage({ repairerName: "", body: "" });
  }

  async function upload(e) {
    const input = e.target;
    const form = new FormData();
    form.append("file", input.files[0]);
    await run(() => request(`${url}/documents`, { method: "POST", body: form }));
    input.value = "";
  }

  const back = <Link to="/" className="back">&larr; Back to caseload</Link>;
  if (!claim) {
    return <main>{back}{error ? <ErrorBanner message={error.message} onRetry={reload} /> : <div className="skeleton tall" />}</main>;
  }

  const path = claim.status === "Rejected" ? ["New", "UnderReview", "Rejected", "Closed"]
    : claim.status === "Closed" ? ["New", "UnderReview", "Closed"]
    : claim.status === "AwaitingDocuments" ? ["New", "UnderReview", "AwaitingDocuments", "Approved", "Settled", "Closed"]
    : ["New", "UnderReview", "Approved", "Settled", "Closed"];
  const latestNote = claim.events.find((e) => e.type === "Note");
  const tabs = [["status", "Update status"], ["document", "Attach document"], ["message", "Message repairer"]];

  return (
    <main>
      {back}
      <section className="card panel">
        <div className="row between">
          <h2>{claim.claimNumber} · {claim.claimant.name}</h2>
          <span className="muted">Policy {claim.policy.policyNumber} · {claim.description}</span>
        </div>
        <p className="muted">
          Reported {utc(claim.reportedDate).toLocaleDateString()} · {humanize(claim.policy.market)} · Handled by {claim.adjuster.name}
        </p>
        <p className="muted">
  {claim.claimant.phone} · {claim.claimant.email} · Policy limit {money(claim.policy.coverageLimit, claim.policy.currency)}
</p>
        <ol className="steps" aria-label="Claim progress">
          {path.map((s, i) => (
            <li key={s} className={i < path.indexOf(claim.status) ? "done" : ""} aria-current={s === claim.status ? "step" : undefined}>
              {humanize(s)}
            </li>
          ))}
        </ol>
        <p>
          Reserve {money(claim.reserveAmount, claim.currency)} · Paid {money(claim.paidAmount, claim.currency)} ·{" "}
          <b>Outstanding {money(claim.outstandingExposure, claim.currency)}</b>
        </p>

        {problem && (
          <ErrorBanner message={problem.status === 409
            ? "Someone else updated this claim. The latest version is now loaded, so check it and try again."
            : problem.message} />
        )}
        {error && <ErrorBanner message={`${error.message} Showing older data.`} onRetry={reload} />}

        <div className="row tabs">
          {tabs.map(([key, label]) => <button key={key} aria-pressed={tab === key} onClick={() => setTab(key)}>{label}</button>)}
        </div>
        {tab === "status" && (
          <div className="row">
            {claim.allowedTransitions.map((s) => (
              <button key={s} disabled={busy} onClick={() => changeStatus(s)}>Move to {humanize(s)}</button>
            ))}
            {claim.allowedTransitions.length === 0 && <span className="muted">No further status changes.</span>}
          </div>
        )}
        {tab === "document" && (
          <input type="file" aria-label="Upload document" accept=".pdf,.png,.jpg,.jpeg,.docx" disabled={busy} onChange={upload} />
        )}
        {tab === "message" && (
          <form onSubmit={sendMessage} className="stack">
            <input aria-label="Repairer" placeholder="Repairer name" maxLength={100} required
              value={message.repairerName} onChange={(e) => setMessage({ ...message, repairerName: e.target.value })} />
            <textarea aria-label="Message" placeholder="Message" maxLength={4000} required
              value={message.body} onChange={(e) => setMessage({ ...message, body: e.target.value })} />
            <button disabled={busy}>Send message</button>
          </form>
        )}

        <div className="grid">
          <div>
            <h2>Documents</h2>
            {claim.documents.length === 0 && <p className="muted">No documents yet.</p>}
            <ul>
              {claim.documents.map((d) => <li key={d.id}><a href={`${BASE}${url}/documents/${d.id}`}>{d.fileName}</a> <button disabled={busy} onClick={() => window.confirm(`Remove ${d.fileName}?`) && run(() => request(`${url}/documents/${d.id}`, { method: "DELETE" }))}>Remove</button></li>)}
            </ul>
            <h2>Repairer messages</h2>
            {claim.repairerMessages.length === 0 && <p className="muted">No messages yet.</p>}
            <ul>
              {claim.repairerMessages.map((m) => (
                <li key={m.id}>
                  <Badge kind="message" value={m.status} /> <b>{m.repairerName}</b>: {m.body}
                  {m.status === "Failed" && (
                    <div className="bad">
                      {m.lastError}{" "}
                      <button disabled={busy} onClick={() => run(() => request(`${url}/repairer-messages/${m.id}/retry`, { method: "POST" }))}>Send again</button>
                    </div>
                  )}
                </li>
              ))}
            </ul>
          </div>
          <div>
            <h2>Latest note</h2>
            <p>{latestNote?.text ?? "No notes yet."}</p>
            <form onSubmit={addNote} className="row">
              <input aria-label="Note" placeholder="Add a note" maxLength={2000} required value={note} onChange={(e) => setNote(e.target.value)} />
              <button disabled={busy || !note.trim()}>Add note</button>
            </form>
            <details>
              <summary>Full timeline ({claim.events.length})</summary>
              <ul>
                {claim.events.map((ev) => (
                  <li key={ev.id}>{ev.text}<div className="muted">{ev.actorName}, {when(ev.createdAt)}</div></li>
                ))}
              </ul>
            </details>
          </div>
        </div>
      </section>
    </main>
  );
}


