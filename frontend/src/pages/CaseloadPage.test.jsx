import { render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { vi } from "vitest";
import CaseloadPage from "./CaseloadPage.jsx";

const reply = (body, status = 200) => Promise.resolve(new Response(JSON.stringify(body), { status }));
const row = {
  id: 1, claimNumber: "CLM-1", claimantName: "Ann", type: "Motor", status: "New", priority: "High",
  outstandingExposure: 0, currency: "GBP", slaDueDate: "2030-01-01T00:00:00", isOverdue: false,
};

function show(items, summary, summaryStatus) {
  vi.stubGlobal("fetch", vi.fn((url) => {
    if (url.includes("/dashboard")) return reply(summary, summaryStatus);
    if (url.includes("/adjusters")) return reply([]);
    return reply({ items, page: 1, pageSize: 25, totalCount: items.length });
  }));
  render(<MemoryRouter><CaseloadPage /></MemoryRouter>);
}

afterEach(() => vi.unstubAllGlobals());

test("still lists claims and explains the problem when the summary fails", async () => {
  show([row], { detail: "Database down" }, 500);
  expect(await screen.findByText("CLM-1")).toBeInTheDocument();
  expect(await screen.findByRole("alert")).toHaveTextContent("Database down");
});

test("shows an empty state when no claims match", async () => {
  show([], { openClaims: 0, overdueClaims: 0, byStatus: [], exposureByCurrency: [] }, 200);
  expect(await screen.findByText("No claims match.")).toBeInTheDocument();
});
