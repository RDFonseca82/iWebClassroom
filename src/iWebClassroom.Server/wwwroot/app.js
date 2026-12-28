const fixedConsole = location.search === "?embedded=agent&fixed=1" && Boolean(window.chrome?.webview);
const translations = {
  "pt-PT": {
    teacherConsole: "CONSOLA DO PROFESSOR", language: "Idioma", administration: "Administração", localServer: "Servidor local", checkingServer: "A verificar servidor…", schoolAccess: "Acesso do professor",
    tokenHelp: "Introduza o seu e-mail. Enviaremos um código único para confirmar este acesso.", teacherEmail: "E-mail do professor", sendCode: "Enviar código", accessCode: "Código de acesso", codeSent: "Se o e-mail estiver autorizado, receberá um código. Introduza-o abaixo.", changeEmail: "Usar outro e-mail", enter: "Entrar", logout: "Terminar sessão", confirmLogout: "Terminar a sessão neste computador?", sessionEnded: "A sessão do professor foi terminada.",
    classroom: "Sala", roomMode: "Tipo de sala", fixedRoom: "Sala fixa", temporaryRoom: "Sala temporária", roomName: "Nome da sala", roomNamePlaceholder: "Ex.: Matemática 9.º A", teacherWorkstation: "Computador usado pelo professor", duration: "Duração", startLesson: "Iniciar aula", endLesson: "Terminar aula", refresh: "Atualizar lista",
    devices: "DISPOSITIVOS", computers: "Computadores da sala", selectVisible: "Selecionar disponíveis", actions: "AÇÕES", classControls: "Controlos da aula",
    studentMessage: "Mensagem aos alunos", messagePlaceholder: "Escreva uma indicação breve…", sendMessage: "Enviar mensagem", openApplication: "Abrir aplicação", messagesTab: "Mensagem", applicationsTab: "Aplicações", documentsTab: "Ficheiros", documentsHelp: "Durante a aula, envie PDF ou Office aos alunos e receba os trabalhos deles aqui.", addDocument: "Enviar aos alunos", deleteDocument: "Apagar", downloadDocument: "Descarregar", documentDownloadFailed: "Não foi possível descarregar o documento.", materialsTitle: "Documentos para os alunos", submissionsTitle: "Documentos enviados pelos alunos", noMaterials: "Ainda não disponibilizou documentos aos alunos.", noSubmissions: "Os alunos ainda não enviaram documentos.", newSubmissions: "Existem documentos enviados pelos alunos para descarregar.", submissionsReceived: "Recebeu {count} novo(s) documento(s) dos alunos.", submittedBy: "Enviado por {name}", documentAdded: "Documento disponibilizado aos alunos.", documentDeleted: "Documento removido da aula.", invalidDocument: "Selecione um documento PDF ou Office até 100 MB.", screensMediaTab: "Ecrãs e multimédia", attentionHelp: "Bloqueie temporariamente os ecrãs para captar a atenção da turma.", applicationsHelp: "Abra uma aplicação nos computadores selecionados.",
    notepad: "Bloco de Notas", calculator: "Calculadora", teacherScreen: "Ecrã do professor", startMirroring: "Iniciar espelhamento", stopMirroring: "Parar espelhamento", attention: "Atenção", blackout: "Bloquear ecrãs", restoreScreens: "Repor ecrãs", monitor: "Monitor", recipients: "Destinatários", selectedComputers: "Computadores selecionados", allComputers: "Todos os computadores", studentScreen: "Ecrã do aluno", studentSource: "Aluno a apresentar", viewStudent: "Ver ecrã do aluno", shareStudent: "Partilhar ecrã do aluno", stopStudentShare: "Parar partilha do aluno", fullscreenMedia: "Imagem ou vídeo em ecrã inteiro", showMedia: "Mostrar ficheiro", stopMedia: "Parar apresentação", close: "Fechar", waitingScreen: "A aguardar imagem do aluno…",
    invalidCode: "O código é inválido ou expirou.", invalidEmail: "Introduza um endereço de e-mail válido.", accessUnavailable: "Não foi possível contactar a gestão central. Tente novamente dentro de instantes.", codeRequested: "Se o e-mail estiver autorizado, o código foi enviado.", tooManyRequests: "Foram feitos demasiados pedidos. Aguarde um minuto e tente novamente.", selectedOne: "selecionado", selectedMany: "selecionados", student: "Aluno", computer: "Computador", sharedComputer: "Partilhado", online: "online", offline: "offline", agentVersion: "Agente", waitingThumbnail: "A aguardar miniatura…",
    noRooms: "Ainda não existem salas configuradas.", noTeachers: "O administrador ainda não definiu um computador de professor para esta sala.", noSharedTeachers: "Não existem computadores partilhados online disponíveis.", noAgents: "Ainda não existem computadores de aluno nesta sala.",
    selectComputer: "Selecione pelo menos um computador online.", actionSent: "Ação enviada com sucesso.", writeMessage: "Escreva uma mensagem.", selectTeacher: "Selecione o computador que está a usar.",
    startFirst: "Inicie a aula para controlar os computadores desta sala.", lessonReady: "Sala pronta. Confirme o computador do professor e inicie a aula.",
    lessonActive: "Aula ativa em {room} · {online}/{total} computadores online · termina às {time}", lessonStarted: "A aula foi iniciada e os computadores foram associados automaticamente.",
    lessonEnded: "A aula terminou.", confirmEnd: "Terminar esta aula e desligar os computadores da sessão?", serverAvailable: "Servidor disponível", serverUnavailable: "Servidor indisponível", enterRoomName: "Indique um nome para a sala temporária.", temporaryPin: "Código da sala: {pin}", noLogin: "Sem sessão iniciada", teacherWelcome: "Sessão de {name}. Escolha uma sala fixa ou crie uma sala temporária.", lessonEnding: "A aula termina dentro de {minutes} minutos.", extendLesson: "Prolongar aula", extended: "A aula foi prolongada.", selectOneStudent: "Selecione apenas um aluno online.", selectMedia: "Selecione uma imagem ou vídeo até 100 MB.", mediaPreparing: "A preparar o envio…", mediaUploading: "A enviar para o servidor: {percent}%", mediaDistributing: "A distribuir: {displayed}/{total} apresentados · {downloading} a descarregar · {failed} falharam", mediaWaiting: "Sem progresso; o agente está a tentar novamente…", mediaComplete: "Ficheiro apresentado em {displayed} de {total} computadores.", mediaNoneDisplayed: "O ficheiro não foi apresentado em nenhum computador.", mediaCancelled: "O envio ou apresentação foi cancelado.", mediaUploadFailed: "Não foi possível enviar o ficheiro.", cancelTransfer: "Cancelar envio", displayLabel: "Monitor {number} · {width}×{height}", noApplications: "Sem aplicações configuradas"
  },
  en: {
    teacherConsole: "TEACHER CONSOLE", language: "Language", administration: "Administration", localServer: "Local server", checkingServer: "Checking server…", schoolAccess: "Teacher access",
    tokenHelp: "Enter your email address. We will send a unique code to confirm this access.", teacherEmail: "Teacher email", sendCode: "Send code", accessCode: "Access code", codeSent: "If the email is authorised, you will receive a code. Enter it below.", changeEmail: "Use another email", enter: "Sign in", logout: "Sign out", confirmLogout: "Sign out on this computer?", sessionEnded: "The teacher session has ended.",
    classroom: "Room", roomMode: "Room type", fixedRoom: "Fixed room", temporaryRoom: "Temporary room", roomName: "Room name", roomNamePlaceholder: "E.g. Mathematics 9A", teacherWorkstation: "Computer used by the teacher", duration: "Duration", startLesson: "Start lesson", endLesson: "End lesson", refresh: "Refresh list",
    devices: "DEVICES", computers: "Room computers", selectVisible: "Select available", actions: "ACTIONS", classControls: "Lesson controls",
    studentMessage: "Message to students", messagePlaceholder: "Write a short instruction…", sendMessage: "Send message", openApplication: "Open application", messagesTab: "Message", applicationsTab: "Applications", documentsTab: "Files", documentsHelp: "Send PDF or Office files and receive student work here during the lesson.", addDocument: "Send to students", deleteDocument: "Delete", downloadDocument: "Download", documentDownloadFailed: "The document could not be downloaded.", materialsTitle: "Documents for students", submissionsTitle: "Documents sent by students", noMaterials: "You have not shared documents with students yet.", noSubmissions: "Students have not sent any documents yet.", newSubmissions: "Students have sent documents ready to download.", submissionsReceived: "You received {count} new student document(s).", submittedBy: "Sent by {name}", documentAdded: "The document is now available to students.", documentDeleted: "The document was removed from the lesson.", invalidDocument: "Select a PDF or Office document up to 100 MB.", screensMediaTab: "Screens and media", attentionHelp: "Temporarily blank the screens to focus the class's attention.", applicationsHelp: "Open an application on the selected computers.",
    notepad: "Notepad", calculator: "Calculator", teacherScreen: "Teacher screen", startMirroring: "Start mirroring", stopMirroring: "Stop mirroring", attention: "Attention", blackout: "Blank screens", restoreScreens: "Restore screens", monitor: "Display", recipients: "Recipients", selectedComputers: "Selected computers", allComputers: "All computers", studentScreen: "Student screen", studentSource: "Student to present", viewStudent: "View student screen", shareStudent: "Share student screen", stopStudentShare: "Stop student sharing", fullscreenMedia: "Full-screen image or video", showMedia: "Show file", stopMedia: "Stop presentation", close: "Close", waitingScreen: "Waiting for the student screen…",
    invalidCode: "The code is invalid or has expired.", invalidEmail: "Enter a valid email address.", accessUnavailable: "Central management could not be reached. Please try again shortly.", codeRequested: "If the email is authorised, the code has been sent.", tooManyRequests: "Too many requests were made. Wait one minute and try again.", selectedOne: "selected", selectedMany: "selected", student: "Student", computer: "Computer", sharedComputer: "Shared", online: "online", offline: "offline", agentVersion: "Agent", waitingThumbnail: "Waiting for thumbnail…",
    noRooms: "There are no configured rooms yet.", noTeachers: "The administrator has not assigned a teacher computer to this room yet.", noSharedTeachers: "There are no online shared computers available.", noAgents: "There are no student computers in this room yet.",
    selectComputer: "Select at least one online computer.", actionSent: "Action sent successfully.", writeMessage: "Write a message.", selectTeacher: "Select the computer you are using.",
    startFirst: "Start the lesson to control the computers in this room.", lessonReady: "Room ready. Confirm the teacher computer and start the lesson.",
    lessonActive: "Lesson active in {room} · {online}/{total} computers online · ends at {time}", lessonStarted: "The lesson started and the computers were added automatically.",
    lessonEnded: "The lesson has ended.", confirmEnd: "End this lesson and disconnect its computers?", serverAvailable: "Server available", serverUnavailable: "Server unavailable", enterRoomName: "Enter a name for the temporary room.", temporaryPin: "Room code: {pin}", noLogin: "No signed-in user", teacherWelcome: "Session for {name}. Choose a fixed room or create a temporary room.", lessonEnding: "The lesson ends in {minutes} minutes.", extendLesson: "Extend lesson", extended: "The lesson was extended.", selectOneStudent: "Select exactly one online student.", selectMedia: "Select an image or video up to 100 MB.", mediaPreparing: "Preparing the upload…", mediaUploading: "Uploading to the server: {percent}%", mediaDistributing: "Distributing: {displayed}/{total} displayed · {downloading} downloading · {failed} failed", mediaWaiting: "No progress; the agent is retrying…", mediaComplete: "File displayed on {displayed} of {total} computers.", mediaNoneDisplayed: "The file was not displayed on any computer.", mediaCancelled: "The upload or presentation was cancelled.", mediaUploadFailed: "The file could not be uploaded.", cancelTransfer: "Cancel upload", displayLabel: "Display {number} · {width}×{height}", noApplications: "No applications configured"
  },
  es: {
    teacherConsole: "CONSOLA DEL PROFESOR", language: "Idioma", administration: "Administración", localServer: "Servidor local", checkingServer: "Comprobando servidor…", schoolAccess: "Acceso del profesor",
    tokenHelp: "Introduzca su correo electrónico. Enviaremos un código único para confirmar este acceso.", teacherEmail: "Correo del profesor", sendCode: "Enviar código", accessCode: "Código de acceso", codeSent: "Si el correo está autorizado, recibirá un código. Introdúzcalo abajo.", changeEmail: "Usar otro correo", enter: "Entrar", logout: "Cerrar sesión", confirmLogout: "¿Cerrar la sesión en este equipo?", sessionEnded: "La sesión del profesor ha finalizado.",
    classroom: "Aula", roomMode: "Tipo de aula", fixedRoom: "Aula fija", temporaryRoom: "Aula temporal", roomName: "Nombre del aula", roomNamePlaceholder: "Ej.: Matemáticas 9.º A", teacherWorkstation: "Equipo utilizado por el profesor", duration: "Duración", startLesson: "Iniciar clase", endLesson: "Terminar clase", refresh: "Actualizar lista",
    devices: "DISPOSITIVOS", computers: "Equipos del aula", selectVisible: "Seleccionar disponibles", actions: "ACCIONES", classControls: "Controles de la clase",
    studentMessage: "Mensaje a los alumnos", messagePlaceholder: "Escriba una indicación breve…", sendMessage: "Enviar mensaje", openApplication: "Abrir aplicación", messagesTab: "Mensaje", applicationsTab: "Aplicaciones", documentsTab: "Archivos", documentsHelp: "Envíe PDF u Office y reciba aquí los trabajos de los alumnos durante la clase.", addDocument: "Enviar a los alumnos", deleteDocument: "Eliminar", downloadDocument: "Descargar", documentDownloadFailed: "No se pudo descargar el documento.", materialsTitle: "Documentos para los alumnos", submissionsTitle: "Documentos enviados por los alumnos", noMaterials: "Todavía no ha compartido documentos con los alumnos.", noSubmissions: "Los alumnos todavía no han enviado documentos.", newSubmissions: "Hay documentos enviados por los alumnos listos para descargar.", submissionsReceived: "Ha recibido {count} documento(s) nuevo(s) de los alumnos.", submittedBy: "Enviado por {name}", documentAdded: "El documento ya está disponible para los alumnos.", documentDeleted: "El documento se eliminó de la clase.", invalidDocument: "Seleccione un documento PDF u Office de hasta 100 MB.", screensMediaTab: "Pantallas y multimedia", attentionHelp: "Bloquee temporalmente las pantallas para centrar la atención de la clase.", applicationsHelp: "Abra una aplicación en los equipos seleccionados.",
    notepad: "Bloc de notas", calculator: "Calculadora", teacherScreen: "Pantalla del profesor", startMirroring: "Iniciar duplicación", stopMirroring: "Detener duplicación", attention: "Atención", blackout: "Bloquear pantallas", restoreScreens: "Restaurar pantallas", monitor: "Monitor", recipients: "Destinatarios", selectedComputers: "Equipos seleccionados", allComputers: "Todos los equipos", studentScreen: "Pantalla del alumno", studentSource: "Alumno que va a presentar", viewStudent: "Ver pantalla del alumno", shareStudent: "Compartir pantalla del alumno", stopStudentShare: "Detener pantalla compartida", fullscreenMedia: "Imagen o vídeo a pantalla completa", showMedia: "Mostrar archivo", stopMedia: "Detener presentación", close: "Cerrar", waitingScreen: "Esperando la pantalla del alumno…",
    invalidCode: "El código no es válido o ha caducado.", invalidEmail: "Introduzca una dirección de correo válida.", accessUnavailable: "No se pudo contactar con la gestión central. Inténtelo de nuevo en unos instantes.", codeRequested: "Si el correo está autorizado, se ha enviado el código.", tooManyRequests: "Se han realizado demasiadas solicitudes. Espere un minuto e inténtelo de nuevo.", selectedOne: "seleccionado", selectedMany: "seleccionados", student: "Alumno", computer: "Equipo", sharedComputer: "Compartido", online: "conectado", offline: "desconectado", agentVersion: "Agente", waitingThumbnail: "Esperando miniatura…",
    noRooms: "Todavía no hay aulas configuradas.", noTeachers: "El administrador todavía no ha asignado un equipo de profesor a esta aula.", noSharedTeachers: "No hay equipos compartidos en línea disponibles.", noAgents: "Todavía no hay equipos de alumnos en esta aula.",
    selectComputer: "Seleccione al menos un equipo conectado.", actionSent: "Acción enviada correctamente.", writeMessage: "Escriba un mensaje.", selectTeacher: "Seleccione el equipo que está utilizando.",
    startFirst: "Inicie la clase para controlar los equipos de esta aula.", lessonReady: "Aula preparada. Confirme el equipo del profesor e inicie la clase.",
    lessonActive: "Clase activa en {room} · {online}/{total} equipos conectados · termina a las {time}", lessonStarted: "La clase se inició y los equipos se añadieron automáticamente.",
    lessonEnded: "La clase ha terminado.", confirmEnd: "¿Terminar esta clase y desconectar sus equipos?", serverAvailable: "Servidor disponible", serverUnavailable: "Servidor no disponible", enterRoomName: "Indique un nombre para el aula temporal.", temporaryPin: "Código del aula: {pin}", noLogin: "Sin sesión iniciada", teacherWelcome: "Sesión de {name}. Elija un aula fija o cree una sala temporal.", lessonEnding: "La clase termina dentro de {minutes} minutos.", extendLesson: "Ampliar clase", extended: "La clase se ha ampliado.", selectOneStudent: "Seleccione un único alumno conectado.", selectMedia: "Seleccione una imagen o vídeo de hasta 100 MB.", mediaPreparing: "Preparando el envío…", mediaUploading: "Enviando al servidor: {percent}%", mediaDistributing: "Distribuyendo: {displayed}/{total} mostrados · {downloading} descargando · {failed} fallaron", mediaWaiting: "Sin progreso; el agente está reintentando…", mediaComplete: "Archivo mostrado en {displayed} de {total} equipos.", mediaNoneDisplayed: "El archivo no se mostró en ningún equipo.", mediaCancelled: "El envío o la presentación se ha cancelado.", mediaUploadFailed: "No se pudo enviar el archivo.", cancelTransfer: "Cancelar envío", displayLabel: "Monitor {number} · {width}×{height}", noApplications: "Sin aplicaciones configuradas"
  }
};

