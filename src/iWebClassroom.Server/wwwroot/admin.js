const translations = {
  "pt-PT": {
    kicker: "ADMINISTRAÇÃO LOCAL", teacherConsole: "Consola do professor", language: "Idioma", localServer: "Servidor local", localManagement: "Gestão desta instalação",
    adminAccess: "Ligar à gestão central", adminHelp: "Use as credenciais técnicas criadas no portal quando este servidor foi registado. O token, a licença e as definições serão obtidos automaticamente.", adminLogin: "Administração da escola", adminLoginHelp: "Entre com o email e a palavra-passe de um administrador da escola registado na gestão central.", adminEmail: "Email do administrador",
    adminToken: "Token administrativo", enter: "Entrar", connectAndEnter: "Ligar e entrar", connecting: "A ligar e sincronizar…", recoveryAccess: "Acesso local de recuperação",
    recoveryHelp: "Utilize apenas quando não for possível contactar a cloud.", cloud: "CLOUD", cloudSync: "Sincronização central",
    syncUsername: "Utilizador do servidor", syncPassword: "Palavra-passe", connect: "Ligar à cloud",
    syncNow: "Sincronizar agora", disconnect: "Remover ligação", settingsKicker: "DEFINIÇÕES",
    serverSettings: "Configuração sincronizada", settingsHelp: "As alterações são aplicadas localmente e enviadas para a gestão central.",
    requireHttps: "HTTPS obrigatório", lessonDuration: "Duração predefinida da aula (minutos)", frameSize: "Tamanho máximo do frame (bytes)",
    frameInterval: "Intervalo mínimo entre frames (ms)", allowedApps: "Aplicações permitidas (um identificador por linha)",
    updates: "Atualizações automáticas", updateInterval: "Intervalo de atualização (horas)", manifestUrl: "URL do manifesto",
    thumbprint: "Impressão digital Authenticode", saveSettings: "Guardar e sincronizar", yes: "Sim", no: "Não",
    enabled: "Ativas", disabled: "Desativadas", disconnected: "Desligado", connected: "Ligado", synchronized: "Sincronizado",
    conflict: "Conflito resolvido", error: "Erro", school: "Escola", serverId: "Servidor", instance: "Instância",
    revision: "Revisão", lastSync: "Última sincronização", never: "Nunca", cloudUrl: "Endereço cloud",
    credentialsRequired: "Introduza as credenciais técnicas criadas no portal central.", connectedTo: "Ligado à gestão central.",
    loginFailed: "A sessão administrativa terminou. Inicie sessão novamente.", connectionSaved: "Ligação à cloud concluída.", syncComplete: "Sincronização concluída.",
    settingsSaved: "Definições guardadas e sincronizadas.", disconnectedOk: "Ligação à cloud removida.",
    confirmDisconnect: "Remover deste servidor a ligação e o token da cloud?", requestFailed: "Não foi possível concluir o pedido.",
    licenseKicker: "LICENÇA", licenseTitle: "Licença atribuída pela gestão central", licenseUnavailable: "Não disponível",
    plan: "Plano", maxDevices: "Máximo de dispositivos", maxClassrooms: "Máximo de salas", leaseExpires: "Licença local válida até",
    offlineGrace: "Tolerância offline até", licenseReceived: "Recebida em", active: "Ativa", missing: "Em falta", suspended: "Suspensa", payment_overdue: "Pagamento em atraso", paymentDue: "Prazo de pagamento", paymentContact: "Contactar parceiro",
    invalid_credentials: "O utilizador ou a palavra-passe do servidor não estão corretos.", inactive_server: "Este servidor ou a escola não estão ativos no portal.",
    instance_mismatch: "Estas credenciais continuam associadas a outra instalação. No portal central, abra este servidor, escolha «Permitir nova instalação» e tente novamente.", cloud_unavailable: "Não foi possível contactar a gestão central.",
    cloud_request_failed: "A gestão central recusou o pedido.", cloud_configuration_error: "A ligação à gestão central não está corretamente configurada.", invalid_admin_credentials: "O email ou a palavra-passe do administrador não estão corretos.", server_not_connected: "Este servidor ainda não está ligado à gestão central.",
    monitoringKicker: "ESTADO", serverMonitoring: "Estado do servidor em tempo real", monitoringHelp: "Atualização automática a cada três segundos.", cpuUsage: "Processador do servidor", memoryUsage: "Memória RAM", agentActivity: "Agentes", serverProcess: "Processo do servidor", processCpu: "Processo: {value}% · {cores} processadores lógicos", processMemory: "Processo: {value}", agentsOnline: "{online} online / {total} registados", activeLessons: "{count} aulas ativas", uptime: "Ativo há {value}", threads: "{count} threads", updatedNow: "Agora"
  },
  en: {
    kicker: "LOCAL ADMINISTRATION", teacherConsole: "Teacher console", language: "Language", localServer: "Local server", localManagement: "Manage this installation",
    adminAccess: "Connect to central management", adminHelp: "Use the technical credentials created in the portal when this server was registered. The token, license and settings will be retrieved automatically.", adminLogin: "School administration", adminLoginHelp: "Sign in with the email and password of a school administrator registered in central management.", adminEmail: "Administrator email",
    adminToken: "Administrative token", enter: "Sign in", connectAndEnter: "Connect and sign in", connecting: "Connecting and synchronizing…", recoveryAccess: "Local recovery access",
    recoveryHelp: "Use only when the cloud cannot be reached.", cloud: "CLOUD", cloudSync: "Central synchronization",
    syncUsername: "Server username", syncPassword: "Password", connect: "Connect to cloud",
    syncNow: "Synchronize now", disconnect: "Remove connection", settingsKicker: "SETTINGS",
    serverSettings: "Synchronized configuration", settingsHelp: "Changes are applied locally and sent to central management.",
    requireHttps: "Require HTTPS", lessonDuration: "Default lesson duration (minutes)", frameSize: "Maximum frame size (bytes)",
    frameInterval: "Minimum frame interval (ms)", allowedApps: "Allowed applications (one identifier per line)",
    updates: "Automatic updates", updateInterval: "Update interval (hours)", manifestUrl: "Manifest URL",
    thumbprint: "Authenticode signer thumbprint", saveSettings: "Save and synchronize", yes: "Yes", no: "No",
    enabled: "Enabled", disabled: "Disabled", disconnected: "Disconnected", connected: "Connected", synchronized: "Synchronized",
    conflict: "Conflict resolved", error: "Error", school: "School", serverId: "Server", instance: "Instance",
    revision: "Revision", lastSync: "Last synchronization", never: "Never", cloudUrl: "Cloud address",
    credentialsRequired: "Enter the technical credentials created in the central portal.", connectedTo: "Connected to central management.",
    loginFailed: "The administrative session has ended. Sign in again.", connectionSaved: "Cloud connection completed.", syncComplete: "Synchronization completed.",
    settingsSaved: "Settings saved and synchronized.", disconnectedOk: "Cloud connection removed.",
    confirmDisconnect: "Remove the cloud connection and token from this server?", requestFailed: "The request could not be completed.",
    licenseKicker: "LICENSE", licenseTitle: "License assigned by central management", licenseUnavailable: "Not available",
    plan: "Plan", maxDevices: "Maximum devices", maxClassrooms: "Maximum classrooms", leaseExpires: "Local license valid until",
    offlineGrace: "Offline grace until", licenseReceived: "Received at", active: "Active", missing: "Missing", suspended: "Suspended", payment_overdue: "Payment overdue", paymentDue: "Payment deadline", paymentContact: "Contact partner",
    invalid_credentials: "The server username or password is incorrect.", inactive_server: "This server or school is not active in the portal.",
    instance_mismatch: "These credentials are still linked to another installation. In the central portal, open this server, choose “Allow new installation”, and try again.", cloud_unavailable: "Central management could not be reached.",
    cloud_request_failed: "Central management rejected the request.", cloud_configuration_error: "The central management connection is not configured correctly.", invalid_admin_credentials: "The administrator email or password is incorrect.", server_not_connected: "This server is not yet connected to central management.",
    monitoringKicker: "STATUS", serverMonitoring: "Real-time server status", monitoringHelp: "Updates automatically every three seconds.", cpuUsage: "Server processor", memoryUsage: "RAM", agentActivity: "Agents", serverProcess: "Server process", processCpu: "Process: {value}% · {cores} logical processors", processMemory: "Process: {value}", agentsOnline: "{online} online / {total} registered", activeLessons: "{count} active lessons", uptime: "Up for {value}", threads: "{count} threads", updatedNow: "Now"
  },
  es: {
    kicker: "ADMINISTRACIÓN LOCAL", teacherConsole: "Consola del profesor", language: "Idioma", localServer: "Servidor local", localManagement: "Gestión de esta instalación",
    adminAccess: "Conectar con la gestión central", adminHelp: "Utilice las credenciales técnicas creadas en el portal al registrar este servidor. El token, la licencia y la configuración se obtendrán automáticamente.", adminLogin: "Administración del centro", adminLoginHelp: "Acceda con el correo y la contraseña de un administrador del centro registrado en la gestión central.", adminEmail: "Correo del administrador",
    adminToken: "Token administrativo", enter: "Entrar", connectAndEnter: "Conectar y entrar", connecting: "Conectando y sincronizando…", recoveryAccess: "Acceso local de recuperación",
    recoveryHelp: "Utilícelo solo cuando no sea posible contactar con la nube.", cloud: "CLOUD", cloudSync: "Sincronización central",
    syncUsername: "Usuario del servidor", syncPassword: "Contraseña", connect: "Conectar a la nube",
    syncNow: "Sincronizar ahora", disconnect: "Eliminar conexión", settingsKicker: "CONFIGURACIÓN",
    serverSettings: "Configuración sincronizada", settingsHelp: "Los cambios se aplican localmente y se envían a la gestión central.",
    requireHttps: "HTTPS obligatorio", lessonDuration: "Duración predeterminada de la clase (minutos)", frameSize: "Tamaño máximo del frame (bytes)",
    frameInterval: "Intervalo mínimo entre frames (ms)", allowedApps: "Aplicaciones permitidas (un identificador por línea)",
    updates: "Actualizaciones automáticas", updateInterval: "Intervalo de actualización (horas)", manifestUrl: "URL del manifiesto",
    thumbprint: "Huella digital Authenticode", saveSettings: "Guardar y sincronizar", yes: "Sí", no: "No",
    enabled: "Activas", disabled: "Desactivadas", disconnected: "Desconectado", connected: "Conectado", synchronized: "Sincronizado",
    conflict: "Conflicto resuelto", error: "Error", school: "Escuela", serverId: "Servidor", instance: "Instancia",
    revision: "Revisión", lastSync: "Última sincronización", never: "Nunca", cloudUrl: "Dirección cloud",
    credentialsRequired: "Introduzca las credenciales técnicas creadas en el portal central.", connectedTo: "Conectado a la gestión central.",
    loginFailed: "La sesión administrativa ha finalizado. Vuelva a iniciar sesión.", connectionSaved: "Conexión a la nube completada.", syncComplete: "Sincronización completada.",
    settingsSaved: "Configuración guardada y sincronizada.", disconnectedOk: "Conexión a la nube eliminada.",
    confirmDisconnect: "¿Eliminar de este servidor la conexión y el token de la nube?", requestFailed: "No se pudo completar la solicitud.",
    licenseKicker: "LICENCIA", licenseTitle: "Licencia asignada por la gestión central", licenseUnavailable: "No disponible",
    plan: "Plan", maxDevices: "Máximo de dispositivos", maxClassrooms: "Máximo de aulas", leaseExpires: "Licencia local válida hasta",
    offlineGrace: "Tolerancia sin conexión hasta", licenseReceived: "Recibida el", active: "Activa", missing: "Ausente", suspended: "Suspendida", payment_overdue: "Pago atrasado", paymentDue: "Plazo de pago", paymentContact: "Contactar con el socio",
    invalid_credentials: "El usuario o la contraseña del servidor no son correctos.", inactive_server: "Este servidor o centro no están activos en el portal.",
    instance_mismatch: "Estas credenciales siguen asociadas a otra instalación. En el portal central, abra este servidor, elija «Permitir nueva instalación» y vuelva a intentarlo.", cloud_unavailable: "No se pudo contactar con la gestión central.",
    cloud_request_failed: "La gestión central rechazó la solicitud.", cloud_configuration_error: "La conexión con la gestión central no está configurada correctamente.", invalid_admin_credentials: "El correo o la contraseña del administrador no son correctos.", server_not_connected: "Este servidor todavía no está conectado con la gestión central.",
    monitoringKicker: "ESTADO", serverMonitoring: "Estado del servidor en tiempo real", monitoringHelp: "Actualización automática cada tres segundos.", cpuUsage: "Procesador del servidor", memoryUsage: "Memoria RAM", agentActivity: "Agentes", serverProcess: "Proceso del servidor", processCpu: "Proceso: {value}% · {cores} procesadores lógicos", processMemory: "Proceso: {value}", agentsOnline: "{online} conectados / {total} registrados", activeLessons: "{count} clases activas", uptime: "Activo durante {value}", threads: "{count} hilos", updatedNow: "Ahora"
  }
};

