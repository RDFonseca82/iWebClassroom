package com.rdfonseca.iwebclassroom.agent

import android.Manifest
import android.app.Activity
import android.content.Intent
import android.graphics.BitmapFactory
import android.media.projection.MediaProjectionManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import androidx.activity.ComponentActivity
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.rdfonseca.iwebclassroom.agent.network.AgentApi
import com.rdfonseca.iwebclassroom.agent.network.CertificateTrust
import com.rdfonseca.iwebclassroom.agent.protocol.EnrollmentRequest
import com.rdfonseca.iwebclassroom.agent.runtime.AgentRuntime
import com.rdfonseca.iwebclassroom.agent.runtime.AgentUiState
import com.rdfonseca.iwebclassroom.agent.service.AgentService
import com.rdfonseca.iwebclassroom.agent.storage.ActiveRoomSession
import com.rdfonseca.iwebclassroom.agent.storage.AgentConfiguration
import com.rdfonseca.iwebclassroom.agent.storage.AgentPreferences
import kotlinx.coroutines.launch
import java.net.URI

private val Navy = Color(0xFF07162D)
private val Blue = Color(0xFF2563EB)
private val Mint = Color(0xFF56E3C0)
private val Paper = Color(0xFFF4F7FB)
private val Ink = Color(0xFF07162D)
private val Muted = Color(0xFF61708A)
private val Line = Color(0xFFDFE6EF)
private val Success = Color(0xFF08785E)
private val SuccessBackground = Color(0xFFE7F8F3)
private val Warning = Color(0xFF9A5B00)
private val WarningBackground = Color(0xFFFFF5E5)

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val preferences = AgentPreferences(this)
        if (preferences.load() != null) {
            AgentRuntime.update { it.copy(configured = true) }
            AgentService.start(this)
        }
        setContent { IWebClassroomTheme { AgentApp(preferences) } }
    }
}

@Composable
private fun AgentApp(preferences: AgentPreferences) {
    val state by AgentRuntime.state.collectAsState()
    val permissionLauncher = rememberLauncherForActivityResult(
        ActivityResultContracts.RequestPermission()
    ) { }
    LaunchedEffect(Unit) {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            permissionLauncher.launch(Manifest.permission.POST_NOTIFICATIONS)
        }
    }

    when {
        state.blackout -> BlackoutView()
        state.screenFrame != null -> ScreenFrameView(state.screenFrame!!)
        preferences.load() == null -> EnrollmentView(preferences)
        else -> StatusView(state, preferences)
    }
}

@Composable
private fun BrandHeader() {
    Surface(color = Navy, shadowElevation = 8.dp) {
        Row(
            modifier = Modifier.fillMaxWidth().padding(horizontal = 24.dp, vertical = 18.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Row(
                modifier = Modifier.fillMaxWidth().widthIn(max = 920.dp),
                verticalAlignment = Alignment.CenterVertically
            ) {
                Surface(shape = RoundedCornerShape(14.dp), color = Color.White) {
                    Image(
                        painter = painterResource(R.drawable.iwebclassroom_mark),
                        contentDescription = null,
                        modifier = Modifier.size(52.dp).padding(3.dp)
                    )
                }
                Spacer(Modifier.width(14.dp))
                Column {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Text("iWeb", color = Color.White, fontSize = 25.sp, fontWeight = FontWeight.Bold)
                        Text("Classroom", color = Mint, fontSize = 25.sp, fontWeight = FontWeight.Bold)
                    }
                    Text("AGENTE ANDROID", color = Color.White.copy(alpha = 0.68f), fontSize = 11.sp, letterSpacing = 1.6.sp)
                }
            }
        }
    }
}

@Composable
private fun BrandPage(content: @Composable () -> Unit) {
    Column(Modifier.fillMaxSize().background(Paper)) {
        BrandHeader()
        Box(
            modifier = Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(24.dp),
            contentAlignment = Alignment.TopCenter
        ) {
            content()
        }
    }
}