const detectedLanguage = navigator.language?.toLowerCase().startsWith("es") ? "es" : navigator.language?.toLowerCase().startsWith("en") ? "en" : "pt-PT";
const storedLanguage = localStorage.getItem("language");
const state = {
  session: fixedConsole ? "" : sessionStorage.getItem("teacher-session") || "", teacher: null, agents: [], lessons: [], fixedRooms: [], applications: [], selected: new Set(), renderedLessonId: null, durationInitialized: false,
  language: storedLanguage || detectedLanguage, pendingEmail: "", screenAgentId: null, screenLessonId: null, screenTimer: null, screenObjectUrl: null,
  studentShareSource: null, studentShareTargets: [], studentShareLessonId: null,
  mediaUpload: null, mediaStatusTimer: null, mediaId: null, mediaLessonId: null, mediaTargets: [], activePresentation: null,
  thumbnailUrls: new Map(), lastThumbnailRefreshAt: 0, documents: [], documentsLessonId: null, knownSubmissionIds: new Set()
};
const elements = {
  authPanel: document.querySelector("#auth-panel"), workspace: document.querySelector("#workspace"), requestForm: document.querySelector("#access-request-form"), verifyForm: document.querySelector("#access-verify-form"),
  email: document.querySelector("#teacher-email"), code: document.querySelector("#teacher-code"), accessEmail: document.querySelector("#access-email"), agents: document.querySelector("#agents"), room: document.querySelector("#room"), roomMode: document.querySelector("#room-mode"), temporaryRoomName: document.querySelector("#temporary-room-name"), teacher: document.querySelector("#teacher"),
  duration: document.querySelector("#duration"), start: document.querySelector("#start-lesson"), end: document.querySelector("#end-lesson"),
  lessonStatus: document.querySelector("#lesson-status"), count: document.querySelector("#selection-count"), toast: document.querySelector("#toast"), attentionAudience: document.querySelector("#attention-audience"), shareMonitor: document.querySelector("#share-monitor"), shareAudience: document.querySelector("#share-audience"), studentSource: document.querySelector("#student-source"), studentShareAudience: document.querySelector("#student-share-audience"), mediaAudience: document.querySelector("#media-audience"), mediaFile: document.querySelector("#media-file"), mediaSend: document.querySelector("#media-send"), mediaTransfer: document.querySelector("#media-transfer"), mediaTransferStatus: document.querySelector("#media-transfer-status"), mediaProgress: document.querySelector("#media-progress"), mediaProgressDetail: document.querySelector("#media-progress-detail"), mediaCancel: document.querySelector("#media-cancel"), documentFile: document.querySelector("#document-file"), documentUpload: document.querySelector("#document-upload"), materials: document.querySelector("#lesson-materials"), submissions: document.querySelector("#student-submissions"), submissionAlert: document.querySelector("#submission-alert"), submissionBadge: document.querySelector("#submission-badge"), screenModal: document.querySelector("#student-screen-modal"), screenImage: document.querySelector("#student-screen-image"), screenWait: document.querySelector("#student-screen-wait")
};

