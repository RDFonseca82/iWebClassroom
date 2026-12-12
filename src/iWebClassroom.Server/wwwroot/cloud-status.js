const fields = Object.fromEntries(["service","version","hostname","certificate","central","heartbeat"].map(id => [id, document.getElementById(id)]));
const state = (element, text, ok) => { element.textContent = text; element.classList.toggle("ok", ok === true); element.classList.toggle("bad", ok === false); };
async function refresh() {
  state(fields.service, "A verificar…"); state(fields.certificate, "A verificar…"); state(fields.central, "A verificar…");
  try {
    const response = await fetch("/health", {cache:"no-store"});
    if (!response.ok) throw new Error(String(response.status));
    const health = await response.json();
    state(fields.service, "Online", true); fields.version.textContent = health.version || "—"; fields.hostname.textContent = health.publicHostname || "—";
    state(fields.certificate, health.publicCertificate ? "Válido" : "Certificado local / pendente", health.publicCertificate === true);
    state(fields.central, health.centralManagementReachable ? "Ligada" : "Sem contacto", health.centralManagementReachable === true);
    fields.heartbeat.textContent = health.lastCentralContactUtc ? new Date(health.lastCentralContactUtc).toLocaleString() : "Nunca";
  } catch {
    state(fields.service, "Indisponível", false); state(fields.certificate, "Desconhecido", false); state(fields.central, "Desconhecido", false);
  }
}
document.getElementById("refresh").addEventListener("click", refresh);
refresh(); setInterval(refresh, 30000);