const languageSelect = document.querySelector("#language");
const authPanel = document.querySelector("#auth-panel");
const workspace = document.querySelector("#admin-workspace");
const toast = document.querySelector("#toast");
const storedLanguage = localStorage.getItem("iwebclassroom-language");
const detectedLanguage = navigator.language?.toLowerCase().startsWith("es") ? "es" : navigator.language?.toLowerCase().startsWith("en") ? "en" : "pt-PT";
let language = storedLanguage || detectedLanguage;
let adminSession = sessionStorage.getItem("iwebclassroom-admin-session") || "";
let recoveryToken = sessionStorage.getItem("iwebclassroom-admin-recovery-token") || "";
let currentModel = null;
let currentMetrics = null;

function t(key, values = {}) {
  let value = translations[language]?.[key] || translations["pt-PT"][key] || key;
  Object.entries(values).forEach(([name, replacement]) => { value = value.replace(`{${name}}`, replacement); });
  return value;
}

function applyLanguage() {
  document.documentElement.lang = language;
  document.querySelectorAll("[data-i18n]").forEach(element => { element.textContent = t(element.dataset.i18n); });
  document.querySelectorAll("[data-i18n-placeholder]").forEach(element => { element.placeholder = t(element.dataset.i18nPlaceholder); });
  languageSelect.value = language;
  if (currentModel) render(currentModel);
  if (currentMetrics) renderMetrics(currentMetrics);
}