function t(key, values = {}) {
  let value = translations[state.language]?.[key] || translations["pt-PT"][key] || key;
  Object.entries(values).forEach(([name, replacement]) => { value = value.replace(`{${name}}`, replacement); });
  return value;
}

function applyLanguage() {
  document.documentElement.lang = state.language;
  document.querySelector("#language").value = state.language;
  document.querySelectorAll("[data-i18n]").forEach(element => element.textContent = t(element.dataset.i18n));
  document.querySelectorAll("[data-i18n-placeholder]").forEach(element => element.placeholder = t(element.dataset.i18nPlaceholder));
  document.querySelectorAll("[data-i18n-aria-label]").forEach(element => element.setAttribute("aria-label", t(element.dataset.i18nAriaLabel)));
  if (state.agents.length) renderOverview(); else updateCount();
}

async function applyInstallerLanguage() {
  if (storedLanguage) return;
  try {
    const response = await fetch("/api/v1/localization");
    if (!response.ok) return;
    const preference = await response.json();
    if (["pt-PT", "en", "es"].includes(preference.language)) {
      state.language = preference.language;
      applyLanguage();
    }
  } catch { /* The browser language remains the fallback. */ }
}

async function api(path, options = {}) {
  const { keepAccessFlow = false, ...fetchOptions } = options;
  const response = await fetch(path, { ...fetchOptions, headers: { "Content-Type": "application/json", "Accept-Language": state.language, ...(state.session ? { "X-Teacher-Session": state.session } : {}), ...(fetchOptions.headers || {}) } });
  if (response.status === 401) { if (!keepAccessFlow) logout(); throw new Error(t("invalidCode")); }
  if (!response.ok) {
    const body = await response.text();
    let detail = body;
    try {
      const parsed = JSON.parse(body);
      if (parsed.code === "invalid_email") detail = t("invalidEmail");
      else if (parsed.code === "invalid_access_code") detail = t("invalidCode");
      else if (response.status === 429) detail = t("tooManyRequests");
      else if (parsed.code === "teacher_access_unavailable" || parsed.code === "mail_delivery_failed") detail = t("accessUnavailable");
      else detail = parsed.error || parsed.detail || parsed.message || body;
    } catch { /* plain response */ }
    throw new Error(detail || `Erro ${response.status}`);
  }
  return response.status === 204 ? null : response.json();
}

function toast(message) {
  elements.toast.textContent = message; elements.toast.classList.add("visible");
  window.setTimeout(() => elements.toast.classList.remove("visible"), 3400);
}

function logout() {
  if (state.screenTimer) window.clearTimeout(state.screenTimer);
  if (state.screenObjectUrl) URL.revokeObjectURL(state.screenObjectUrl);
  stopMediaStatusPolling();
  if (state.mediaUpload) state.mediaUpload.abort();
  state.mediaUpload = null; state.mediaId = null; state.mediaLessonId = null; state.mediaTargets = [];
  clearThumbnailUrls();
  state.documents = []; state.documentsLessonId = null; state.knownSubmissionIds.clear();
  state.screenAgentId = null; state.screenLessonId = null; state.screenTimer = null; state.screenObjectUrl = null;
  elements.screenImage.removeAttribute("src"); elements.screenModal.hidden = true;
  state.session = ""; state.teacher = null; state.pendingEmail = ""; sessionStorage.removeItem("teacher-session");
  elements.code.value = ""; elements.verifyForm.hidden = true; elements.requestForm.hidden = false;
  elements.authPanel.hidden = fixedConsole; elements.workspace.hidden = true;
}
function agentStatus(agent) {
  return t(agent.isOnline ? "online" : agent.machineOnline ? "noLogin" : "offline");
}
function currentLesson() {
  return elements.roomMode.value === "temporary"
    ? state.lessons.find(lesson => lesson.isTemporary && lesson.teacherId === state.teacher?.teacherId)
    : state.lessons.find(lesson => !lesson.isTemporary && lesson.roomId === elements.room.value);
}
function selectedIds() { return [...elements.agents.querySelectorAll("input:checked")].map(input => input.value); }
function escapeHtml(value) { const node = document.createElement("span"); node.textContent = value ?? ""; return node.innerHTML; }