@Composable
private fun EnrollmentView(preferences: AgentPreferences) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    var cloudMode by remember { mutableStateOf(false) }
    var server by remember { mutableStateOf("") }
    var schoolIdentifier by remember { mutableStateOf("") }
    var displayName by remember { mutableStateOf(Build.MODEL ?: "Tablet Android") }
    var certificateReady by remember { mutableStateOf(preferences.importedCertificate() != null) }
    var working by remember { mutableStateOf(false) }
    var error by remember { mutableStateOf<String?>(null) }

    val importCertificate = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { uri ->
        if (uri != null) {
            runCatching {
                val bytes = context.contentResolver.openInputStream(uri)?.use { it.readBytes() }
                    ?: error("Não foi possível ler o certificado.")
                CertificateTrust.validate(bytes)
                preferences.saveImportedCertificate(bytes)
                certificateReady = true
                error = null
            }.onFailure { error = it.message }
        }
    }

    BrandPage {
        Column(Modifier.fillMaxWidth().widthIn(max = 680.dp), verticalArrangement = Arrangement.spacedBy(18.dp)) {
            Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                Text("Ativar este dispositivo", style = MaterialTheme.typography.headlineMedium, fontWeight = FontWeight.Bold, color = Ink)
                Text("Ligue o tablet ou Chromebook à escola em poucos passos.", color = Muted, style = MaterialTheme.typography.bodyLarge)
            }
            Card(
                colors = CardDefaults.cardColors(containerColor = Color.White),
                shape = RoundedCornerShape(20.dp),
                elevation = CardDefaults.cardElevation(defaultElevation = 2.dp),
                modifier = Modifier.border(1.dp, Line, RoundedCornerShape(20.dp))
            ) {
                Column(Modifier.padding(22.dp), verticalArrangement = Arrangement.spacedBy(16.dp)) {
                    Text("Onde está o servidor?", fontWeight = FontWeight.SemiBold, color = Ink)
                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                        if (!cloudMode) {
                            Button(onClick = { cloudMode = false }, modifier = Modifier.weight(1f)) { Text("Servidor local") }
                            OutlinedButton(onClick = { cloudMode = true }, modifier = Modifier.weight(1f)) { Text("iWebIT Cloud") }
                        } else {
                            OutlinedButton(onClick = { cloudMode = false }, modifier = Modifier.weight(1f)) { Text("Servidor local") }
                            Button(onClick = { cloudMode = true }, modifier = Modifier.weight(1f)) { Text("iWebIT Cloud") }
                        }
                    }
                    OutlinedTextField(
                        value = server,
                        onValueChange = { server = it },
                        label = { Text(if (cloudMode) "Endereço do servidor Cloud" else "Servidor local da escola") },
                        placeholder = { Text(if (cloudMode) "escola.iwebclassroom.app" else "servidor-escola.local") },
                        supportingText = { Text(if (cloudMode) "Utilize o endereço HTTPS indicado na consola." else "Pode indicar apenas o nome ou o endereço HTTPS.") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )
                    if (cloudMode) {
                        OutlinedTextField(
                            value = schoolIdentifier,
                            onValueChange = { schoolIdentifier = it.filter(Char::isDigit).take(9) },
                            label = { Text("NIF da escola") },
                            placeholder = { Text("500000000") },
                            supportingText = { Text("O NIF associa o dispositivo à escola correta.") },
                            keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number),
                            singleLine = true,
                            modifier = Modifier.fillMaxWidth()
                        )
                    }
                    OutlinedTextField(
                        value = displayName,
                        onValueChange = { displayName = it.take(100) },
                        label = { Text("Nome deste dispositivo") },
                        supportingText = { Text("Este nome ficará visível ao administrador e aos professores.") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )
                    if (!cloudMode) {
                        InfoPanel("Certificado da escola", "Descarregue e importe o certificado do servidor local. A ligação continua sempre protegida por TLS.") {
                            OutlinedButton(onClick = {
                                runCatching {
                                    val host = URI(AgentApi.normalizeServerUrl(server, false)).host
                                    context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse("http://$host:7080/api/v1/certificate/root")))
                                }.onFailure { error = it.message }
                            }) { Text("Descarregar") }
                            OutlinedButton(onClick = {
                                importCertificate.launch(arrayOf("application/x-x509-ca-cert", "application/pkix-cert", "application/octet-stream"))
                            }) { Text(if (certificateReady) "Importado ✓" else "Importar") }
                        }
                    } else {
                        InfoPanel("Aprovação da escola", "Depois da ativação, este dispositivo ficará pendente. Um administrador da escola terá de o aprovar antes de poder entrar numa aula.")
                    }
                    error?.let {
                        Surface(color = Color(0xFFFFECEC), shape = RoundedCornerShape(12.dp)) {
                            Text(it, color = MaterialTheme.colorScheme.error, modifier = Modifier.fillMaxWidth().padding(14.dp))
                        }
                    }
                    Button(
                        enabled = !working && server.isNotBlank() && displayName.isNotBlank() &&
                            (if (cloudMode) schoolIdentifier.isNotBlank() else certificateReady),
                        onClick = {
                            working = true
                            error = null
                            scope.launch {
                                runCatching {
                                    val certificate = if (cloudMode) null else requireNotNull(preferences.importedCertificate())
                                    val normalizedIdentifier = if (cloudMode) AgentApi.normalizeSchoolIdentifier(schoolIdentifier) else null
                                    val (serverUrl, response) = AgentApi().enroll(
                                        server,
                                        certificate,
                                        EnrollmentRequest(
                                            machineId = preferences.machineId(),
                                            displayName = displayName.trim(),
                                            schoolIdentifier = normalizedIdentifier
                                        ),
                                        cloudMode
                                    )
                                    preferences.save(AgentConfiguration(
                                        serverUrl = serverUrl,
                                        displayName = displayName.trim(),
                                        agentId = response.agentId,
                                        agentToken = response.agentToken,
                                        certificate = certificate,
                                        connectionMode = if (cloudMode) "cloud" else "local"
                                    ))
                                    AgentRuntime.update { it.copy(configured = true, status = "A validar o dispositivo…") }
                                    AgentService.start(context)
                                }.onFailure { error = it.message }
                                working = false
                            }
                        },
                        modifier = Modifier.fillMaxWidth().height(52.dp),
                        colors = ButtonDefaults.buttonColors(containerColor = Blue)
                    ) { Text(if (working) "A ativar…" else "Ativar agente", fontWeight = FontWeight.SemiBold) }
                }
            }
            Text("iWebClassroom Android · v${BuildConfig.VERSION_NAME}", color = Muted, fontSize = 12.sp, modifier = Modifier.align(Alignment.CenterHorizontally))
        }
    }
}