async function applyInstallerLanguage() {
  if (storedLanguage) return;
  try {
    const response = await fetch("/api/v1/localization");
    if (!response.ok) return;
    const preference = await response.json();
    if (["pt-PT", "en", "es"].includes(preference.language)) {
      language = preference.language;
      applyLanguage();
    }
  } catch { /* The browser language remains the fallback. */ }
}

function notify(message) {
  toast.textContent = message;
  toast.classList.add("visible");
  window.clearTimeout(notify.timer);
  notify.timer = window.setTimeout(() => toast.classList.remove("visible"), 3500);
}

async function api(path, options = {}) {
  const authenticationHeader = adminSession
    ? { "X-Admin-Session": adminSession }
    : recoveryToken ? { "X-Admin-Token": recoveryToken } : {};
  const response = await fetch(path, {
    ...options,
    headers: { "Content-Type": "application/json", ...authenticationHeader, ...(options.headers || {}) }
  });
  const body = await response.json().catch(() => ({}));
  if (response.status === 401) {
    sessionStorage.removeItem("iwebclassroom-admin-session");
    sessionStorage.removeItem("iwebclassroom-admin-recovery-token");
    adminSession = "";
    recoveryToken = "";
    workspace.hidden = true;
    authPanel.hidden = false;
    throw new Error(t("loginFailed"));
  }
  if (!response.ok) throw new Error(body.error || body.detail || t("requestFailed"));
  return body;
}