async function loadOverview() {
  const overview = await api("/api/v1/teacher/overview");
  state.agents = overview.agents || [];
  state.lessons = overview.lessons || [];
  state.fixedRooms = overview.fixedRooms || [];
  state.applications = overview.applications || [];
  state.teacher = overview.teacher || state.teacher;
  if (!state.durationInitialized && overview.defaultLessonDurationMinutes) {
    const duration = String(overview.defaultLessonDurationMinutes);
    if (![...elements.duration.options].some(option => option.value === duration)) {
      elements.duration.add(new Option(`${duration} min`, duration));
    }
    elements.duration.value = duration;
    state.durationInitialized = true;
  }
  renderOverview();
}

function renderOverview() {
  const fixed = state.teacher?.teacherId?.startsWith("agent:") === true;
  const workstation = fixed ? state.agents.find(a => a.role === 1 && !a.isShared &&
    a.agentId.replaceAll("-", "").toLowerCase() === state.teacher.teacherId.slice(6)) : null;
  if (fixed) elements.roomMode.value = "fixed";
  elements.roomMode.disabled = fixed;
  elements.room.disabled = fixed;
  const previousRoom = elements.room.value;
  const roomMap = new Map(state.fixedRooms.map(room => [room.code, room.name]));
  state.agents.filter(agent => agent.isAssigned !== false && agent.role === 0 && !agent.isShared).forEach(agent => { if (!roomMap.has(agent.classroomId)) roomMap.set(agent.classroomId, agent.classroomId); });
  if (fixed) {
    const code = workstation?.classroomId;
    const label = state.fixedRooms.find(r => r.code.toLowerCase() === code?.toLowerCase())?.name;
    roomMap.clear();
    if (code) roomMap.set(code, label || code);
  }
  const rooms = [...roomMap.entries()].sort((a, b) => a[1].localeCompare(b[1]));
  elements.room.innerHTML = rooms.length ? rooms.map(([code, name]) => `<option value="${escapeHtml(code)}">${escapeHtml(name)}</option>`).join("") : `<option value="">${t("noRooms")}</option>`;
  elements.room.value = rooms.some(([code]) => code === previousRoom) ? previousRoom : (rooms[0]?.[0] || "");

  const temporary = elements.roomMode.value === "temporary";
  const previousTeacher = elements.teacher.value;
  const teachers = state.agents.filter(agent => agent.isAssigned !== false && (temporary
    ? (agent.isOnline && agent.isShared)
    : (agent.role === 1 && !agent.isShared && (!fixed || agent === workstation) && agent.classroomId === elements.room.value)
  )).sort((a, b) => a.displayName.localeCompare(b.displayName));
  elements.teacher.innerHTML = teachers.length
    ? teachers.map(agent => `<option value="${agent.agentId}">${escapeHtml(agent.displayName)} · ${escapeHtml(agent.isShared ? (agent.sharedZone || t("sharedComputer")) : agent.classroomId)} · ${agentStatus(agent)}</option>`).join("")
    : `<option value="">${t(temporary ? "noSharedTeachers" : "noTeachers")}</option>`;
  if (teachers.some(agent => agent.agentId === previousTeacher)) elements.teacher.value = previousTeacher;

  const lesson = currentLesson();
  if (state.mediaLessonId && (!lesson || lesson.lessonId !== state.mediaLessonId)) resetMediaTracking();
  if (state.screenAgentId && (!lesson || lesson.lessonId !== state.screenLessonId)) void closeStudentScreen(false);
  if (state.studentShareLessonId && (!lesson || lesson.lessonId !== state.studentShareLessonId)) {
    state.studentShareSource = null; state.studentShareTargets = []; state.studentShareLessonId = null;
  }
  const ownedLesson = Boolean(lesson && lesson.teacherId === state.teacher?.teacherId);
  if (!state.mediaUpload) state.activePresentation = lesson?.activePresentation || null;
  if (lesson) elements.teacher.value = lesson.teacherAgentId;
  elements.teacher.disabled = fixed || Boolean(lesson);
  elements.duration.disabled = Boolean(lesson);
  elements.start.hidden = Boolean(lesson);
  elements.end.hidden = !ownedLesson;
  document.querySelector("#fixed-room-field").hidden = temporary;
  document.querySelector("#temporary-room-field").hidden = !temporary;

  const selectedTeacher = state.agents.find(agent => agent.agentId === elements.teacher.value);
  elements.start.disabled = (!temporary && !rooms.length) || !selectedTeacher ||
    (selectedTeacher.clientPlatform === "windows" && !selectedTeacher.isOnline);
  const displays = selectedTeacher?.displays?.length ? selectedTeacher.displays : [{ index: 0, width: 0, height: 0, isPrimary: true }];
  const previousDisplay = elements.shareMonitor.value;
  elements.shareMonitor.innerHTML = displays.map(display => `<option value="${display.index}">${escapeHtml(t("displayLabel", { number: display.index + 1, width: display.width || "?", height: display.height || "?" }))}${display.isPrimary ? " ★" : ""}</option>`).join("");
  if ([...elements.shareMonitor.options].some(option => option.value === previousDisplay)) elements.shareMonitor.value = previousDisplay;
  const applicationContainer = document.querySelector("#application-buttons");
  applicationContainer.innerHTML = state.applications.length
    ? state.applications.map(application => `<button data-command="app" data-app="${escapeHtml(application.id)}" class="secondary">${escapeHtml(application.displayName)}</button>`).join("")
    : `<span class="empty">${t("noApplications")}</span>`;
  document.querySelector("#teacher-welcome").textContent = fixed ? [state.teacher.displayName, rooms[0]?.[1]].filter(Boolean).join(" · ") : state.teacher ? t("teacherWelcome", { name: state.teacher.displayName }) : t("lessonReady");
  setActionsEnabled(ownedLesson);
  renderLessonStatus(lesson);
  renderAgents(lesson);
  void refreshAgentThumbnails(lesson);
  void refreshDocuments(lesson);
}

function renderLessonStatus(lesson) {
  if (!lesson) {
    elements.lessonStatus.className = "lesson-status card ready";
    elements.lessonStatus.textContent = state.agents.length ? t("lessonReady") : t("noRooms");
    return;
  }
  const students = state.agents.filter(agent => agent.agentId !== lesson.teacherAgentId && lesson.memberAgentIds.includes(agent.agentId) && agent.role === 0);
  const online = students.filter(agent => agent.isOnline).length;
  const time = new Intl.DateTimeFormat(state.language, { hour: "2-digit", minute: "2-digit" }).format(new Date(lesson.expiresAtUtc));
  const remainingMinutes = Math.max(0, Math.ceil((new Date(lesson.expiresAtUtc).getTime() - Date.now()) / 60000));
  const owned = lesson.teacherId === state.teacher?.teacherId;
  elements.lessonStatus.className = `lesson-status card ${remainingMinutes <= 10 ? "warning" : "active"}`;
  const base = t("lessonActive", { room: lesson.roomName || lesson.roomId, online, total: students.length, time });
  const text = lesson.isTemporary && lesson.joinCode ? `${base} · ${t("temporaryPin", { pin: lesson.joinCode })}` : base;
  const warning = remainingMinutes <= 10 ? `<strong>${escapeHtml(t("lessonEnding", { minutes: remainingMinutes }))}</strong> ` : "";
  const controls = owned && remainingMinutes <= 10 ? `<span class="lesson-status-actions"><select id="extension-minutes"><option value="15">+15 min</option><option value="30">+30 min</option><option value="60">+60 min</option></select><button id="extend-lesson">${escapeHtml(t("extendLesson"))}</button></span>` : "";
  elements.lessonStatus.innerHTML = `<div class="lesson-status-content"><span>${warning}${escapeHtml(text)}</span>${controls}</div>`;
  document.querySelector("#extend-lesson")?.addEventListener("click", async () => {
    try {
      await api(`/api/v1/lessons/${lesson.lessonId}/extend`, { method: "POST", body: JSON.stringify({ minutes: Number(document.querySelector("#extension-minutes").value) }) });
      await loadOverview(); toast(t("extended"));
    } catch (error) { toast(error.message); }
  });
}

