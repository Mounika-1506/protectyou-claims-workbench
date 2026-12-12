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

  const back = <Link to="/">Back to caseload</Link>;
  if (!claim) {
    return <main>{back}{error ? <ErrorBanner message={error.message} onRetry={reload} /> : <div className="skeleton tall" />}</main>;
  }

  return (
    <main>
      {back}
      <header className="row">
        <h1>{claim.claimNumber}</h1>
        <Badge kind="status" value={claim.status} />
        <Badge kind="priority" value={claim.priority} />
        <span className={claim.isOverdue ? "bad" : "muted"}>{slaLabel(claim.slaDueDate, claim.isOverdue, claim.status)}</span>
      </header>
      {problem && (
        <ErrorBanner message={problem.status === 409
          ? "Someone else updated this claim. The latest version is now loaded, so check it and try again."
          : problem.message} />
      )}
      {error && <ErrorBanner message={`${error.message} Showing older data.`} onRetry={reload} />}
      <div className="row">
        {claim.allowedTransitions.map((s) => (
          <button key={s} disabled={busy} onClick={() => changeStatus(s)}>Move to {humanize(s)}</button>
        ))}
      </div>

      <div className="grid">
        <section className="card">
          <h2>Summary</h2>
          <p>{claim.description}</p>
          <p>Reserve {money(claim.reserveAmount, claim.currency)}, paid {money(claim.paidAmount, claim.currency)}</p>
          <p><b>Outstanding {money(claim.outstandingExposure, claim.currency)}</b></p>
          <p>{claim.claimant.name}, {claim.claimant.phone}, {claim.claimant.email}</p>
          <p>Policy {claim.policy.policyNumber} ({claim.type}, {humanize(claim.policy.market)}), limit {money(claim.policy.coverageLimit, claim.policy.currency)}</p>
          <p className="muted">Handled by {claim.adjuster.name}</p>
        </section>

        <section className="card">
          <h2>Timeline</h2>
          <form onSubmit={addNote} className="row">
            <input aria-label="Note" placeholder="Add a note" maxLength={2000} required value={note} onChange={(e) => setNote(e.target.value)} />
            <button disabled={busy || !note.trim()}>Add note</button>
          </form>
          <ul>
            {claim.events.map((ev) => (
              <li key={ev.id}>{ev.text}<div className="muted">{ev.actorName}, {when(ev.createdAt)}</div></li>
            ))}
          </ul>
        </section>

        <section className="card">
          <h2>Documents</h2>
          <input type="file" aria-label="Upload document" accept=".pdf,.png,.jpg,.jpeg,.docx" disabled={busy} onChange={upload} />
          {claim.documents.length === 0 && <p className="muted">No documents yet.</p>}
          <ul>
            {claim.documents.map((d) => (
              <li key={d.id}><a href={`${BASE}${url}/documents/${d.id}`}>{d.fileName}</a></li>
            ))}
          </ul>
        </section>

        <section className="card">
          <h2>Repairer messages</h2>
          <form onSubmit={sendMessage} className="stack">
            <input aria-label="Repairer" placeholder="Repairer name" maxLength={100} required
              value={message.repairerName} onChange={(e) => setMessage({ ...message, repairerName: e.target.value })} />
            <textarea aria-label="Message" placeholder="Message" maxLength={4000} required
              value={message.body} onChange={(e) => setMessage({ ...message, body: e.target.value })} />
            <button disabled={busy}>Send message</button>
          </form>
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
        </section>
      </div>
    </main>
  );
}