function statusLabel(status) { return t(status) || status; }

function render(model) {
  currentModel = model;
  const configuration = model.configuration;
  const cloud = model.cloud;
  document.querySelector("#require-https").value = String(configuration.security.require_https);
  document.querySelector("#lesson-duration").value = configuration.classroom.default_lesson_duration_minutes;
  document.querySelector("#frame-size").value = configuration.classroom.maximum_frame_bytes;
  document.querySelector("#frame-interval").value = configuration.classroom.minimum_frame_interval_milliseconds;
  document.querySelector("#allowed-apps").value = configuration.classroom.allowed_application_ids.join("\n");
  document.querySelector("#update-enabled").value = String(configuration.update.enabled);
  document.querySelector("#update-interval").value = configuration.update.check_interval_hours;
  document.querySelector("#manifest-url").value = configuration.update.manifest_url;
  document.querySelector("#signer-thumbprint").value = configuration.update.signer_thumbprint;

  const badge = document.querySelector("#cloud-badge");
  badge.textContent = statusLabel(cloud.status);
  badge.className = `status-pill ${cloud.connected ? "success" : cloud.status === "error" ? "failure" : ""}`;
  const rows = [
    [t("school"), cloud.schoolName || "—"], [t("serverId"), cloud.serverId || "—"],
    [t("instance"), cloud.instanceUid], [t("revision"), cloud.configurationRevision],
    [t("lastSync"), cloud.lastSyncUtc ? new Date(cloud.lastSyncUtc).toLocaleString(language) : t("never")],
    [t("cloudUrl"), cloud.cloudUrl]
  ];
  document.querySelector("#cloud-details").innerHTML = rows.map(([label, value]) =>
    `<div><span>${escapeHtml(label)}</span><strong>${escapeHtml(String(value))}</strong></div>`).join("") +
    (cloud.lastError ? `<p class="error-message">${escapeHtml(cloud.lastError)}</p>` : "");
  document.querySelector("#cloud-connect-form").hidden = cloud.connected;
  document.querySelector("#sync-now").hidden = !cloud.connected;
  document.querySelector("#disconnect-cloud").hidden = !cloud.connected;

  const licenseState = model.license || {};
  const licensePayload = licenseState.license?.payload;
  const licenseStatus = licensePayload?.status || "missing";
  const licenseBadge = document.querySelector("#license-badge");
  licenseBadge.textContent = t(licenseStatus) || licenseStatus;
  licenseBadge.className = `status-pill ${licenseStatus === "active" ? "success" : "failure"}`;
  const licenseRows = licensePayload ? [
    [t("plan"), licensePayload.plan || "—"],
    [t("maxDevices"), licensePayload.limits?.max_devices ?? "—"],
    [t("maxClassrooms"), licensePayload.limits?.max_classrooms ?? "—"],
    [t("leaseExpires"), formatDate(licensePayload.lease_expires_at)],
    [t("offlineGrace"), formatDate(licensePayload.offline_grace_until)],
    [t("licenseReceived"), formatDate(licenseState.receivedAtUtc)],
    ...(licensePayload.payment ? [
      [t("paymentDue"), formatDate(licensePayload.payment.due_at)],
      [t("paymentContact"), [licensePayload.payment.contact_name, licensePayload.payment.contact_email].filter(Boolean).join(" · ") || "—"]
    ] : [])
  ] : [[t("licenseUnavailable"), "—"]];
  document.querySelector("#license-details").innerHTML = licenseRows.map(([label, value]) =>
    `<div><span>${escapeHtml(label)}</span><strong>${escapeHtml(String(value))}</strong></div>`).join("");
}