function renderAgents(lesson) {
  const participantNames = new Map((lesson?.participants || []).map(participant => [participant.agentId, participant.studentName]));
  const students = lesson?.isTemporary
    ? state.agents.filter(agent => agent.agentId !== lesson.teacherAgentId && agent.role === 0 && lesson.memberAgentIds.includes(agent.agentId))
    : state.agents.filter(agent => agent.isAssigned !== false && agent.role === 0 && !agent.isShared && agent.classroomId === elements.room.value);
  if (lesson?.lessonId !== state.renderedLessonId) {
    state.selected = new Set(students.filter(agent => agent.isOnline && lesson?.memberAgentIds.includes(agent.agentId)).map(agent => agent.agentId));
    state.renderedLessonId = lesson?.lessonId || null;
  }
  const availableIds = new Set(students.filter(agent => agent.isOnline && lesson?.memberAgentIds.includes(agent.agentId)).map(agent => agent.agentId));
  state.selected = new Set([...state.selected].filter(id => availableIds.has(id)));
  const previousSource = elements.studentSource.value;
  const availableStudents = students.filter(agent => availableIds.has(agent.agentId));
  elements.studentSource.innerHTML = availableStudents.length
    ? availableStudents.map(agent => {
        const studentName = participantNames.get(agent.agentId);
        return `<option value="${agent.agentId}">${escapeHtml(studentName || agent.displayName)}</option>`;
      }).join("")
    : `<option value="">${t("noAgents")}</option>`;
  if (availableStudents.some(agent => agent.agentId === previousSource)) elements.studentSource.value = previousSource;
  elements.agents.innerHTML = students.length ? students.map(agent => {
    const available = Boolean(lesson?.memberAgentIds.includes(agent.agentId)) && agent.isOnline;
    const studentName = participantNames.get(agent.agentId);
    const visibleName = studentName || agent.displayName;
    const metadata = studentName ? `${t("computer")}: ${agent.displayName} · ${agentStatus(agent)}` : `${t("student")} · ${agentStatus(agent)}`;
    const version = `${t("agentVersion")} ${agent.clientVersion || "—"}`;
    const thumbnailUrl = state.thumbnailUrls.get(agent.agentId);
    return `<label class="agent ${available ? "available" : ""}">
      <span class="agent-thumbnail" data-agent-thumbnail="${agent.agentId}"><img alt="" ${thumbnailUrl ? `src="${escapeHtml(thumbnailUrl)}"` : ""} ${thumbnailUrl ? "" : "hidden"}><span ${thumbnailUrl ? "hidden" : ""}>${escapeHtml(t("waitingThumbnail"))}</span></span>
      <span class="agent-summary"><input type="checkbox" value="${agent.agentId}" ${state.selected.has(agent.agentId) ? "checked" : ""} ${available ? "" : "disabled"} aria-label="${escapeHtml(visibleName)}">
      <span class="status-dot ${agent.isOnline ? "online" : ""}"></span>
      <span class="agent-details"><span class="agent-name">${escapeHtml(visibleName)}</span><span class="agent-meta">${escapeHtml(metadata)}</span><span class="agent-version">${escapeHtml(version)}</span></span></span>
    </label>`;
  }).join("") : `<div class="empty">${t("noAgents")}</div>`;
  elements.agents.querySelectorAll("input").forEach(input => input.addEventListener("change", () => {
    if (input.checked) state.selected.add(input.value); else state.selected.delete(input.value);
    updateCount();
  }));
  updateCount();
}

function clearThumbnailUrls() {
  state.thumbnailUrls.forEach(url => URL.revokeObjectURL(url));
  state.thumbnailUrls.clear();
  state.lastThumbnailRefreshAt = 0;
}
async function refreshAgentThumbnails(lesson) {
  if (!lesson || lesson.teacherId !== state.teacher?.teacherId) {
    if (state.thumbnailUrls.size) clearThumbnailUrls();
    return;
  }
  const now = Date.now();
  if (now - state.lastThumbnailRefreshAt < 14000) return;
  state.lastThumbnailRefreshAt = now;
  const ids = state.agents
    .filter(agent => agent.role === 0 && agent.isOnline && lesson.memberAgentIds.includes(agent.agentId))
    .map(agent => agent.agentId);
  const activeIds = new Set(ids);
  [...state.thumbnailUrls.entries()].forEach(([agentId, url]) => {
    if (!activeIds.has(agentId)) {
      URL.revokeObjectURL(url);
      state.thumbnailUrls.delete(agentId);
    }
  });
  for (let offset = 0; offset < ids.length; offset += 6) {
    await Promise.all(ids.slice(offset, offset + 6).map(async agentId => {
      try {
        const response = await fetch(`/api/v1/lessons/${lesson.lessonId}/thumbnails/${agentId}?v=${now}`, {
          cache: "no-store",
          headers: { "X-Teacher-Session": state.session }
        });
        if (response.status === 204) return;
        if (!response.ok) throw new Error(`HTTP ${response.status}`);
        const url = URL.createObjectURL(await response.blob());
        const previous = state.thumbnailUrls.get(agentId);
        if (previous) URL.revokeObjectURL(previous);
        state.thumbnailUrls.set(agentId, url);
        const container = elements.agents.querySelector(`[data-agent-thumbnail="${agentId}"]`);
        if (container) {
          const image = container.querySelector("img");
          image.src = url; image.hidden = false;
          container.querySelector("span").hidden = true;
        }
      } catch { /* The next slow refresh retries this optional preview. */ }
    }));
  }
}

function updateCount() { const count = selectedIds().length; elements.count.textContent = `${count} ${count === 1 ? t("selectedOne") : t("selectedMany")}`; }
function allAvailableIds() { return [...elements.agents.querySelectorAll("input:not(:disabled)")].map(input => input.value); }
function allLessonStudentIds() { const lesson = currentLesson(); return lesson ? lesson.memberAgentIds.filter(id => id !== lesson.teacherAgentId) : []; }
function audienceTargets(audience) { return audience === "all" ? allAvailableIds() : selectedIds(); }
function activateActionTab(tab) {
  document.querySelectorAll("[data-action-tab]").forEach(candidate => {
    const active = candidate === tab;
    candidate.setAttribute("aria-selected", String(active));
    candidate.tabIndex = active ? 0 : -1;
  });
  document.querySelectorAll("[data-action-panel]").forEach(panel => { panel.hidden = panel.dataset.actionPanel !== tab.dataset.actionTab; });
}
function setupActionTabs() {
  const tabs = [...document.querySelectorAll("[data-action-tab]")];
  tabs.forEach((tab, index) => {
    tab.addEventListener("click", () => activateActionTab(tab));
    tab.addEventListener("keydown", event => {
      const visible = tabs.filter(candidate => !candidate.hidden);
      const current = visible.indexOf(tab);
      let target = null;
      if (event.key === "ArrowRight") target = visible[(current + 1) % visible.length];
      if (event.key === "ArrowLeft") target = visible[(current - 1 + visible.length) % visible.length];
      if (event.key === "Home") target = visible[0];
      if (event.key === "End") target = visible[visible.length - 1];
      if (!target) return;
      event.preventDefault(); activateActionTab(target); target.focus();
    });
  });
}
function setActionsEnabled(enabled) {
  document.querySelectorAll("#lesson-actions button:not([role='tab']), #lesson-actions textarea, #lesson-actions select, #lesson-actions input").forEach(element => { element.disabled = !enabled; });
  document.querySelector("#lesson-actions").classList.toggle("disabled", !enabled);
  renderPresentationControls(enabled);
}
function setActivePresentation(mode) {
  state.activePresentation = mode || null;
  const lesson = currentLesson();
  if (lesson) lesson.activePresentation = state.activePresentation;
  renderPresentationControls(Boolean(lesson && lesson.teacherId === state.teacher?.teacherId));
}
function renderPresentationControls(enabled) {
  const mode = state.activePresentation;
  const tabName = mode === "blackout" ? "attention" : mode ? "screens" : null;
  const stopByMode = {
    blackout: "stop-blackout",
    "screen-share": "stop-share",
    "student-share": "stop-student-share",
    media: "stop-media"
  };
  const stopCommands = new Set(["stop-blackout", "stop-share", "stop-student-share", "stop-media"]);
  const activeStopCommand = stopByMode[mode] || null;
  const tabs = [...document.querySelectorAll("[data-action-tab]")];
  tabs.forEach(tab => { tab.hidden = Boolean(tabName && tab.dataset.actionTab !== tabName && tab.dataset.actionTab !== "documents"); });
  if (tabName && !document.querySelector('[data-action-tab="documents"][aria-selected="true"]')) {
    const activeTab = tabs.find(tab => tab.dataset.actionTab === tabName);
    if (activeTab) activateActionTab(activeTab);
  }

  document.querySelectorAll("#lesson-actions button[data-command]").forEach(button => {
    const command = button.dataset.command;
    button.hidden = mode ? command !== activeStopCommand : stopCommands.has(command);
    button.disabled = !enabled || button.dataset.pending === "true";
  });

  document.querySelectorAll(".action-group[data-presentation-group]").forEach(group => {
    group.hidden = Boolean(mode && group.dataset.presentationGroup !== mode &&
      !(mode === "student-view" && group.dataset.presentationGroup === "student-share"));
  });

  const presentationInputIds = [
    "attention-audience", "share-monitor", "share-audience", "student-source",
    "student-share-audience", "media-audience", "media-file"
  ];
  presentationInputIds.forEach(id => {
    const input = document.querySelector(`#${id}`);
    const label = document.querySelector(`label[for='${id}']`);
    if (input) input.hidden = Boolean(mode);
    if (label) label.hidden = Boolean(mode);
  });
}

