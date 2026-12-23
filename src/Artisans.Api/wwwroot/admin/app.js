"use strict";

const TOKEN_KEY = "artisans_admin_token";
const $ = (sel) => document.querySelector(sel);
const el = (html) => { const t = document.createElement("template"); t.innerHTML = html.trim(); return t.content.firstElementChild; };
const esc = (s) => String(s ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
let token = localStorage.getItem(TOKEN_KEY) || null;

document.getElementById("year").textContent = new Date().getFullYear();

async function api(path, { method = "GET", body = null, auth = true, raw = false } = {}) {
  const headers = {};
  if (body && !(body instanceof FormData)) headers["Content-Type"] = "application/json";
  if (auth && token) headers["Authorization"] = "Bearer " + token;
  const res = await fetch(path, { method, headers, body: body && !(body instanceof FormData) ? JSON.stringify(body) : body });
  if (res.status === 401) { signOut(); throw new Error("Your session has expired. Please sign in again."); }
  if (raw) { if (!res.ok) throw new Error("Request failed."); return res; }
  const data = res.status === 204 ? null : await res.json().catch(() => null);
  if (!res.ok) throw new Error((data && data.error) || "Something went wrong.");
  return data;
}

function toast(message, kind = "ok") {
  const t = $("#toast");
  t.textContent = message; t.className = "toast " + kind;
  setTimeout(() => t.classList.add("hidden"), 2600);
}

/* ---------------------------------------------------------------- Auth */
const loginMsg = $("#login-msg");

$("#send-code").addEventListener("click", async () => {
  const phone = $("#phone").value.trim();
  if (!phone) return setLoginMsg("Enter your phone number.", "error");
  try {
    const r = await api("/api/auth/request-otp", { method: "POST", auth: false, body: { phone, role: "customer", acceptPrivacyPolicy: true } });
    $("#verify-step").classList.remove("hidden");
    setLoginMsg(r.devCode ? `Development code: ${esc(r.devCode)}` : "Code sent to your phone.", "ok");
  } catch (e) { setLoginMsg(e.message, "error"); }
});

$("#verify-code").addEventListener("click", async () => {
  const phone = $("#phone").value.trim();
  const code = $("#code").value.trim();
  try {
    const r = await api("/api/auth/verify-otp", { method: "POST", auth: false, body: { phone, code } });
    if (r.role !== "Admin") return setLoginMsg("This console is for administrators only.", "error");
    token = r.token; localStorage.setItem(TOKEN_KEY, token);
    enterConsole(r.name || r.phone);
  } catch (e) { setLoginMsg(e.message, "error"); }
});

function setLoginMsg(msg, kind) { loginMsg.textContent = msg; loginMsg.className = "msg " + kind; }
function signOut() { token = null; localStorage.removeItem(TOKEN_KEY); $("#console").classList.add("hidden"); $("#login").classList.remove("hidden"); }
$("#logout").addEventListener("click", signOut);

function enterConsole(who) {
  $("#login").classList.add("hidden");
  $("#console").classList.remove("hidden");
  $("#who").textContent = who;
  switchView("verifications");
  refreshBadges();
  startingGuide(who);
}

/* ---------------------------------------------------------------- Starting guide (Masked Group) */
// Shown once per administrator on this device, after signing in. The Guide button reopens it.
let guideFor = null;
function startingGuide(who, force = false) {
  guideFor = who;
  const tab = (v) => `.tab[data-view="${v}"]`;
  import("./masked-guide.js").then((m) => m.startGuide({ id: `artisans-admin:${who}`, accent: "#ffc24b", onAccent: "#1a140f", force, steps: [
    { title: `Welcome, ${who}`, body: "This console keeps the Artisans marketplace trustworthy: you check who artisans are, deal with reports, and keep the catalogue in order." },
    { title: "Verifications", body: "Artisans waiting for approval. Check each ID document before approving. The badge counts what is waiting.", target: tab("verifications") },
    { title: "Artisans", body: "Everyone listed on the marketplace, with their verification status.", target: tab("artisans") },
    { title: "Reports", body: "Problems customers have reported. The badge counts open reports.", target: tab("reports") },
    { title: "Metrics", body: "How the marketplace is doing at a glance.", target: tab("metrics") },
    { title: "Catalog", body: "The trades customers can search for.", target: tab("catalog") },
    { title: "Come back any time", body: "This button opens the guide again. Sign out is next to it.", target: "[data-guide-replay]" },
  ] })).catch(() => {});
}
document.addEventListener("click", (e) => { if (e.target.closest && e.target.closest("[data-guide-replay]") && guideFor) startingGuide(guideFor, true); });

/* ---------------------------------------------------------------- Tabs */
document.querySelectorAll(".tab").forEach((tab) =>
  tab.addEventListener("click", () => switchView(tab.dataset.view)));

const loaders = {
  verifications: loadVerifications,
  artisans: loadArtisans,
  reports: loadReports,
  metrics: loadMetrics,
  catalog: loadCatalog
};

function switchView(name) {
  document.querySelectorAll(".tab").forEach((t) => t.classList.toggle("active", t.dataset.view === name));
  document.querySelectorAll(".view").forEach((v) => v.classList.add("hidden"));
  $("#view-" + name).classList.remove("hidden");
  loaders[name]();
}

async function refreshBadges() {
  try {
    const [pending, reports] = await Promise.all([
      api("/api/admin/verifications"),
      api("/api/admin/reports?status=Open")
    ]);
    setBadge("badge-verifications", pending.length);
    setBadge("badge-reports", reports.length);
  } catch { /* ignore */ }
}
function setBadge(id, n) { $("#" + id).textContent = n > 0 ? n : ""; }

/* ---------------------------------------------------------------- Verifications */
async function loadVerifications() {
  const host = $("#view-verifications");
  host.innerHTML = `<h2>Verification queue</h2><p class="lead">Review each submitted ID and approve or reject (SR-27).</p><div id="vq"></div>`;
  const vq = $("#vq");
  try {
    const items = await api("/api/admin/verifications");
    setBadge("badge-verifications", items.length);
    if (!items.length) { vq.innerHTML = `<div class="empty">Nothing waiting. Good work.</div>`; return; }
    items.forEach((a) => vq.appendChild(verificationCard(a)));
  } catch (e) { vq.innerHTML = `<div class="empty">${esc(e.message)}</div>`; }
}

function verificationCard(a) {
  const card = el(`<div class="card">
    <div class="card-head">
      <div>
        <h3>${esc(a.displayName)}</h3>
        <div class="kv"><span><b>${esc(a.trade)}</b></span><span>${esc(a.serviceArea)}</span>
          <span>${esc(a.yearsExperience)} yrs</span><span>${esc(a.phone)}</span></div>
      </div>
      <div class="row-actions">
        <button class="btn btn-ok btn-sm" data-act="approve">Approve</button>
      </div>
    </div>
    <div class="thumbs"></div>
    <div class="field" style="margin-top:14px">
      <label>Rejection reason (required to reject)</label>
      <input type="text" class="reason" placeholder="e.g. ID photo unreadable" />
    </div>
    <div class="row-actions"><button class="btn btn-danger btn-sm" data-act="reject">Reject</button></div>
  </div>`);

  const thumbs = card.querySelector(".thumbs");
  a.idDocumentIds.forEach((id, i) => {
    const b = el(`<div class="id-doc">ID ${i + 1}<br>view</div>`);
    b.addEventListener("click", () => viewIdDocument(id));
    thumbs.appendChild(b);
  });
  a.photos.forEach((p) => {
    const img = el(`<img src="${esc(p.previewUrl)}" alt="work photo" />`);
    img.addEventListener("click", () => openLightbox(p.url));
    thumbs.appendChild(img);
  });

  card.querySelector('[data-act="approve"]').addEventListener("click", async () => {
    await act(`/api/admin/artisans/${esc(a.artisanProfileId)}/approve`, {}, "Artisan approved.");
  });
  card.querySelector('[data-act="reject"]').addEventListener("click", async () => {
    const reason = card.querySelector(".reason").value.trim();
    if (!reason) return toast("Enter a reason to reject.", "error");
    await act(`/api/admin/artisans/${esc(a.artisanProfileId)}/reject`, { reason }, "Artisan rejected.");
  });
  return card;
}

async function act(path, body, okMsg) {
  try { await api(path, { method: "POST", body }); toast(okMsg); loadVerifications(); refreshBadges(); }
  catch (e) { toast(e.message, "error"); }
}

async function viewIdDocument(id) {
  try {
    const res = await api(`/api/admin/id-documents/${esc(id)}`, { raw: true });
    const url = URL.createObjectURL(await res.blob());
    openLightbox(url);
  } catch (e) { toast(e.message, "error"); }
}

/* ---------------------------------------------------------------- Artisans */
async function loadArtisans() {
  const host = $("#view-artisans");
  host.innerHTML = `<h2>Artisans</h2><p class="lead">Suspend or restore profiles and reviews (SR-28).</p>
    <div class="toolbar">
      <select id="status-filter">
        <option value="">All statuses</option>
        <option>Pending</option><option>Approved</option><option>Rejected</option>
        <option>Suspended</option><option>Unverified</option>
      </select>
    </div>
    <div class="card"><table><thead><tr>
      <th>Name</th><th>Trade</th><th>Phone</th><th>Status</th><th>Rating</th><th>Available</th><th></th>
    </tr></thead><tbody id="artisan-rows"></tbody></table></div>`;
  $("#status-filter").addEventListener("change", renderArtisanRows);
  renderArtisanRows();
}

async function renderArtisanRows() {
  const status = $("#status-filter").value;
  const rows = $("#artisan-rows");
  rows.innerHTML = "";
  try {
    const list = await api("/api/admin/artisans" + (status ? `?status=${esc(status)}` : ""));
    if (!list.length) { rows.innerHTML = `<tr><td colspan="7" class="muted">No artisans.</td></tr>`; return; }
    list.forEach((a) => {
      const canSuspend = a.status === "Approved";
      const canRestore = a.status === "Suspended";
      const canApprove = a.status === "Pending";
      const tr = el(`<tr>
        <td>${esc(a.displayName)}</td><td>${esc(a.trade)}</td><td>${esc(a.phone)}</td>
        <td><span class="pill ${esc(a.status)}">${esc(a.status)}</span></td>
        <td>${a.ratingCount ? `${esc(a.averageRating)} (${esc(a.ratingCount)})` : "—"}</td>
        <td>${a.isAvailable ? "Yes" : "No"}</td>
        <td class="row-actions">
          ${canApprove ? `<button class="btn btn-ok btn-sm" data-act="approve">Approve</button>` : ""}
          ${canSuspend ? `<button class="btn btn-danger btn-sm" data-act="suspend">Suspend</button>` : ""}
          ${canRestore ? `<button class="btn btn-ok btn-sm" data-act="restore">Restore</button>` : ""}
        </td></tr>`);
      const run = async (path, body, msg) => { try { await api(path, { method: "POST", body }); toast(msg); renderArtisanRows(); refreshBadges(); } catch (e) { toast(e.message, "error"); } };
      tr.querySelector('[data-act="approve"]')?.addEventListener("click", () => run(`/api/admin/artisans/${esc(a.id)}/approve`, {}, "Approved."));
      tr.querySelector('[data-act="restore"]')?.addEventListener("click", () => run(`/api/admin/artisans/${esc(a.id)}/restore`, {}, "Restored."));
      tr.querySelector('[data-act="suspend"]')?.addEventListener("click", () => {
        const reason = window.prompt("Reason for suspension (optional):") ?? "";
        run(`/api/admin/artisans/${esc(a.id)}/suspend`, { reason }, "Suspended.");
      });
      rows.appendChild(tr);
    });
  } catch (e) { rows.innerHTML = `<tr><td colspan="7" class="muted">${esc(e.message)}</td></tr>`; }
}

/* ---------------------------------------------------------------- Reports */
async function loadReports() {
  const host = $("#view-reports");
  host.innerHTML = `<h2>Reports</h2><p class="lead">Work through flagged artisans and reviews (SR-25).</p>
    <div class="toolbar">
      <select id="report-filter"><option value="Open">Open</option><option value="">All</option><option value="Resolved">Resolved</option></select>
    </div>
    <div class="card"><table><thead><tr>
      <th>Target</th><th>Reason</th><th>Reporter</th><th>Status</th><th>When</th><th></th>
    </tr></thead><tbody id="report-rows"></tbody></table></div>`;
  $("#report-filter").addEventListener("change", renderReportRows);
  renderReportRows();
}

async function renderReportRows() {
  const status = $("#report-filter").value;
  const rows = $("#report-rows");
  rows.innerHTML = "";
  try {
    const list = await api("/api/admin/reports" + (status ? `?status=${esc(status)}` : ""));
    if (!list.length) { rows.innerHTML = `<tr><td colspan="6" class="muted">No reports.</td></tr>`; return; }
    list.forEach((r) => {
      const tr = el(`<tr>
        <td>${esc(r.targetType)}<br><span class="muted" style="font-size:.72rem">${esc(r.targetId)}</span></td>
        <td>${esc(r.reason)}</td><td>${esc(r.reporterPhone)}</td>
        <td><span class="pill ${esc(r.status)}">${esc(r.status)}</span></td>
        <td>${new Date(r.createdAt).toLocaleDateString()}</td>
        <td>${r.status === "Open" ? `<button class="btn btn-ok btn-sm" data-act="resolve">Resolve</button>` : ""}</td></tr>`);
      tr.querySelector('[data-act="resolve"]')?.addEventListener("click", async () => {
        try { await api(`/api/admin/reports/${esc(r.id)}/resolve`, { method: "POST" }); toast("Resolved."); renderReportRows(); refreshBadges(); }
        catch (e) { toast(e.message, "error"); }
      });
      rows.appendChild(tr);
    });
  } catch (e) { rows.innerHTML = `<tr><td colspan="6" class="muted">${esc(e.message)}</td></tr>`; }
}

/* ---------------------------------------------------------------- Metrics */
async function loadMetrics() {
  const host = $("#view-metrics");
  const today = new Date().toISOString().slice(0, 10);
  const weekAgo = new Date(Date.now() - 7 * 864e5).toISOString().slice(0, 10);
  host.innerHTML = `<h2>Metrics</h2><p class="lead">Signups, searches, contacts and reviews over a date range (SR-29).</p>
    <div class="toolbar">
      <label class="muted">From <input type="date" id="m-from" value="${weekAgo}"></label>
      <label class="muted">To <input type="date" id="m-to" value="${today}"></label>
      <button class="btn btn-primary btn-sm" id="m-go">Apply</button>
    </div>
    <div class="metric-grid" id="metric-grid"></div>`;
  $("#m-go").addEventListener("click", renderMetrics);
  renderMetrics();
}

async function renderMetrics() {
  const from = new Date($("#m-from").value).toISOString();
  const to = new Date($("#m-to").value + "T23:59:59").toISOString();
  const grid = $("#metric-grid");
  try {
    const m = await api(`/api/admin/metrics?from=${encodeURIComponent(from)}&to=${encodeURIComponent(to)}`);
    const cells = [
      ["Signups", m.signups], ["Customers", m.customerSignups], ["Artisans", m.artisanSignups],
      ["Searches", m.searches], ["Contacts", m.contacts], ["Reviews", m.reviews],
      ["Approved (total)", m.approvedArtisans], ["Pending", m.pendingVerifications], ["Open reports", m.openReports]
    ];
    grid.innerHTML = "";
    cells.forEach(([lbl, num]) => grid.appendChild(el(`<div class="metric"><div class="num">${num}</div><div class="lbl">${lbl}</div></div>`)));
  } catch (e) { grid.innerHTML = `<div class="empty">${esc(e.message)}</div>`; }
}

/* ---------------------------------------------------------------- Catalog */
async function loadCatalog() {
  const host = $("#view-catalog");
  host.innerHTML = `<h2>Catalog</h2><p class="lead">Manage trades and service areas without a new release (SR-30).</p>
    <div class="card">
      <div class="card-head"><h3>Trades</h3></div>
      <div class="inline-form">
        <div class="field"><label>Name</label><input id="trade-name" placeholder="e.g. Tiler"></div>
        <button class="btn btn-primary" id="add-trade">Add trade</button>
      </div>
      <table style="margin-top:14px"><tbody id="trade-rows"></tbody></table>
    </div>
    <div class="card">
      <div class="card-head"><h3>Service areas</h3></div>
      <div class="inline-form">
        <div class="field"><label>Name</label><input id="area-name" placeholder="e.g. Teshie"></div>
        <div class="field"><label>Region</label><input id="area-region" placeholder="Greater Accra"></div>
        <div class="field"><label>Latitude</label><input id="area-lat" type="number" step="any" placeholder="5.60"></div>
        <div class="field"><label>Longitude</label><input id="area-lng" type="number" step="any" placeholder="-0.17"></div>
        <button class="btn btn-primary" id="add-area">Add area</button>
      </div>
      <table style="margin-top:14px"><tbody id="area-rows"></tbody></table>
    </div>`;

  $("#add-trade").addEventListener("click", async () => {
    const name = $("#trade-name").value.trim();
    if (!name) return toast("Enter a trade name.", "error");
    try { await api("/api/admin/trades", { method: "POST", body: { name, active: true } }); $("#trade-name").value = ""; toast("Trade added."); renderCatalog(); }
    catch (e) { toast(e.message, "error"); }
  });
  $("#add-area").addEventListener("click", async () => {
    const body = {
      name: $("#area-name").value.trim(), region: $("#area-region").value.trim(),
      latitude: parseFloat($("#area-lat").value), longitude: parseFloat($("#area-lng").value), active: true
    };
    if (!body.name || Number.isNaN(body.latitude) || Number.isNaN(body.longitude)) return toast("Fill in name and coordinates.", "error");
    try { await api("/api/admin/areas", { method: "POST", body }); toast("Area added."); renderCatalog(); }
    catch (e) { toast(e.message, "error"); }
  });
  renderCatalog();
}

async function renderCatalog() {
  try {
    const [trades, areas] = await Promise.all([api("/api/admin/trades"), api("/api/admin/areas")]);
    $("#trade-rows").innerHTML = trades.map((t) =>
      `<tr><td>${esc(t.name)}</td><td class="muted">${esc(t.slug)}</td><td><span class="pill ${t.active ? "Approved" : "Unverified"}">${t.active ? "Active" : "Hidden"}</span></td></tr>`).join("");
    $("#area-rows").innerHTML = areas.map((a) =>
      `<tr><td>${esc(a.name)}</td><td class="muted">${esc(a.region || "")}</td><td class="muted">${a.latitude.toFixed(3)}, ${a.longitude.toFixed(3)}</td><td><span class="pill ${a.active ? "Approved" : "Unverified"}">${a.active ? "Active" : "Hidden"}</span></td></tr>`).join("");
  } catch (e) { toast(e.message, "error"); }
}

/* ---------------------------------------------------------------- Lightbox */
function openLightbox(url) { $("#lightbox-img").src = url; $("#lightbox").classList.remove("hidden"); }
$("#lightbox-close").addEventListener("click", () => $("#lightbox").classList.add("hidden"));
$("#lightbox").addEventListener("click", (e) => { if (e.target.id === "lightbox") $("#lightbox").classList.add("hidden"); });

/* ---------------------------------------------------------------- Boot */
(async function boot() {
  if (!token) return;
  try {
    const me = await api("/api/auth/me");
    if (me.role === "Admin") enterConsole(me.name || me.phone);
    else signOut();
  } catch { signOut(); }
})();