function formatDate(value) {
  return value ? new Date(value).toLocaleString(language) : "—";
}

function formatBytes(value) {
  const bytes = Number(value || 0);
  if (bytes >= 1073741824) return `${(bytes / 1073741824).toFixed(1)} GB`;
  if (bytes >= 1048576) return `${(bytes / 1048576).toFixed(1)} MB`;
  return `${Math.round(bytes / 1024)} KB`;
}

function formatDuration(seconds) {
  const total = Math.max(0, Number(seconds || 0));
  const days = Math.floor(total / 86400);
  const hours = Math.floor((total % 86400) / 3600);
  const minutes = Math.floor((total % 3600) / 60);
  return days ? `${days}d ${hours}h` : hours ? `${hours}h ${minutes}m` : `${minutes}m`;
}

function renderMetrics(metrics) {
  currentMetrics = metrics;
  document.querySelector("#metric-cpu").textContent = `${metrics.cpuPercent.toFixed(1)}%`;
  document.querySelector("#metric-cpu-progress").value = metrics.cpuPercent;
  document.querySelector("#metric-process-cpu").textContent = t("processCpu", { value: metrics.processCpuPercent.toFixed(1), cores: metrics.logicalProcessors });
  document.querySelector("#metric-memory").textContent = `${formatBytes(metrics.memoryUsedBytes)} / ${formatBytes(metrics.memoryTotalBytes)}`;
  document.querySelector("#metric-memory-progress").value = metrics.memoryPercent;
  document.querySelector("#metric-process-memory").textContent = t("processMemory", { value: formatBytes(metrics.processWorkingSetBytes) });
  document.querySelector("#metric-agents").textContent = t("agentsOnline", { online: metrics.onlineAgents, total: metrics.totalAgents });
  document.querySelector("#metric-lessons").textContent = t("activeLessons", { count: metrics.activeLessons });
  document.querySelector("#metric-uptime").textContent = t("uptime", { value: formatDuration(metrics.uptimeSeconds) });
  document.querySelector("#metric-threads").textContent = t("threads", { count: metrics.processThreads });
  document.querySelector("#metrics-updated").textContent = t("updatedNow");
}