function renderDocuments() {
  if (!elements.materials || !elements.submissions) return;
  const materials = state.documents.filter(document => !document.isSubmission);
  const submissions = state.documents.filter(document => document.isSubmission);
  elements.materials.innerHTML = materials.length
    ? materials.map(document => `<div class="document-row">
        <span><strong>${escapeHtml(document.fileName)}</strong><small>${escapeHtml(formatBytes(document.fileSize))}</small></span>
        <button type="button" class="danger secondary document-delete" data-document-id="${document.documentId}">${escapeHtml(t("deleteDocument"))}</button>
      </div>`).join("")
    : `<div class="empty compact">${escapeHtml(t("noMaterials"))}</div>`;
  elements.submissions.innerHTML = submissions.length
    ? submissions.map(document => `<div class="document-row submission">
        <span><strong>${escapeHtml(document.fileName)}</strong><small>${escapeHtml(t("submittedBy", { name: document.submittedByName || "—" }))} · ${escapeHtml(formatBytes(document.fileSize))}</small></span>
        <span class="document-actions"><button type="button" class="secondary document-download" data-download-document-id="${document.documentId}" data-file-name="${escapeHtml(document.fileName)}">${escapeHtml(t("downloadDocument"))}</button><button type="button" class="danger secondary document-delete" data-document-id="${document.documentId}">${escapeHtml(t("deleteDocument"))}</button></span>
      </div>`).join("")
    : `<div class="empty compact">${escapeHtml(t("noSubmissions"))}</div>`;
  const allContainers = [elements.materials, elements.submissions];
  allContainers.forEach(container => container.querySelectorAll("[data-document-id]").forEach(button => {
    button.addEventListener("click", () => deleteDocument(button.dataset.documentId).catch(error => toast(error.message)));
  }));
  elements.submissions.querySelectorAll("[data-download-document-id]").forEach(button => {
    button.addEventListener("click", () => downloadSubmission(button.dataset.downloadDocumentId, button.dataset.fileName).catch(error => toast(error.message)));
  });
  elements.submissionBadge.textContent = String(submissions.length);
  elements.submissionBadge.hidden = submissions.length === 0;
  elements.submissionAlert.hidden = submissions.length === 0;
}

async function refreshDocuments(lesson) {
  if (!lesson || lesson.teacherId !== state.teacher?.teacherId) {
    state.documents = [];
    state.documentsLessonId = null;
    state.knownSubmissionIds.clear();
    renderDocuments();
    return;
  }
  try {
    if (state.documentsLessonId !== lesson.lessonId) {
      state.knownSubmissionIds.clear();
    }
    const documents = await api(`/api/v1/lessons/${lesson.lessonId}/documents`);
    const submissions = documents.filter(document => document.isSubmission);
    const newSubmissions = submissions.filter(document => !state.knownSubmissionIds.has(document.documentId));
    submissions.forEach(document => state.knownSubmissionIds.add(document.documentId));
    state.documents = documents;
    state.documentsLessonId = lesson.lessonId;
    renderDocuments();
    if (newSubmissions.length) toast(t("submissionsReceived", { count: newSubmissions.length }));
  } catch {
    // The overview refresh retries; documents never block normal lesson controls.
  }
}

async function downloadSubmission(documentId, fileName) {
  const lesson = currentLesson();
  if (!lesson || lesson.teacherId !== state.teacher?.teacherId) return;
  const response = await fetch(`/api/v1/lessons/${lesson.lessonId}/documents/${documentId}`, {
    headers: { "Accept-Language": state.language, "X-Teacher-Session": state.session }
  });
  if (!response.ok) throw new Error(t("documentDownloadFailed"));
  const url = URL.createObjectURL(await response.blob());
  const anchor = document.createElement("a");
  anchor.href = url;
  anchor.download = fileName || "document";
  document.body.appendChild(anchor);
  anchor.click();
  anchor.remove();
  window.setTimeout(() => URL.revokeObjectURL(url), 30000);
}

async function uploadDocument() {
  const lesson = currentLesson();
  const file = elements.documentFile.files[0];
  const allowed = /\.(pdf|doc|docx|xls|xlsx|ppt|pptx)$/i;
  if (!lesson || lesson.teacherId !== state.teacher?.teacherId) return toast(t("startFirst"));
  if (!file || file.size < 1 || file.size > 100_000_000 || !allowed.test(file.name)) return toast(t("invalidDocument"));
  const form = new FormData();
  form.append("document", file, file.name);
  elements.documentUpload.disabled = true;
  try {
    const response = await fetch(`/api/v1/lessons/${lesson.lessonId}/documents`, {
      method: "POST",
      headers: { "Accept-Language": state.language, "X-Teacher-Session": state.session },
      body: form
    });
    if (!response.ok) {
      const body = await response.text();
      let detail = body;
      try { detail = JSON.parse(body).error || body; } catch { /* plain response */ }
      throw new Error(detail || t("invalidDocument"));
    }
    elements.documentFile.value = "";
    await refreshDocuments(lesson);
    toast(t("documentAdded"));
  } finally {
    elements.documentUpload.disabled = false;
  }
}

async function deleteDocument(documentId) {
  const lesson = currentLesson();
  if (!lesson || lesson.teacherId !== state.teacher?.teacherId) return;
  await api(`/api/v1/lessons/${lesson.lessonId}/documents/${documentId}`, { method: "DELETE" });
  await refreshDocuments(lesson);
  toast(t("documentDeleted"));
}

async function send(kind, payload, targets = selectedIds()) {
  const lesson = currentLesson();
  if (!lesson) { toast(t("startFirst")); return false; }
  if (!targets.length) { toast(t("selectComputer")); return false; }
  await api(`/api/v1/lessons/${lesson.lessonId}/commands`, { method: "POST", body: JSON.stringify({ targetAgentIds: targets, kind, payload }) });
  toast(t("actionSent"));
  return true;
}

