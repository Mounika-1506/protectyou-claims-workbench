import { fireEvent, render, screen } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { vi } from "vitest";
import ClaimPage from "./ClaimPage.jsx";
import { slaLabel } from "../format.js";

const claim = {
  claimNumber: "CLM-1", status: "UnderReview", priority: "High", type: "Motor", version: "abc",
  slaDueDate: "2030-01-01T00:00:00", isOverdue: false, description: "Bumper damage", currency: "GBP",
  reserveAmount: 100, paidAmount: 0, outstandingExposure: 100, allowedTransitions: ["Approved"],
  claimant: { name: "Ann" }, adjuster: { name: "Sam" },
  policy: { policyNumber: "P1", market: "UnitedKingdom", coverageLimit: 500, currency: "GBP" },
  events: [], documents: [], repairerMessages: [],
};
const reply = (body, status = 200) => Promise.resolve(new Response(JSON.stringify(body), { status }));

afterEach(() => vi.unstubAllGlobals());

test("offers only valid moves, and rolls back with a warning on 409", async () => {
  const fetchMock = vi.fn((url, options) => (options.method === "PATCH" ? reply({}, 409) : reply(claim)));
  vi.stubGlobal("fetch", fetchMock);
  render(
    <MemoryRouter initialEntries={["/claims/1"]}>
      <Routes><Route path="/claims/:id" element={<ClaimPage />} /></Routes>
    </MemoryRouter>
  );

  fireEvent.click(await screen.findByRole("button", { name: "Move to Approved" }));

  expect(await screen.findByRole("alert")).toHaveTextContent("Someone else updated this claim");
  expect(document.querySelector('[aria-current="step"]')).toHaveTextContent("Under Review");
  expect(screen.queryByRole("button", { name: "Move to Rejected" })).not.toBeInTheDocument();
  const patch = fetchMock.mock.calls.find(([, o]) => o.method === "PATCH");
  expect(patch[1].headers["If-Match"]).toBe('"abc"');
});

test("SLA label shows overdue, due and finished claims", () => {
  const now = Date.parse("2026-01-10T00:00:00Z");
  expect(slaLabel("2026-01-08T00:00:00", true, "New", now)).toBe("Overdue 2d");
  expect(slaLabel("2026-01-10T05:00:00", false, "New", now)).toBe("Due in 5h");
  expect(slaLabel("2026-01-08T00:00:00", false, "Closed", now)).toBe("–");
});