@Composable
private fun InfoPanel(title: String, copy: String, actions: (@Composable RowScope.() -> Unit)? = null) {
    Surface(color = Color(0xFFEEF4FF), shape = RoundedCornerShape(14.dp), modifier = Modifier.fillMaxWidth()) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(title, fontWeight = FontWeight.SemiBold, color = Ink)
            Text(copy, color = Muted)
            if (actions != null) Row(horizontalArrangement = Arrangement.spacedBy(10.dp), content = actions)
        }
    }
}

@Composable
private fun StatusView(state: AgentUiState, preferences: AgentPreferences) {
    val context = LocalContext.current
    val configuration = preferences.load()
    var overlayGranted by remember { mutableStateOf(Settings.canDrawOverlays(context)) }
    val overlayPermission = rememberLauncherForActivityResult(
        ActivityResultContracts.StartActivityForResult()
    ) { overlayGranted = Settings.canDrawOverlays(context) }
    val projectionManager = remember {
        context.getSystemService(MediaProjectionManager::class.java)
    }
    val projectionPermission = rememberLauncherForActivityResult(
        ActivityResultContracts.StartActivityForResult()
    ) { result ->
        val data = result.data
        if (result.resultCode == Activity.RESULT_OK && data != null) {
            AgentService.authorizeScreenCapture(context, result.resultCode, data)
        }
    }
    val pending = configuration?.connectionMode == "cloud" && state.profile?.isApproved == false
    val title = when {
        pending -> "Pendente de aprovação"
        state.connected -> "Ligado"
        else -> "A ligar"
    }
    val accent = when {
        pending -> Warning
        state.connected -> Success
        else -> Blue
    }
    val background = when {
        pending -> WarningBackground
        state.connected -> SuccessBackground
        else -> Color(0xFFEEF4FF)
    }

    BrandPage {
        Column(Modifier.fillMaxWidth().widthIn(max = 760.dp), verticalArrangement = Arrangement.spacedBy(18.dp)) {
            Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                Text("Estado do agente", style = MaterialTheme.typography.headlineMedium, fontWeight = FontWeight.Bold, color = Ink)
                Text(configuration?.displayName.orEmpty(), color = Muted, style = MaterialTheme.typography.titleMedium)
            }
            Card(colors = CardDefaults.cardColors(containerColor = background), shape = RoundedCornerShape(20.dp)) {
                Column(Modifier.fillMaxWidth().padding(22.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Box(Modifier.size(12.dp).clip(CircleShape).background(accent))
                        Spacer(Modifier.width(10.dp))
                        Text(title, fontWeight = FontWeight.Bold, color = Ink, style = MaterialTheme.typography.titleLarge)
                    }
                    Text(state.status, color = Muted)
                    if (pending) {
                        Text("O pedido já foi enviado. Um administrador da escola deve aprovar este dispositivo na consola Cloud. A ligação será feita automaticamente depois da aprovação.", color = Ink)
                    }
                }
            }
            state.activeLesson?.let { lesson ->
                Card(
                    colors = CardDefaults.cardColors(containerColor = SuccessBackground),
                    shape = RoundedCornerShape(20.dp),
                    modifier = Modifier.border(1.dp, Color(0xFFB8E9DB), RoundedCornerShape(20.dp))
                ) {
                    Column(Modifier.fillMaxWidth().padding(22.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        Text("EM AULA", color = Success, fontWeight = FontWeight.Bold, letterSpacing = 1.2.sp)
                        Text(lesson.roomName, color = Ink, style = MaterialTheme.typography.headlineSmall, fontWeight = FontWeight.Bold)
                        DetailRow("Professor", lesson.teacherDisplayName)
                        lesson.joinCode?.let { DetailRow("Código", it) }
                    }
                }
            }
            if (state.profile?.isShared == true && state.activeLesson == null && state.connected) {
                SharedRoomCard(preferences)
            }
            Card(
                colors = CardDefaults.cardColors(containerColor = Color.White),
                shape = RoundedCornerShape(20.dp),
                modifier = Modifier.border(1.dp, Line, RoundedCornerShape(20.dp))
            ) {
                Column(Modifier.fillMaxWidth().padding(22.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                    Text("Detalhes", fontWeight = FontWeight.Bold, color = Ink, style = MaterialTheme.typography.titleMedium)
                    DetailRow("Versão", BuildConfig.VERSION_NAME)
                    DetailRow("Servidor", configuration?.serverUrl.orEmpty())
                    DetailRow("Ligação", if (configuration?.connectionMode == "cloud") "iWebIT Cloud" else "Servidor local")
                    state.profile?.let {
                        DetailRow("Sala", if (it.isAssigned) it.classroomId else "Por atribuir")
                        DetailRow("Perfil", if (it.role == 1) "Professor" else "Aluno")
                    }
                }
            }
            state.message?.let {
                Card(colors = CardDefaults.cardColors(containerColor = Color.White), shape = RoundedCornerShape(16.dp)) {
                    Text(it, Modifier.fillMaxWidth().padding(20.dp), style = MaterialTheme.typography.titleMedium, color = Ink)
                }
            }
            if (!overlayGranted) {
                InfoPanel(
                    "Permitir ações durante a aula",
                    "Autorize o iWebClassroom a aparecer sobre outras aplicações. É necessário para bloquear ecrãs e mostrar o ecrã do professor enquanto o aluno trabalha noutra app."
                ) {
                    Button(onClick = {
                        overlayPermission.launch(
                            Intent(
                                Settings.ACTION_MANAGE_OVERLAY_PERMISSION,
                                Uri.parse("package:${context.packageName}")
                            )
                        )
                    }) { Text("Autorizar") }
                }
            }
            if (!state.captureAuthorized && state.profile?.role == 0 && !pending) {
                InfoPanel(
                    "Autorizar partilha do ecrã",
                    "Confirme uma vez no início da aula para o professor poder acompanhar o ecrã mesmo quando estiver noutra aplicação."
                ) {
                    Button(onClick = {
                        projectionPermission.launch(projectionManager.createScreenCaptureIntent())
                    }) { Text("Autorizar partilha") }
                }
            }
            if (state.captureRequested) {
                InfoPanel(
                    "Partilha solicitada",
                    if (state.captureAuthorized) "O professor já pode acompanhar este ecrã."
                    else "A partilha de ecrã requer uma confirmação visível do utilizador no Android."
                )
            }
            if (state.profile?.let { it.role == 1 && it.isApproved } == true && configuration != null) {
                Button(
                    onClick = { context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(configuration.serverUrl))) },
                    modifier = Modifier.fillMaxWidth().height(52.dp),
                    colors = ButtonDefaults.buttonColors(containerColor = Blue)
                ) { Text("Abrir painel do professor") }
            }
            OutlinedButton(
                onClick = { AgentService.reconnect(context) },
                modifier = Modifier.fillMaxWidth().height(50.dp),
                colors = ButtonDefaults.outlinedButtonColors(contentColor = Blue)
            ) { Text("Reconectar agora") }
            OutlinedButton(
                onClick = {
                    context.stopService(Intent(context, AgentService::class.java))
                    preferences.clear()
                    AgentRuntime.reset()
                },
                modifier = Modifier.fillMaxWidth().height(50.dp),
                colors = ButtonDefaults.outlinedButtonColors(contentColor = MaterialTheme.colorScheme.error)
            ) { Text("Remover configuração") }
        }
    }
}