async function loadMetrics() {
  if (workspace.hidden || (!adminSession && !recoveryToken)) return;
  renderMetrics(await api("/api/v1/admin/metrics"));
}

function escapeHtml(value) {
  const element = document.createElement("span");
  element.textContent = value;
  return element.innerHTML;
}

async function load() {
  const model = await api("/api/v1/settings");
  authPanel.hidden = true;
  workspace.hidden = false;
  render(model);
  await loadMetrics();
}

document.querySelector("#auth-form").addEventListener("submit", async event => {
  event.preventDefault();
  const submitButton = event.currentTarget.querySelector("button[type='submit']");
  submitButton.disabled = true;
  submitButton.textContent = t("connecting");
  try {
    const response = await fetch("/api/v1/admin/login", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        email: document.querySelector("#login-email").value.trim(),
        password: document.querySelector("#login-password").value
      })
    });
    const model = await response.json().catch(() => ({}));
    if (!response.ok) {
      const localizedError = model.code ? translations[language]?.[model.code] : null;
      throw new Error(localizedError || model.error || model.detail || t("requestFailed"));
    }
    adminSession = model.sessionToken;
    recoveryToken = "";
    sessionStorage.setItem("iwebclassroom-admin-session", adminSession);
    sessionStorage.removeItem("iwebclassroom-admin-recovery-token");
    document.querySelector("#login-password").value = "";
    authPanel.hidden = true;
    workspace.hidden = false;
    render(model);
    notify(t("connectedTo"));
  } catch (error) { notify(error.message); }
  finally {
    submitButton.disabled = false;
    submitButton.textContent = t("enter");
  }
});

document.querySelector("#pairing-form").addEventListener("submit", async event => {
  event.preventDefault();
  const submitButton = event.currentTarget.querySelector("button[type='submit']");
  submitButton.disabled = true;
  submitButton.textContent = t("connecting");
  try {
    const response = await fetch("/api/v1/admin/cloud-login", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        username: document.querySelector("#pairing-username").value.trim(),
        password: document.querySelector("#pairing-password").value
      })
    });
    const model = await response.json().catch(() => ({}));
    if (!response.ok) {
      const localizedError = model.code ? translations[language]?.[model.code] : null;
      throw new Error(localizedError || model.error || model.detail || t("requestFailed"));
    }
    adminSession = model.sessionToken;
    recoveryToken = "";
    sessionStorage.setItem("iwebclassroom-admin-session", adminSession);
    sessionStorage.removeItem("iwebclassroom-admin-recovery-token");
    document.querySelector("#pairing-password").value = "";
    authPanel.hidden = true;
    workspace.hidden = false;
    render(model);
    notify(t("connectionSaved"));
  } catch (error) { notify(error.message); }
  finally {
    submitButton.disabled = false;
    submitButton.textContent = t("connectAndEnter");
  }
});