function formatBytes(value) {
  if (!Number.isFinite(value) || value <= 0) return "0 MB";
  return `${(value / 1048576).toFixed(value >= 10485760 ? 1 : 2)} MB`;
}
function showMediaProgress(status, percent, detail = "", canCancel = true) {
  elements.mediaTransfer.hidden = false;
  elements.mediaTransferStatus.textContent = status;
  elements.mediaProgress.value = Math.max(0, Math.min(100, Number(percent) || 0));
  elements.mediaProgressDetail.textContent = detail;
  elements.mediaCancel.hidden = !canCancel;
}
function stopMediaStatusPolling() {
  if (state.mediaStatusTimer) window.clearTimeout(state.mediaStatusTimer);
  state.mediaStatusTimer = null;
}
function resetMediaTracking() {
  stopMediaStatusPolling();
  if (state.mediaUpload) state.mediaUpload.abort();
  state.mediaUpload = null;
  state.mediaId = null;
  state.mediaLessonId = null;
  state.mediaTargets = [];
  elements.mediaSend.disabled = false;
  if (state.activePresentation === "media") setActivePresentation(null);
}
async function pollMediaStatus(mediaId, lessonId) {
  if (state.mediaId !== mediaId || state.mediaLessonId !== lessonId) return;
  try {
    const summary = await api(`/api/v1/lessons/${lessonId}/media/${mediaId}/status`);
    if (state.mediaId !== mediaId) return;
    const receiving = Number(summary.downloadingCount || 0) + Number(summary.pendingCount || 0);
    const failed = Number(summary.failedCount || 0);
    const displayed = Number(summary.displayedCount || 0);
    const total = Number(summary.totalCount || 0);
    const deliveries = summary.deliveries || [];
    const detail = deliveries
      .filter(item => item.error)
      .map(item => item.error ? `${item.computerName}: ${item.error}` : item.computerName)
      .slice(0, 5)
      .join(" · ");
    if (summary.completed) {
      showMediaProgress(displayed > 0 ? t("mediaComplete", { displayed, total }) : t("mediaNoneDisplayed"), 100, detail, false);
      elements.mediaSend.disabled = false;
      stopMediaStatusPolling();
      if (displayed === 0) {
        state.mediaId = null;
        state.mediaLessonId = null;
        state.mediaTargets = [];
        setActivePresentation(null);
      }
      return;
    }
    const latestUpdate = deliveries.reduce((latest, item) => Math.max(latest, Date.parse(item.updatedAtUtc) || 0), 0);
    const stalled = receiving > 0 && displayed === 0 && Number(summary.progressPercent || 0) === 0 &&
      latestUpdate > 0 && Date.now() - latestUpdate > 20000;
    showMediaProgress(
      stalled ? t("mediaWaiting") : t("mediaDistributing", { displayed, total, downloading: receiving, failed }),
      summary.progressPercent,
      `${summary.progressPercent}% · ${summary.fileName || ""}${detail ? ` · ${detail}` : ""}`,
      true);
  } catch (error) {
    elements.mediaProgressDetail.textContent = error.message;
  }
  state.mediaStatusTimer = window.setTimeout(() => pollMediaStatus(mediaId, lessonId), 2000);
}
async function cancelMediaTransfer(sendStopCommand = true) {
  const upload = state.mediaUpload;
  const lessonId = state.mediaLessonId;
  const targets = [...state.mediaTargets];
  if (upload) upload.abort();
  stopMediaStatusPolling();
  state.mediaUpload = null;
  state.mediaId = null;
  state.mediaLessonId = null;
  state.mediaTargets = [];
  elements.mediaSend.disabled = false;
  showMediaProgress(t("mediaCancelled"), 0, "", false);
  setActivePresentation(null);
  if (sendStopCommand && lessonId && targets.length) {
    await api(`/api/v1/lessons/${lessonId}/commands`, {
      method: "POST",
      body: JSON.stringify({ targetAgentIds: targets, kind: 10, payload: {} })
    }).catch(() => {});
  }
}
async function uploadMedia() {
  const lesson = currentLesson();
  const file = elements.mediaFile.files[0];
  const targets = audienceTargets(elements.mediaAudience.value);
  if (!lesson) return toast(t("startFirst"));
  if (!file || file.size > 100000000) return toast(t("selectMedia"));
  if (!targets.length) return toast(t("selectComputer"));
  if (state.mediaUpload || state.mediaId) await cancelMediaTransfer(true);

  const form = new FormData();
  form.append("media", file);
  form.append("targetAgentIds", JSON.stringify(targets));
  const request = new XMLHttpRequest();
  state.mediaUpload = request;
  state.mediaLessonId = lesson.lessonId;
  state.mediaTargets = [...targets];
  elements.mediaSend.disabled = true;
  setActivePresentation("media");
  showMediaProgress(t("mediaPreparing"), 0, `${file.name} · ${formatBytes(file.size)}`, true);

  try {
    const result = await new Promise((resolve, reject) => {
      request.open("POST", `/api/v1/lessons/${lesson.lessonId}/media`);
      request.setRequestHeader("Accept-Language", state.language);
      request.setRequestHeader("X-Teacher-Session", state.session);
      request.responseType = "json";
      request.upload.onprogress = event => {
        if (!event.lengthComputable) return;
        const percent = Math.round(event.loaded * 100 / event.total);
        showMediaProgress(
          t("mediaUploading", { percent }),
          percent,
          `${formatBytes(event.loaded)} / ${formatBytes(event.total)}`,
          true);
      };
      request.onload = () => {
        if (request.status >= 200 && request.status < 300) resolve(request.response || {});
        else reject(new Error(request.response?.error || `Erro ${request.status}`));
      };
      request.onerror = () => reject(new Error(t("mediaUploadFailed")));
      request.onabort = () => {
        const error = new Error(t("mediaCancelled"));
        error.name = "AbortError";
        reject(error);
      };
      request.send(form);
    });
    if (state.mediaUpload !== request) return;
    state.mediaUpload = null;
    state.mediaId = result.mediaId;
    elements.mediaFile.value = "";
    showMediaProgress(
      t("mediaDistributing", { displayed: 0, total: targets.length, downloading: targets.length, failed: 0 }),
      0,
      file.name,
      true);
    void pollMediaStatus(result.mediaId, lesson.lessonId);
  } catch (error) {
    if (error.name !== "AbortError") {
      resetMediaTracking();
      showMediaProgress(error.message || t("mediaUploadFailed"), 0, "", false);
      throw error;
    }
  } finally {
    if (state.mediaUpload === request) {
      state.mediaUpload = null;
      elements.mediaSend.disabled = false;
    }
  }
}

async function openStudentScreen() {
  const source = elements.studentSource.value;
  if (!source) return toast(t("selectOneStudent"));
  const lesson = currentLesson();
  if (!lesson) return toast(t("startFirst"));
  state.screenAgentId = source;
  state.screenLessonId = lesson.lessonId;
  const agent = state.agents.find(item => item.agentId === state.screenAgentId);
  document.querySelector("#student-screen-title").textContent = agent?.displayName || t("studentScreen");
  elements.screenImage.removeAttribute("src"); elements.screenWait.hidden = false; elements.screenModal.hidden = false;
  const sharedViewers = state.studentShareSource === source ? state.studentShareTargets : [];
  if (!await send(7, { monitorIndex: 0, viewerAgentIds: sharedViewers }, [state.screenAgentId])) {
    elements.screenModal.hidden = true;
    state.screenAgentId = null;
    state.screenLessonId = null;
    return;
  }
  setActivePresentation(sharedViewers.length ? "student-share" : "student-view");
  const poll = async () => {
    if (!state.screenAgentId || elements.screenModal.hidden) return;
    try {
      const response = await fetch(`/api/v1/lessons/${lesson.lessonId}/screens/${state.screenAgentId}?t=${Date.now()}`, {
        cache: "no-store",
        headers: { "Accept-Language": state.language, "X-Teacher-Session": state.session }
      });
      if (response.ok && response.status !== 204) {
        const blob = await response.blob();
        if (state.screenObjectUrl) URL.revokeObjectURL(state.screenObjectUrl);
        state.screenObjectUrl = URL.createObjectURL(blob);
        elements.screenImage.src = state.screenObjectUrl;
        elements.screenWait.hidden = true;
      }
    } catch { /* Retry while the viewer remains open. */ }
    state.screenTimer = window.setTimeout(poll, 450);
  };
  await poll();
}

async function shareStudentScreen() {
  const source = elements.studentSource.value;
  const lesson = currentLesson();
  if (!lesson) return toast(t("startFirst"));
  if (!source) return toast(t("selectOneStudent"));
  const viewers = audienceTargets(elements.studentShareAudience.value).filter(id => id !== source);
  if (!viewers.length) return toast(t("selectComputer"));
  if (!await send(7, { monitorIndex: 0, viewerAgentIds: viewers }, [source])) return;
  state.studentShareSource = source;
  state.studentShareTargets = viewers;
  state.studentShareLessonId = lesson.lessonId;
  setActivePresentation("student-share");
}