@Composable
private fun SharedRoomCard(preferences: AgentPreferences) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    var studentName by remember { mutableStateOf("") }
    var roomCode by remember { mutableStateOf("") }
    var working by remember { mutableStateOf(false) }
    var error by remember { mutableStateOf<String?>(null) }

    Card(
        colors = CardDefaults.cardColors(containerColor = Color.White),
        shape = RoundedCornerShape(20.dp),
        modifier = Modifier.border(1.dp, Line, RoundedCornerShape(20.dp))
    ) {
        Column(Modifier.fillMaxWidth().padding(22.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
            Text("Entrar numa sala partilhada", fontWeight = FontWeight.Bold, color = Ink, style = MaterialTheme.typography.titleLarge)
            Text("Introduza o nome do aluno e o código de seis algarismos apresentado pelo professor.", color = Muted)
            OutlinedTextField(
                value = studentName,
                onValueChange = { studentName = it.take(100) },
                label = { Text("Nome do aluno") },
                singleLine = true,
                modifier = Modifier.fillMaxWidth()
            )
            OutlinedTextField(
                value = roomCode,
                onValueChange = { roomCode = it.filter(Char::isDigit).take(6) },
                label = { Text("Código da sala") },
                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number),
                singleLine = true,
                modifier = Modifier.fillMaxWidth()
            )
            error?.let { Text(it, color = MaterialTheme.colorScheme.error) }
            Button(
                enabled = !working && studentName.isNotBlank() && roomCode.length == 6,
                onClick = {
                    working = true
                    error = null
                    scope.launch {
                        runCatching {
                            val base = requireNotNull(preferences.load())
                            val api = AgentApi()
                            val resolution = api.resolveRoom(base, roomCode, studentName.trim())
                            val roomSession = if (resolution.isLocal) {
                                ActiveRoomSession(base, requireNotNull(resolution.lesson))
                            } else {
                                val handoff = requireNotNull(resolution.handoffToken)
                                var joined: ActiveRoomSession? = null
                                var lastFailure: Throwable? = null
                                for (destination in resolution.serverUrls) {
                                    try {
                                        val (serverUrl, roaming) = api.roam(
                                            destination = destination,
                                            handoffToken = handoff,
                                            cloudMode = base.connectionMode.equals("cloud", ignoreCase = true),
                                            certificate = base.certificate
                                        )
                                        joined = ActiveRoomSession(
                                            configuration = base.copy(
                                                serverUrl = serverUrl,
                                                agentId = roaming.enrollment.agentId,
                                                agentToken = roaming.enrollment.agentToken
                                            ),
                                            lesson = roaming.lesson
                                        )
                                        break
                                    } catch (failure: Throwable) {
                                        lastFailure = failure
                                    }
                                }
                                joined ?: throw (lastFailure
                                    ?: IllegalStateException("Não foi possível localizar o servidor da sala."))
                            }
                            preferences.saveRoomSession(roomSession)
                            AgentRuntime.update {
                                it.copy(
                                    activeLesson = roomSession.lesson,
                                    status = "Em aula · ${roomSession.lesson.roomName}"
                                )
                            }
                            roomCode = ""
                            AgentService.reconnect(context)
                        }.onFailure { error = it.message ?: "Não foi possível entrar na sala." }
                        working = false
                    }
                },
                modifier = Modifier.fillMaxWidth().height(50.dp)
            ) { Text(if (working) "A entrar…" else "Entrar na sala") }
        }
    }
}