async function loadBootstrapStatus() {
  try {
    const response = await fetch("/api/v1/admin/bootstrap-status");
    if (!response.ok) return;
    const status = await response.json();
    document.querySelectorAll("[data-server-version]").forEach(element => element.textContent = status.version);
    const connected = Boolean(status.connected);
    document.querySelector("#auth-form").hidden = !connected;
    document.querySelector("#pairing-form").hidden = connected;
    document.querySelector("#admin-access-title").dataset.i18n = connected ? "adminLogin" : "adminAccess";
    document.querySelector("#admin-access-help").dataset.i18n = connected ? "adminLoginHelp" : "adminHelp";
    applyLanguage();
  } catch { /* The recovery form remains available. */ }
}

document.querySelector("#recovery-form").addEventListener("submit", async event => {
  event.preventDefault();
  recoveryToken = document.querySelector("#admin-token").value;
  adminSession = "";
  try {
    await load();
    sessionStorage.setItem("iwebclassroom-admin-recovery-token", recoveryToken);
    sessionStorage.removeItem("iwebclassroom-admin-session");
    document.querySelector("#admin-token").value = "";
  } catch (error) { notify(error.message); }
});

document.querySelector("#cloud-connect-form").addEventListener("submit", async event => {
  event.preventDefault();
  try {
    await api("/api/v1/cloud/connect", { method: "POST", body: JSON.stringify({
      username: document.querySelector("#sync-username").value,
      password: document.querySelector("#sync-password").value
    }) });
    document.querySelector("#sync-password").value = "";
    await load();
    notify(t("connectionSaved"));
  } catch (error) { notify(error.message); }
});

document.querySelector("#sync-now").addEventListener("click", async () => {
  try { await api("/api/v1/cloud/sync", { method: "POST" }); await load(); notify(t("syncComplete")); }
  catch (error) { notify(error.message); }
});

document.querySelector("#disconnect-cloud").addEventListener("click", async () => {
  if (!window.confirm(t("confirmDisconnect"))) return;
  try { await api("/api/v1/cloud/connection", { method: "DELETE" }); await load(); notify(t("disconnectedOk")); }
  catch (error) { notify(error.message); }
});

document.querySelector("#settings-form").addEventListener("submit", async event => {
  event.preventDefault();
  const allowed = document.querySelector("#allowed-apps").value.split(/\r?\n|,/).map(value => value.trim()).filter(Boolean);
  const settings = {
    security: { require_https: document.querySelector("#require-https").value === "true" },
    classroom: {
      maximum_frame_bytes: Number(document.querySelector("#frame-size").value),
      minimum_frame_interval_milliseconds: Number(document.querySelector("#frame-interval").value),
      default_lesson_duration_minutes: Number(document.querySelector("#lesson-duration").value),
      allowed_application_ids: allowed
    },
    update: {
      enabled: document.querySelector("#update-enabled").value === "true",
      manifest_url: document.querySelector("#manifest-url").value.trim(),
      signer_thumbprint: document.querySelector("#signer-thumbprint").value.trim(),
      check_interval_hours: Number(document.querySelector("#update-interval").value)
    }
  };
  try {
    const model = await api("/api/v1/settings", { method: "PUT", body: JSON.stringify(settings) });
    render(model);
    notify(t("settingsSaved"));
  } catch (error) { notify(error.message); }
});

languageSelect.addEventListener("change", () => {
  language = languageSelect.value;
  localStorage.setItem("iwebclassroom-language", language);
  applyLanguage();
});

applyLanguage();
void applyInstallerLanguage();
void loadBootstrapStatus();
if (adminSession || recoveryToken) load().catch(error => notify(error.message));
window.setInterval(() => loadMetrics().catch(() => {}), 3000);