async function stopStudentScreenShare() {
  if (!state.studentShareSource || !currentLesson()) return;
  const source = state.studentShareSource;
  const viewers = state.studentShareTargets;
  state.studentShareSource = null;
  state.studentShareTargets = [];
  state.studentShareLessonId = null;
  if (await send(8, { viewerAgentIds: viewers }, [source])) setActivePresentation(null);
  if (state.screenAgentId === source && !elements.screenModal.hidden) {
    if (await send(7, { monitorIndex: 0, viewerAgentIds: [] }, [source])) setActivePresentation("student-view");
  }
}

async function closeStudentScreen(notifyAgent = true) {
  const agentId = state.screenAgentId;
  state.screenAgentId = null;
  state.screenLessonId = null;
  if (state.screenTimer) window.clearTimeout(state.screenTimer);
  state.screenTimer = null;
  if (state.screenObjectUrl) URL.revokeObjectURL(state.screenObjectUrl);
  state.screenObjectUrl = null;
  elements.screenImage.removeAttribute("src"); elements.screenModal.hidden = true;
  if (notifyAgent && agentId && currentLesson() && state.studentShareSource !== agentId) {
    try { await send(8, {}, [agentId]); } catch { /* The lesson may already have ended. */ }
  }
  if (state.activePresentation === "student-view") setActivePresentation(null);
}

elements.requestForm.addEventListener("submit", async event => {
  event.preventDefault();
  try {
    state.pendingEmail = elements.email.value.trim();
    await api("/api/v1/teacher/access/request", { method: "POST", body: JSON.stringify({ email: state.pendingEmail }) });
    elements.accessEmail.textContent = state.pendingEmail; elements.requestForm.hidden = true; elements.verifyForm.hidden = false; elements.code.focus();
    toast(t("codeRequested"));
  } catch (error) { toast(error.message); }
});

elements.verifyForm.addEventListener("submit", async event => {
  event.preventDefault();
  try {
    const login = await api("/api/v1/teacher/access/verify", { method: "POST", keepAccessFlow: true, body: JSON.stringify({ email: state.pendingEmail, code: elements.code.value.trim() }) });
    state.session = login.sessionToken; sessionStorage.setItem("teacher-session", state.session); elements.code.value = "";
    await loadOverview(); elements.authPanel.hidden = true; elements.workspace.hidden = false;
  } catch (error) { toast(error.message); }
});

document.querySelector("#change-email").addEventListener("click", () => {
  state.pendingEmail = ""; elements.code.value = ""; elements.verifyForm.hidden = true; elements.requestForm.hidden = false; elements.email.focus();
});

document.querySelector("#logout").addEventListener("click", async () => {
  if (!window.confirm(t("confirmLogout"))) return;
  try { await api("/api/v1/teacher/session", { method: "DELETE" }); } catch { /* Clear the local session even if the server is unreachable. */ }
  logout(); elements.email.focus(); toast(t("sessionEnded"));
});

elements.start.addEventListener("click", async () => {
  if (!elements.teacher.value) return toast(t("selectTeacher"));
  try {
    const temporary = elements.roomMode.value === "temporary";
    const roomName = elements.temporaryRoomName.value.trim();
    if (temporary && !roomName) return toast(t("enterRoomName"));
    const roomId = temporary ? `TEMP-${Date.now().toString(36)}`.toUpperCase() : elements.room.value;
    await api("/api/v1/lessons", { method: "POST", body: JSON.stringify({ roomId, teacherAgentId: elements.teacher.value, durationMinutes: Number(elements.duration.value), isTemporary: temporary, roomName: temporary ? roomName : null }) });
    await loadOverview(); toast(t("lessonStarted"));
  } catch (error) { toast(error.message); }
});

elements.end.addEventListener("click", async () => {
  const lesson = currentLesson();
  if (!lesson || !window.confirm(t("confirmEnd"))) return;
  try {
    if (state.mediaUpload || state.mediaId) await cancelMediaTransfer(false);
    await api(`/api/v1/lessons/${lesson.lessonId}`, { method: "DELETE" });
    setActivePresentation(null);
    await loadOverview();
    toast(t("lessonEnded"));
  } catch (error) { toast(error.message); }
});

elements.room.addEventListener("change", renderOverview);
elements.roomMode.addEventListener("change", renderOverview);
elements.teacher.addEventListener("change", renderOverview);
document.querySelector("#language").addEventListener("change", event => { state.language = event.target.value; localStorage.setItem("language", state.language); applyLanguage(); });
document.querySelector("#refresh").addEventListener("click", () => loadOverview().catch(error => toast(error.message)));
document.querySelector("#select-all").addEventListener("click", () => {
  elements.agents.querySelectorAll("input:not(:disabled)").forEach(input => { input.checked = true; state.selected.add(input.value); });
  updateCount();
});
document.querySelector("#lesson-actions").addEventListener("click", async event => {
  const button = event.target.closest("button[data-command]");
  if (!button || button.dataset.pending === "true") return;
  const command = button.dataset.command;
  button.dataset.pending = "true";
  if (command !== "media") button.disabled = true;
  try {
    if (command === "message") { const message = document.querySelector("#message").value.trim(); if (!message) return toast(t("writeMessage")); await send(0, { message }); }
    if (command === "app") await send(1, { applicationId: button.dataset.app });
    if (command === "blackout" && await send(5, {}, audienceTargets(elements.attentionAudience.value))) setActivePresentation("blackout");
    if (command === "stop-blackout" && await send(6, {}, allLessonStudentIds())) setActivePresentation(null);
    if (command === "share") { const lesson = currentLesson(); if (!lesson) return toast(t("startFirst")); const viewers = audienceTargets(elements.shareAudience.value); if (!viewers.length) return toast(t("selectComputer")); if (await send(2, { monitorIndex: Number(elements.shareMonitor.value || 0), viewerAgentIds: viewers }, [lesson.teacherAgentId])) setActivePresentation("screen-share"); }
    if (command === "stop-share") { const lesson = currentLesson(); if (!lesson) return toast(t("startFirst")); if (await send(3, {}, [lesson.teacherAgentId])) setActivePresentation(null); }
    if (command === "view-student") await openStudentScreen();
    if (command === "share-student") await shareStudentScreen();
    if (command === "stop-student-share") await stopStudentScreenShare();
    if (command === "media") await uploadMedia();
    if (command === "stop-media") {
      if (state.mediaUpload || state.mediaId) {
        await cancelMediaTransfer(true);
        toast(t("mediaCancelled"));
      } else {
        if (await send(10, {}, allLessonStudentIds())) setActivePresentation(null);
      }
    }
  } catch (error) { toast(error.message); }
  finally {
    delete button.dataset.pending;
    renderPresentationControls(Boolean(currentLesson() && currentLesson().teacherId === state.teacher?.teacherId));
  }
});
elements.mediaCancel.addEventListener("click", () => cancelMediaTransfer(true).catch(error => toast(error.message)));
elements.documentUpload.addEventListener("click", () => uploadDocument().catch(error => toast(error.message)));
document.querySelector("#close-student-screen").addEventListener("click", () => closeStudentScreen());

setupActionTabs();
applyLanguage();
void applyInstallerLanguage();
fetch("/health").then(async response => { if (!response.ok) throw new Error(); const health = await response.json(); document.querySelectorAll("[data-server-version]").forEach(element => element.textContent = health.version); document.querySelector("#server-dot").classList.add("online"); document.querySelector("#server-status").dataset.i18n = "serverAvailable"; applyLanguage(); }).catch(() => { document.querySelector("#server-status").dataset.i18n = "serverUnavailable"; applyLanguage(); });
if (fixedConsole) {
  elements.authPanel.hidden = true;
  document.querySelector("#logout").hidden = true;
  sessionStorage.removeItem("teacher-session");
  const bridge = window.chrome.webview;
  bridge.addEventListener("message", async event => {
    if (state.session || typeof event.data !== "string" || !event.data) return;
    state.session = event.data;
    try {
      await loadOverview();
      if (!state.teacher?.teacherId?.startsWith("agent:")) throw new Error();
      elements.workspace.hidden = false;
    } catch { logout(); toast(t("serverUnavailable")); }
  });
  const connect = () => { if (!state.session) bridge.postMessage("fixed-session"); };
  connect();
  window.setInterval(() => {
    if (!state.session) { toast(t("serverUnavailable")); connect(); }
  }, 20000);
} else if (state.session) loadOverview().then(() => { elements.authPanel.hidden = true; elements.workspace.hidden = false; }).catch(() => logout());
window.setInterval(() => { if (state.session) loadOverview().catch(() => {}); }, 10000);