@Composable
private fun DetailRow(label: String, value: String) {
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.Top) {
        Text(label, color = Muted)
        Spacer(Modifier.width(18.dp))
        Text(value, color = Ink, fontWeight = FontWeight.Medium, textAlign = TextAlign.End, modifier = Modifier.weight(1f))
    }
}

@Composable
private fun BlackoutView() {
    Column(
        Modifier.fillMaxSize().background(Navy).padding(32.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.Center
    ) {
        Surface(shape = RoundedCornerShape(24.dp), color = Color.White) {
            Image(
                painter = painterResource(R.drawable.iwebclassroom_mark),
                contentDescription = null,
                modifier = Modifier.size(150.dp).padding(10.dp)
            )
        }
        Spacer(Modifier.height(28.dp))
        Text(
            "Atenção ao Professor",
            color = Color.White,
            style = MaterialTheme.typography.headlineLarge,
            fontWeight = FontWeight.Bold,
            textAlign = TextAlign.Center
        )
    }
}

@Composable
private fun ScreenFrameView(frame: ByteArray) {
    val bitmap = remember(frame) { BitmapFactory.decodeByteArray(frame, 0, frame.size)?.asImageBitmap() }
    Box(Modifier.fillMaxSize().background(Color.Black), contentAlignment = Alignment.Center) {
        bitmap?.let { Image(it, "Ecrã partilhado pelo professor", Modifier.fillMaxSize(), contentScale = ContentScale.Fit) }
    }
}

@Composable
private fun IWebClassroomTheme(content: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = lightColorScheme(
            primary = Blue,
            secondary = Mint,
            background = Paper,
            surface = Color.White,
            onSurface = Ink,
            onBackground = Ink,
            outline = Line
        ),
        content = content
    )
}
